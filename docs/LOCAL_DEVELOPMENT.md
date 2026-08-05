# Local Development

Prerequisites: **.NET 10 SDK**, **Node.js 20+** (24 used here), and optionally **Python 3.11+**
(only to regenerate the sample XLSX). No Azure account is required — the POC runs on local disk with
the deterministic regex engine.

## 1. Backend (ASP.NET Core API)

```powershell
cd backend/ValueCheck.Api
dotnet restore
dotnet run --launch-profile http
```

- API: `http://localhost:5176`
- OpenAPI document: `http://localhost:5176/openapi/v1.json`
- Health: `http://localhost:5176/health`
- Readiness: `http://localhost:5176/health/ready` (includes Azure SQL only when SQL is configured)

Generated/uploaded files are written to `backend/ValueCheck.Api/storage/` (git-ignored) unless Blob
Storage is configured.

### (Optional) Enable Foundry locally

```powershell
az login
$env:VALUECHECK_Foundry__Endpoint     = "https://dayforce-aisearch-resource.cognitiveservices.azure.com/"
$env:VALUECHECK_Foundry__DeploymentName = "gpt-5.4"
dotnet run --launch-profile http
```

Authentication uses `DefaultAzureCredential` (your `az login`). No keys needed.

### (Optional) Probe a private Azure SQL source database locally

```powershell
$env:VALUECHECK_Sql__Server = "<server>.database.windows.net"
$env:VALUECHECK_Sql__Database = "<database>"
dotnet run --launch-profile http
```

The backend uses Entra ID with `Active Directory Default` when `Sql:ConnectionString` is blank, so
local probes use your Azure CLI identity and hosted probes use the app's Managed Identity. The SQL
server must have private DNS/network reachability from wherever the API runs.

## 2. Frontend (Next.js)

```powershell
cd frontend
npm install
copy .env.local.example .env.local   # proxy defaults to http://localhost:5176
npm run dev
```

- App: `http://localhost:3000`
- Browser requests default to same-origin `/api/*`; the Next.js route proxies to `BACKEND_API_BASE_URL`.

## 3. Try it

1. Open `http://localhost:3000`.
2. Drag in `samples/sample_legal_descriptions.csv` (or `.xlsx`).
3. Confirm the auto-detected `LegalDescription` column.
4. Keep **Regex + Foundry Fallback**, click **Run Parser**.
5. Explore the preview grid + row drawer, then **Download CSV**.

To compare engines directly, choose **Regex vs Foundry**. The generated CSV preserves the original
columns and appends paired fields such as `Lot_regex` and `Lot_foundry`.

## 4. Regenerate sample files (optional)

```powershell
cd samples
pip install openpyxl   # if needed
python generate_samples.py
```

## 5. Quick API smoke test (no UI)

```powershell
pwsh -NoProfile -File samples/smoke_test.ps1
```

## Build for production

```powershell
dotnet publish backend/ValueCheck.Api -c Release -o publish/api
npm --prefix frontend run build
```

## Troubleshooting

| Symptom | Fix |
|---|---|
| Frontend can't reach API | Check `BACKEND_API_BASE_URL` and that the API is on `:5176`; only set `NEXT_PUBLIC_API_BASE_URL` when the browser should call the API directly. |
| CORS error in browser | Add the frontend origin to `VALUECHECK_Cors__AllowedOrigins__0`. |
| "Foundry not configured" in results | Expected without Foundry env vars — regex results are retained. |
| `/health/ready` reports SQL unhealthy | Check SQL private DNS, private endpoint approval, VNet routing, and the API identity's database user/roles. |
| XLSX won't regenerate | `pip install openpyxl` (pure Python, safe on ARM64). |
