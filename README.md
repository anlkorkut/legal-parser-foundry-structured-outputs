# Value Check — Legal Description Parser (Foundry POC)

[![CI](https://github.com/anlkorkut/legal-parser-foundry-structured-outputs/actions/workflows/ci.yml/badge.svg)](https://github.com/anlkorkut/legal-parser-foundry-structured-outputs/actions/workflows/ci.yml)

Upload an **XLSX or CSV**, auto-detect the legal-description column, extract required SoftPro fields
(`Sub`, `SubName`, `Filing`, `Replat`, `Phase`, `Block`, `Lot`, `HighLot`, `LowLot`, `Tract`,
`Parcel`, `Section`, `Township`, `QuarterSection`, `partial`, ...), fill the empty output columns, and
**download a completed CSV** — with a
deterministic regex engine and an optional **Azure AI Foundry Structured Outputs** fallback.

The Azure deployment path mirrors a ValueCheck-style environment: containerized frontend/backend,
managed identity, an internal API, and Azure SQL reachable only through a private endpoint.

> **No PDF, OCR, or Azure AI Document Intelligence.** This POC only accepts **`.xlsx`** and **`.csv`**.

---

## Why this exists

Value Check builds title & escrow workflow software on top of **SoftPro**. When an agent writes a
title policy, the **legal description** drives everything — which **phase**, **plat**, and
**subdivision** a parcel belongs to, and how its **lineage** (resubdivisions, replats, "part of farm
A, now known as…") has changed over decades. Value Check's real stack is .NET + SQL Server + regex
cleanup. This POC keeps that **deterministic core** and adds **Foundry only for the rows regex can't
confidently parse** — so model spend stays proportional to genuine ambiguity.

## What it does (core demo flow)

1. Drag & drop an XLSX/CSV.
2. App detects the legal-description column (with a confidence score) and the missing output columns.
3. Pick a parser mode (**Regex + Foundry Fallback** by default).
4. Each row is parsed; empty output cells are filled, original data preserved, missing columns added.
5. A generated CSV is produced, previewed in an interactive grid (parser-filled cells highlighted),
   and offered as a **direct browser download**.

## Architecture

![Value Check Legal Description Parser Azure Architecture](value-check-architecture.drawio.png)

```mermaid
flowchart LR
  APIM["Azure API Management<br/>existing gateway"]
    UI["Next.js UI<br/>shadcn/ui · TanStack Table<br/>react-dropzone · sonner"]
    API["ASP.NET Core API (.NET 10)<br/>upload · analyze · parse · preview · download"]
    RX["RegexLegalParser<br/>(deterministic)"]
    FY["FoundryParser<br/>(Structured Outputs)"]
    AOAI["Azure OpenAI / Foundry"]
    SQL["Azure SQL<br/>private endpoint"]
    STORE["Blob / local disk"]

    APIM -->|API facade| UI
    UI -->|same-origin /api proxy| API
    API --> RX
    API --> FY
    FY -->|DefaultAzureCredential| AOAI
    API -->|Managed Identity / Entra ID| SQL
    API --> STORE
```

Full diagrams (system, parse sequence, per-row decision logic) are in
[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Tech stack

| Layer | Technology |
|---|---|
| Frontend | Next.js 15 (App Router), TypeScript, Tailwind CSS, shadcn/ui-style components, react-dropzone, TanStack Table, lucide-react, sonner |
| Backend | ASP.NET Core Web API (.NET 10), CsvHelper, ClosedXML, Microsoft.Data.SqlClient |
| AI | Azure AI Foundry / Azure OpenAI — **Structured Outputs** (strict JSON schema), `Azure.AI.OpenAI` + `DefaultAzureCredential` |
| Data / Storage | Azure SQL Database private endpoint pattern, Azure Blob Storage (optional) with local-disk fallback |
| Secrets / Monitoring | Azure Key Vault, Application Insights (optional) |

## Repository structure

```
value-check-v2/
├── backend/ValueCheck.Api/        # ASP.NET Core Web API
│   ├── Controllers/               # Files + Parse endpoints
│   ├── Models/                    # DTOs + LegalParseResult schema
│   ├── Services/                  # Spreadsheet I/O, column detect, regex, Foundry, orchestrator
│   ├── Program.cs                 # DI, CORS, OpenAPI
│   └── appsettings.json
├── frontend/                      # Next.js app
│   ├── app/                       # layout + single-page workflow
│   ├── components/                # AppHeader, UploadDropzone, ColumnMappingCard, …
│   └── lib/                       # api client + types
├── samples/                       # sample CSV + XLSX (+ generator + smoke test)
├── docs/                          # architecture, Azure setup, demo script, schema, regex rules
├── infra/                         # Bicep for private SQL + Container Apps + existing Foundry/ACR/VNet
└── .env.example                   # full environment-variable reference
```

## Quick start

See [docs/LOCAL_DEVELOPMENT.md](docs/LOCAL_DEVELOPMENT.md) for details. TL;DR:

```powershell
# Terminal 1 — backend (http://localhost:5176)
dotnet run --project backend/ValueCheck.Api --launch-profile http

# Terminal 2 — frontend (http://localhost:3000)
npm --prefix frontend install
npm --prefix frontend run dev
```

Open `http://localhost:3000` and drop in `samples/sample_legal_descriptions.csv`.
**No Azure account needed** — it runs on local disk with the regex engine.

## API endpoints

| Method | Route | Purpose |
|---|---|---|
| `POST` | `/api/files/upload` | Upload CSV/XLSX → `fileId`, columns, row count, preview rows |
| `POST` | `/api/files/analyze-columns` | Detect legal column + output columns found/missing |
| `POST` | `/api/parse` | Run a parse job (`fileId`, `legalDescriptionColumn`, `parserMode`, `overwriteExistingValues`) |
| `GET` | `/api/parse/{id}/status` | Job counts (total/processed/success/warning/failed, regex/foundry) |
| `GET` | `/api/parse/{id}/preview` | First ≤100 generated rows with filled-column metadata |
| `GET` | `/api/parse/{id}/download` | Generated CSV as an attachment |

## UI walkthrough

A single-page, enterprise-styled workflow with a horizontal stepper
(**Upload → Map Columns → Parse → Preview → Download**):

- **Header** — "Value Check Legal Description Parser" with the subtitle and a Foundry-assisted badge.
- **Upload card** — react-dropzone drag/drop (click-to-browse), `.xlsx`/`.csv` only, upload spinner,
  and an error toast for invalid types.
- **File summary** — name, type badge, size, row & column counts, plus **Remove file**.
- **Column mapping card** — auto-detected legal column with a **confidence badge** (99% on the
  sample), a dropdown to override, and two panels: **output columns found** vs **will be added**.
- **Parser mode selector** — two selectable cards (**Regex + Foundry Fallback** = default, **Foundry
  Parser**) and an **Overwrite existing parsed values** toggle (off by default).
- **Parse progress card** — progress bar and stat tiles (Parsed / Needs review / Failed / Regex / Foundry).
- **Generated output preview** — TanStack Table with sticky header, horizontal scroll, search, status
  + needs-review filters, **status badges**, **confidence badges**, warning icons, and **highlighted
  cells** for values written by the parser. Click any row to open the **detail drawer**
  (Fields · Source spans · Raw JSON).
- **Download card** — "Generated CSV Ready", `valuecheck_parsed_YYYYMMDD_HHMMSS.csv`, with
  **Download CSV**, **Preview Generated File**, and **Start Over**.

## Deterministic vs Foundry-assisted parsing

| | **Deterministic regex** | **Foundry Structured Outputs** |
|---|---|---|
| Cost / latency | Free, sub-millisecond | Per-call model cost + latency |
| Reproducibility | Exact, every run | High, probabilistic |
| Strong at | Clean `LOT/BLOCK/PHASE/SUBDIVISION/PLAT` | Lineage, ambiguity, unusual phrasing |
| Output | Same `LegalParseResult` JSON shape | Same shape (strict `json_schema`) |

**Three modes:**

- **Mode A — Foundry Parser:** every row → Foundry. Best for demoing pure AI extraction.
- **Mode B — Regex + Foundry Fallback (default):** regex runs first; a row only escalates to Foundry
  when it is **failed, partial, or ambiguous** (missing lot/subdivision, low confidence, or conflicting
  tokens). Each row records a `parse_method` of `regex`, `foundry`, `regex_plus_foundry`, or `failed`.
- **Mode C — Regex vs Foundry:** every non-blank legal-description row is parsed independently by
  regex and by Foundry, then written as side-by-side comparison columns such as `Lot_regex` and
  `Lot_foundry`.

On the 15-row sample, **14 rows are resolved by regex alone** and the lineage/blank rows are flagged
for review — exactly the rows that should escalate. The deterministic rules and the escalation
threshold are documented in [docs/REGEX_RULES.md](docs/REGEX_RULES.md). The strict schema and prompt
contract are implemented in [backend/ValueCheck.Api/Services/FoundrySchema.cs](backend/ValueCheck.Api/Services/FoundrySchema.cs), with the JSON schema mirrored in [docs/foundry-schema.json](docs/foundry-schema.json).

## Structured-output schema (summary)

```jsonc
{
  "Sub": "string|null", "SubName": "string|null", "SubName_NoFiling": "string|null",
  "Filing": "string|null", "Amendment": "string|null", "Replat": "string|null",
  "Phase": "string|null", "Block": "string|null", "Lot": "string|null",
  "HighLot": "string|null", "LowLot": "string|null", "Tract": "string|null",
  "Parcel": "string|null", "Section": "string|null", "Township": "string|null",
  "QuarterSection": "string|null", "partial": "fraction|PT|PART OF|null",
  "confidence": 0.0, "needs_review": true, "review_reason": "string",
  "source_spans": [{ "field_name": "string", "value": "string", "source_span": "string" }]
}
```

## Sample data

[`samples/sample_legal_descriptions.csv`](samples/sample_legal_descriptions.csv) and `.xlsx` include
clean rows, pre-existing-but-empty output columns, one already-filled value (to prove no-overwrite),
ambiguous rows, replat/resub examples, phase examples, parcel lineage, and one blank (failed) row —
e.g. `LOT 9 RE-SUB LOTS 9 & 12 SEC 2 GLASER PROP RE-SUB`, `OUTLOT A, PLAT OF DAMASCUS TRAIL, DANE
COUNTY`, `PART OF FARM A, NOW KNOWN AS RED HAWK TRAIL PHASE 5`. Regenerate with
`python samples/generate_samples.py`.

## Acceptance criteria

| Criterion | Status |
|---|---|
| CSV **and** XLSX drag/drop upload | ✅ |
| Legal column auto-detection | ✅ (99% on sample) |
| Override legal column mapping | ✅ |
| Empty output columns are filled | ✅ |
| Missing output columns are added | ✅ |
| Existing values not overwritten unless toggled | ✅ |
| Output always downloadable as CSV | ✅ |
| Generated file preview visible in UI | ✅ |
| Foundry returns strict structured JSON | ✅ (strict `json_schema`) |
| Fallback avoids unnecessary model calls | ✅ (regex-sufficient short-circuit) |
| Modern, simple, enterprise UI | ✅ |
| No PDF/OCR/Document Intelligence dependency | ✅ |

## Security & disclaimers

- **No secrets in the repo.** The backend uses `DefaultAzureCredential` (Entra ID / `az login` /
  Managed Identity). `.env`, `.env.local`, and the local `storage/` folder are git-ignored.
- The secure Azure path in [infra/secure-network.bicep](infra/secure-network.bicep) deploys the
  frontend/backend as containers, keeps the API internal, exposes API routes through the existing
  API Management gateway, and connects Azure SQL through private DNS and a private endpoint with SQL
  public network access disabled.
- Uploads are validated by extension and size (25 MB demo cap); CSV is written UTF-8 with BOM.
- This tool **structures legal-description text only**. It does **not** provide legal advice and does
  **not** decide or imply any title-policy outcome.

## Docs index

- [Architecture & diagrams](docs/ARCHITECTURE.md)
- [Local development](docs/LOCAL_DEVELOPMENT.md)
- [Azure setup](docs/AZURE_SETUP.md)
- [Network-isolated deployment](infra/README.md)
- [Demo script](docs/DEMO_SCRIPT.md)
- [Foundry schema](docs/foundry-schema.json)
- [Regex rules](docs/REGEX_RULES.md)
- [Environment variables](.env.example)
