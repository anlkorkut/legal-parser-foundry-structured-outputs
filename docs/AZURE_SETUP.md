# Azure Setup

This POC runs **fully offline** (local disk + regex). To enable Foundry-assisted parsing and
cloud storage, provision the resources below. Secrets are never stored in the repo — the backend
authenticates with **`DefaultAzureCredential`** (your `az login` locally, Managed Identity in Azure).

> Defaults referenced here (override with your own):
> - Subscription: `ME-MngEnvMCAP262864-anilkorkut-1` (`3e9d738a-eb73-48bb-b967-e33eff4b0935`)
> - Foundry resource: `dayforce-aisearch-resource` / project `dayforce-aisearch` (RG `dayforce-aisearch`)
> - Parser deployment: `gpt-5.4`, model version `2026-03-05`, SKU `GlobalStandard`, capacity `500`
> - Existing ACR: `3e9d738dayforceaisearch90b2acr` (RG `dayforce-aisearch`)
> - Existing VNet: `vnet-dayforce-foundry-agents-eus2`; the template creates a dedicated delegated Container Apps subnet
> - Existing APIM: `dayforce-aisearch-aigateway` (`https://dayforce-aisearch-aigateway.azure-api.net`)

## 0. Prerequisites

```powershell
az login
az account set --subscription "3e9d738a-eb73-48bb-b967-e33eff4b0935"
```

## 1. Azure OpenAI / Foundry model deployment

Use an existing Foundry project or create an AI Services resource, then deploy a chat model that
supports **Structured Outputs**.

```powershell
$rg   = "dayforce-aisearch"
$acct = "dayforce-aisearch-resource"

# Deploy (or confirm) a Structured-Outputs-capable chat model.
az cognitiveservices account deployment create `
  --resource-group $rg `
  --name $acct `
  --deployment-name "gpt-5.4" `
  --model-name "gpt-5.4" `
  --model-version "2026-03-05" `
  --model-format OpenAI `
  --sku-name "GlobalStandard" `
  --sku-capacity 500
```

Grant yourself (and later the app's identity) the data-plane role:

```powershell
$me = az ad signed-in-user show --query id -o tsv
$scope = az cognitiveservices account show -g $rg -n $acct --query id -o tsv
az role assignment create --assignee $me --role "Cognitive Services OpenAI User" --scope $scope
```

Backend configuration (env vars override `appsettings.json`):

```
VALUECHECK_Foundry__Endpoint=https://dayforce-aisearch-resource.cognitiveservices.azure.com/
VALUECHECK_Foundry__DeploymentName=gpt-5.4
# Leave Foundry__ApiKey empty to use DefaultAzureCredential (recommended).
```

The API managed identity also needs **Cognitive Services OpenAI User** on the Foundry account. The
network-isolated Bicep template below assigns that role for the API Container App identity.

## 2. Network-isolated Container Apps + private Azure SQL

Use [infra/secure-network.bicep](../infra/secure-network.bicep) when demonstrating the ValueCheck-style
deployment. It creates the new workload resources while reusing the existing Foundry account, ACR,
and VNet in `dayforce-aisearch`.

What the template provisions:

- Azure Container Apps managed environment integrated with the existing VNet subnet.
- Public frontend Container App for the Next.js container.
- Internal backend Container App for the ASP.NET Core API.
- Azure SQL logical server/database with `publicNetworkAccess` disabled.
- SQL private endpoint on a non-delegated subnet and linked private DNS zone.
- Existing Azure API Management API path `/valuecheck/api/*` for API consumers.
- Managed-identity `AcrPull` for both containers and `Cognitive Services OpenAI User` for the API.

Build and push images from the repo root. This machine is ARM64, so target Azure's common x64 runtime:

```powershell
$acr = "3e9d738dayforceaisearch90b2acr"
az acr login --name $acr

docker buildx build --platform linux/amd64 -t "$acr.azurecr.io/valuecheck-api:latest" ./backend --push
docker buildx build --platform linux/amd64 -t "$acr.azurecr.io/valuecheck-web:latest" ./frontend --push
```

Deploy with the sample parameter file. Azure SQL is provisioned with Entra-only authentication and
the API user-assigned managed identity as SQL administrator:

```powershell
az deployment group create `
  --resource-group dayforce-aisearch `
  --template-file infra/secure-network.bicep `
  --parameters infra/secure-network.demo.bicepparam
```

After deployment, connect to SQL as the configured Entra SQL administrator and create a contained
database user for the API managed identity. Use the Bicep output `apiManagedIdentityPrincipalId` as
the identity proof point for ValueCheck's DBA/network team.

```sql
CREATE USER [<api-managed-identity-name>] FROM EXTERNAL PROVIDER;
ALTER ROLE db_datareader ADD MEMBER [<api-managed-identity-name>];
-- Add narrower stored-procedure/view grants in production instead of broad writer roles.
```

The API readiness endpoint includes the SQL probe only when `VALUECHECK_Sql__Server` and
`VALUECHECK_Sql__Database` are configured:

```powershell
Invoke-RestMethod https://<frontend-fqdn>/api/health/ready
Invoke-RestMethod https://dayforce-aisearch-aigateway.azure-api.net/valuecheck/api/health
```

For this demo template, the app receives a secure SQL connection string secret so readiness can
prove private-endpoint connectivity immediately after deployment. For production, replace that with
a contained database user for the API managed identity and use the `Sql:Server` + `Sql:Database`
settings described in [docs/LOCAL_DEVELOPMENT.md](LOCAL_DEVELOPMENT.md).

## 3. Azure Blob Storage (optional)

Persists uploaded source files and generated CSVs. When omitted, the API writes to `./storage`.

```powershell
$rg = "valuecheck-rg"
$sa = "valuecheckstg$((Get-Random -Maximum 9999))"
az group create -n $rg -l eastus
az storage account create -g $rg -n $sa -l eastus --sku Standard_LRS --kind StorageV2
$conn = az storage account show-connection-string -g $rg -n $sa --query connectionString -o tsv
```

```
VALUECHECK_Storage__BlobConnectionString=<connection-string>
VALUECHECK_Storage__ContainerName=valuecheck
```

> For production, prefer Managed Identity + `BlobServiceClient(new Uri(...), new DefaultAzureCredential())`
> over a connection string, and grant the app the **Storage Blob Data Contributor** role.

## 4. Azure Key Vault (optional)

Store any connection strings/keys in Key Vault and load them via the Azure App Configuration or
the Key Vault configuration provider. Grant the app **Key Vault Secrets User**.

```powershell
az keyvault create -g valuecheck-rg -n valuecheck-kv -l eastus
az keyvault secret set --vault-name valuecheck-kv --name "Storage--BlobConnectionString" --value "<conn>"
```

## 5. Application Insights (optional)

```powershell
az monitor app-insights component create -g valuecheck-rg -a valuecheck-ai -l eastus --application-type web
```

Add the connection string as `APPLICATIONINSIGHTS_CONNECTION_STRING` and register
`builder.Services.AddApplicationInsightsTelemetry();` (package
`Microsoft.ApplicationInsights.AspNetCore`).

## 6. Hosting alternatives

### Option A — Azure App Service (two apps)

```powershell
az appservice plan create -g valuecheck-rg -n valuecheck-plan --is-linux --sku B1

# Backend (.NET 10)
az webapp create -g valuecheck-rg -p valuecheck-plan -n valuecheck-api --runtime "DOTNETCORE:10.0"
az webapp identity assign -g valuecheck-rg -n valuecheck-api
# assign "Cognitive Services OpenAI User" + "Storage Blob Data Contributor" to the app identity

# Frontend (Node 20+)
az webapp create -g valuecheck-rg -p valuecheck-plan -n valuecheck-web --runtime "NODE:20-lts"
az webapp config appsettings set -g valuecheck-rg -n valuecheck-web `
  --settings NEXT_PUBLIC_API_BASE_URL="https://valuecheck-api.azurewebsites.net"
```

Set the backend CORS origin to the web app URL:

```
VALUECHECK_Cors__AllowedOrigins__0=https://valuecheck-web.azurewebsites.net
```

### Option B — Azure Container Apps without private SQL

Build images (remember this dev box is **ARM64** — target linux/amd64):

```powershell
# from repo root
docker buildx build --platform linux/amd64 -t <acr>.azurecr.io/valuecheck-api:latest ./backend --push
docker buildx build --platform linux/amd64 -t <acr>.azurecr.io/valuecheck-web:latest ./frontend --push

az containerapp create -g valuecheck-rg -n valuecheck-api --environment valuecheck-env `
  --image <acr>.azurecr.io/valuecheck-api:latest --target-port 8080 --ingress external `
  --system-assigned
az containerapp create -g valuecheck-rg -n valuecheck-web --environment valuecheck-env `
  --image <acr>.azurecr.io/valuecheck-web:latest --target-port 3000 --ingress external `
  --env-vars NEXT_PUBLIC_API_BASE_URL="https://<api-fqdn>"
```

Assign the same data-plane roles to the container app's managed identity.

## 7. RBAC summary

| Identity | Role | Scope |
|---|---|---|
| You (dev) | Cognitive Services OpenAI User | AI Services account |
| Backend app identity | Cognitive Services OpenAI User | AI Services account |
| Backend app identity | AcrPull | Existing container registry |
| Backend app identity | Storage Blob Data Contributor | Storage account |
| Backend app identity | Key Vault Secrets User | Key Vault |

## Security notes

- No keys, connection strings, or service-principal credentials live in the repo.
- `.env`, `.env.local`, and `backend/.../storage/` are git-ignored.
- Prefer Entra ID (Managed Identity) over keys everywhere it is supported.
- For ValueCheck-style database isolation, keep Azure SQL public network access disabled and require
  the API to reach SQL through VNet routing, private endpoint DNS, and Entra database users.
