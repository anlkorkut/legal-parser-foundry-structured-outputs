# Architecture

## System overview

```mermaid
flowchart TB
    subgraph Browser["Browser — Next.js App Router (TypeScript)"]
        UI["Single-page workflow UI<br/>shadcn/ui · Tailwind · TanStack Table<br/>react-dropzone · sonner"]
    end

    subgraph API["ASP.NET Core Web API (.NET 10)"]
        FILES["FilesController<br/>/api/files/upload<br/>/api/files/analyze-columns"]
        PARSE["ParseController<br/>/api/parse · /status · /preview · /download"]
        SS["SpreadsheetService<br/>CsvHelper + ClosedXML"]
        CD["ColumnDetector"]
        ORCH["ParseOrchestrator"]
        REGEX["RegexLegalParser<br/>(deterministic)"]
        FOUNDRY["FoundryParser<br/>(Structured Outputs)"]
        STORE["InMemoryStore + FileStorage"]
        SQLHC["SqlConnectivityHealthCheck<br/>/health/ready"]
    end

    subgraph Azure["Azure"]
        APIM["API Management<br/>dayforce-aisearch-aigateway"]
        AOAI["Azure OpenAI / Foundry<br/>chat deployment (Structured Outputs)"]
        SQL["Azure SQL Database<br/>private endpoint · public access disabled"]
        BLOB["Azure Blob Storage<br/>uploads + generated CSV"]
        KV["Azure Key Vault<br/>(secrets / config)"]
        AI["Application Insights<br/>(telemetry)"]
    end

    APIM -->|"/valuecheck/api/*"| UI
    UI -->|"multipart upload"| FILES
    UI -->|"analyze / parse / preview / download"| PARSE
    FILES --> SS
    FILES --> CD
    PARSE --> ORCH
    ORCH --> REGEX
    ORCH --> FOUNDRY
    ORCH --> SS
    ORCH --> STORE
    FOUNDRY -->|"DefaultAzureCredential"| AOAI
    SQLHC -->|"Microsoft.Data.SqlClient<br/>Entra ID / Managed Identity"| SQL
    STORE --> BLOB
    API -. config .-> KV
    API -. traces .-> AI
```

> Storage and Foundry are optional at runtime. With no Azure configuration the API uses local-disk
> storage and the regex engine, so the POC runs entirely offline.

## Network-isolated Azure deployment

The secure deployment template in [infra/secure-network.bicep](../infra/secure-network.bicep) mirrors
the ValueCheck shape more closely:

- The frontend runs as a public Azure Container App.
- The backend runs as an internal Azure Container App in the same Container Apps environment.
- Existing Azure API Management publishes `/valuecheck/api/*` as the API facade.
- Browser requests use the Next.js same-origin `/api/*` proxy; only the frontend is public.
- The API reaches Azure SQL through VNet integration, a SQL private endpoint, and private DNS.
- The SQL server has public network access disabled.
- The API uses Managed Identity for Foundry and SQL; local development uses Azure CLI credentials.

```mermaid
flowchart LR
    USER["Browser"] --> WEB["Frontend Container App<br/>external ingress"]
    CLIENT["API client"] --> APIM["API Management<br/>/valuecheck/api/*"]
    APIM --> WEB
    WEB -->|"server-side proxy<br/>BACKEND_API_BASE_URL"| APIAPP["API Container App<br/>internal ingress"]
    APIAPP -->|"VNet egress + private DNS"| SQLPE["SQL private endpoint"]
    SQLPE --> SQLDB["Azure SQL<br/>public access disabled"]
    APIAPP -->|"Managed Identity"| FOUNDRY["Foundry gpt-5.4 deployment"]
    ACR["Existing ACR"] --> WEB
    ACR --> APIAPP
```

## Parse sequence (Regex + Foundry Fallback)

```mermaid
sequenceDiagram
    actor User
    participant UI as Next.js UI
    participant API as ASP.NET Core API
    participant RX as RegexLegalParser
    participant FY as FoundryParser
    participant AOAI as Azure OpenAI

    User->>UI: Drag & drop XLSX/CSV
    UI->>API: POST /api/files/upload
    API-->>UI: fileId, columns, previewRows, rowCount
    UI->>API: POST /api/files/analyze-columns
    API-->>UI: detected legal column (confidence), found/missing output columns
    User->>UI: Confirm mapping, choose mode, Run Parser
    UI->>API: POST /api/parse (fileId, column, mode, overwrite)
    loop each row
        API->>RX: Parse(legalDescription)
        alt regex sufficient (lot+SubName, conf >= 0.75, no ambiguity)
            RX-->>API: result (parse_method = regex)
        else ambiguous / partial / failed
            API->>FY: ParseAsync(legalDescription)
            FY->>AOAI: chat + json_schema (strict)
            AOAI-->>FY: structured JSON
            FY-->>API: result (parse_method = regex_plus_foundry)
        end
        API->>API: fill empty output cells (respect overwrite toggle)
    end
    API-->>UI: parseJobId + status counts
    UI->>API: GET /api/parse/{id}/preview
    API-->>UI: generated columns + rows (highlighted fills)
    User->>UI: Download CSV
    UI->>API: GET /api/parse/{id}/download
    API-->>UI: text/csv attachment
```

## Per-row decision logic

```mermaid
flowchart TD
    A["Read legal-description cell"] --> B{"Blank?"}
    B -- yes --> F["status = failed<br/>review_reason set"]
    B -- no --> C{"Parser mode"}
    C -- "Foundry" --> D["Call Foundry"]
    C -- "Regex + Foundry Fallback" --> E["Run regex"]
    C -- "Regex vs Foundry" --> Q["Run regex and Foundry independently"]
    E --> G{"Lot & SubName present?<br/>confidence ≥ 0.75?<br/>no ambiguity?"}
    G -- yes --> H["Keep regex result<br/>parse_method = regex"]
    G -- no --> I{"Foundry configured?"}
    I -- yes --> J["Escalate to Foundry<br/>parse_method = regex_plus_foundry"]
    I -- no --> K["Keep regex result<br/>flag needs_review"]
    D --> L["Fill empty output cells"]
    Q --> R["Write paired comparison columns<br/>e.g. Lot_regex + Lot_foundry"]
    H --> L
    J --> L
    K --> L
    F --> L
    L --> M{"Cell already has value?"}
    M -- "yes & overwrite OFF" --> N["Preserve original value"]
    M -- "no, or overwrite ON" --> O["Write parsed value · highlight in UI"]
    R --> O
```

## Output columns

Original columns are always preserved. These canonical columns are filled (if empty) or appended
(if missing), unless **Overwrite existing parsed values** is on:

`Sub`, `SubName`, `SubName_NoFiling`, `Filing`, `Amendment`, `Replat`, `Phase`, `Block`,
`Lot`, `HighLot`, `LowLot`, `Tract`, `Parcel`, `Section`, `Township`, `QuarterSection`, `partial`,
`confidence`, `needs_review`, `review_reason`, and `parse_method`.

In **Regex vs Foundry** mode, each canonical output column is written as an adjacent pair with
`_regex` and `_foundry` suffixes, for example `Lot_regex`, `Lot_foundry`, `SubName_regex`,
`SubName_foundry`.

## Why two engines

| | Deterministic regex | Foundry Structured Outputs |
|---|---|---|
| Cost / latency | Free, sub-millisecond | Per-call model cost + latency |
| Determinism | Fully reproducible | High, but probabilistic |
| Best at | Clean `LOT/BLOCK/PHASE/SUBDIVISION` | Lineage, ambiguity, unusual phrasing |
| Role | Handles the bulk of rows | Escalation path for the hard rows |

This mirrors Value Check's real-world stack (SQL stored procedures + regex cleanup) while adding a
narrowly-scoped AI fallback — and keeps model spend proportional to genuine ambiguity.
