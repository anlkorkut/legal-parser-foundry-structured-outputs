# Demo Script — Value Check Legal Description Parser

**Audience:** Value Check stakeholders (title & escrow workflow on top of SoftPro).
**Duration:** ~6–8 minutes.
**Goal:** Show how a legacy regex/SQL pipeline can be augmented with Foundry to structure legal
descriptions — filling the required SoftPro columns such as lot, block, subdivision name, filing,
phase, replat, tract, parcel, section, township, and partial — and produce a clean CSV.

---

## 0. Setup (before the room)

1. Start the backend: `dotnet run --project backend/ValueCheck.Api --launch-profile http`
2. Start the frontend: `npm --prefix frontend run dev`
3. Open `http://localhost:3000`.
4. Have `samples/sample_legal_descriptions.csv` (or `.xlsx`) ready.

> For a pure-AI demo, set `VALUECHECK_Foundry__Endpoint` + `__DeploymentName` and pick **Foundry Parser**.
> With no Foundry configured, the deterministic engine carries the whole demo.

---

## 1. Frame the problem (60s)

> "When a title agent writes a policy, the **legal description** is everything. Two houses in the
> same subdivision — four beds here, six beds across the street — can have completely different
> policies depending on **phase**, **filing**, and the **lineage** of the land. Go back far enough and
> all of these lots were one farmer's cornfield. Agents need to filter by phase, filing, and
> subdivision, so structuring that text accurately matters."

> "Value Check today is .NET + SQL Server + regex cleanup. This POC keeps that deterministic core
> and adds Foundry only for the rows regex can't confidently handle."

## 2. Upload (45s)

- Drag `sample_legal_descriptions.csv` onto the drop zone.
- Point out the toast: **"15 rows · 7 columns"**, and the file summary card (type, size, rows, columns).
- Note: **"XLSX and CSV only — no PDF, OCR, or Document Intelligence."**

## 3. Map columns (60s)

- The app **auto-detected** `LegalDescription` at **99%** confidence — agents can override it.
- The app compares the upload against the required SoftPro output columns and appends only missing
  required columns.
- Leave **Overwrite existing parsed values** OFF — we'll prove existing data is preserved.

## 4. Choose mode & run (45s)

- Keep the default **Regex + Foundry Fallback** ("the realistic Value Check architecture").
- Click **Run Parser**.
- Watch the progress card: **15/15**, e.g. **9 parsed · 5 need review · 1 failed**, **Regex 14 · Foundry 0**.
- Talking point: *"14 rows never touched a model — that's the cost story."*

## 5. Walk the preview (2–3 min)

Open the generated preview table and highlight:

- **Highlighted cells** = values the parser wrote. Original columns are untouched.
- `VC-1004` (`LOT 44 BLOCK 2 RED HAWK TRAIL PHASE IV`): subdivision was **pre-filled** as
  "Red Hawk Trail (pre-filled)" → it is **not** highlighted and **not** overwritten. Lot/block/phase
  were filled into the empty cells.
- Click a parsed row → drawer shows **Fields** (`Lot`, `SubName`, `Block`, `Phase`, etc.),
  **Source spans** (each value mapped to the exact substring), and **Raw JSON**.
- `VC-1002` (`LOT 1 RESUB OF THE AITA FARM`) and `VC-1006` (`PART OF FARM A, NOW KNOWN AS RED HAWK
  TRAIL PHASE 5`): **flagged for review** with a clear reason — this is the **lineage** case where
  the parser refuses to guess. *"This is exactly the row that should escalate to Foundry."*
- `VC-1009` (blank): **failed**, with `review_reason`.
- Use **Search** and the **Needs review** / status filter to slice the grid.

> If Foundry is enabled, switch the talk to: *"In fallback mode these review rows are sent to
> Foundry Structured Outputs, which returns the same strict JSON — see the Raw JSON tab."*

## 6. Download (30s)

- Click **Download CSV** → `valuecheck_parsed_YYYYMMDD_HHMMSS.csv` downloads directly from the browser.
- Open it: every original column preserved, missing required columns appended, empty cells filled, existing
  values intact. *"This drops straight back into the SoftPro/Value Check workflow."*

## 7. Close (30s)

> "Deterministic where we can be, AI where we must be. Regex handles the clean inventory cheaply and
> reproducibly; Foundry handles ambiguity and lineage — and every AI answer is strict JSON with the
> source span that justifies it. No legal advice, no policy decisions — just structured text."

---

## Lineage talking point (optional deep-dive)

> "The register of deeds can change how legal descriptions are written. What's true under today's
> register may not be true next term. This POC preserves lineage evidence inside required fields like
> > `Replat`, `needs_review`, `review_reason`, `parse_method`, and `source_spans` without adding
> non-required land-lineage CSV columns."
