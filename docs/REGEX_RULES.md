# Deterministic Regex Parser Rules

The regex parser ([`RegexLegalParser.cs`](../backend/ValueCheck.Api/Services/RegexLegalParser.cs))
handles clean, common legal descriptions without any model call. It is the realistic Value Check
flow: a SQL/regex pipeline that pattern-matches lots and subdivisions, with AI reserved for the
hard cases.

## Field rules

| Field | Pattern (case-insensitive) | Notes |
|-------|----------------------------|-------|
| `Sub` | county subdivision code marker, such as `SUB CODE 123` | County-supplied numeric subdivision code only; ordinary subdivision names go to `SubName`. |
| `Lot` | `LOT` / `LOTS` followed by numeric, letter, or alphanumeric designations | First listed lot populates `Lot`; ranges/lists also populate `LowLot` / `HighLot`. |
| `Block` | `\bBL(?:OC)?K\s+(\d+[A-Za-z]?\|[A-Za-z])\b` | Supports numeric and letter blocks (`BLOCK A`). |
| `Phase` | `PHASE <designation>` or `<ordinal> PHASE` | Roman/ordinal numeric forms normalize to numbers (`IV` -> `4`, `1st` -> `1`). |
| `Filing` | `FILING <designation>` or `<ordinal> FILING` | Filing number/letter; `FIRST` / `1st` normalizes to `1`. |
| `Amendment` | `AMENDMENT <designation>` or `<ordinal> AMENDMENT` | Amendment number/letter; `FIRST` / `1st` normalizes to `1`. |
| `Replat` | `REPLAT <designation>` or `<ordinal> REPLAT` | Replat number/letter only; full references like `REPLAT OF LOT 2` are not stored as `Replat`. |
| `Tract` | `\bTRACT\s+...` | Tract number/letter; may combine numbers and letters. |
| `Parcel` | `\bPARCEL\s+...` | Parcel number/letter designation. |
| `Section` | `\bSEC(?:TION)?\.?\s+...` | Section number/letter; may combine numbers and letters. |
| `Township` | `TOWNSHIP` / `TWP` followed by designation | Township number/letter; may combine numbers and letters. |
| `QuarterSection` | directional fraction such as `NE 1/4` | Last directional fraction is treated as the quarter-section. |
| `partial` | explicit fraction, `PT`, or `PART OF` | Stores the fractional/partial representation, not a `Y`/`N` flag. |

Lineage words such as `RE-SUB`, `REPLAT`, `REVISION`, and `PART OF` flag the row for review.
`Replat` is populated only when a replat number/letter designation is explicitly present.

## Subdivision resolution order

1. Segment before the first lineage keyword (`RE-SUB`, `REPLAT`, `REVISION`, `PART OF`).
2. Segment after lineage keywords when the head has no usable name.
3. `SubName` keeps filing/amendment/replat/phase/section qualifiers that appear as part of the
   subdivision name.
4. `SubName_NoFiling` strips those qualifiers, leaving the base subdivision/property name.

Names are normalized to uppercase.

## Confidence scoring

```
base    : Lot +0.45, SubName +0.35, Section +0.08, Phase +0.05, Block +0.05
penalty : -0.18 per ambiguity reason
cap     : 0.95 (regex never claims model-level certainty)
```

`needs_review = confidence < 0.75 OR any ambiguity reason`.

## When the parser escalates to Foundry (Regex + Foundry Fallback mode)

A row is considered **sufficient for regex-only** (no model call) when **all** of:

- `Lot` is not null, **and**
- `SubName` is not null, **and**
- `needs_review` is false, **and**
- `confidence >= 0.75`.

Otherwise, in `RegexPlusFoundry` mode the row is sent to Foundry and its `parse_method` becomes
`regex_plus_foundry`. If Foundry is not configured, the regex result is retained and flagged for
review (`parse_method = regex`).

## `parse_method` values

- `regex` — deterministic result, no model call.
- `foundry` — produced by Foundry (Mode A, or Mode B when regex was insufficient).
- `regex_plus_foundry` — regex ran first, then Foundry was used because regex was insufficient.
- `failed` — the legal-description cell was blank.

## Worked examples (from the sample file)

| Legal description | Lot | Block | SubName | Phase | Replat |
|---|---|---|---|---|---|
| `LOT 44 BLOCK 2 RED HAWK TRAIL PHASE IV` | 44 | 2 | RED HAWK TRAIL PHASE IV | 4 | — |
| `PT LOT 98 GRIZZARD MANOR SEC 5` | 98 | — | GRIZZARD MANOR SEC 5 | — | — |
| `LOT 9 RE-SUB LOTS 9 & 12 SEC 2 GLASER PROP RE-SUB` | 9 | — | SEC 2 GLASER PROP | — | — |
| `PT. LOT 4 DAVID MITCHELL LOTS REPLAT OF LOT 2` | 4 | — | DAVID MITCHELL LOTS | — | — |

Lineage-heavy or lot-less descriptions are **flagged for review** and escalated to Foundry in fallback mode.
