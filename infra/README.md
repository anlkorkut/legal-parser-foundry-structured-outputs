# Network-Isolated Azure Deployment

This folder contains the deployment template that makes the POC closer to ValueCheck's expected environment: a containerized web/API app, a private Azure SQL source-of-truth database, and an existing Foundry model deployment.

## Topology

- Frontend: public Azure Container App running the Next.js standalone container.
- Backend: internal Azure Container App running the ASP.NET Core API.
- APIM: existing `dayforce-aisearch-aigateway` publishes `/valuecheck/api/*` for API consumers.
- Browser to API: browser calls the frontend origin under `/api/*`; the Next.js server proxies to the internal backend with `BACKEND_API_BASE_URL`.
- SQL: Azure SQL logical server with `publicNetworkAccess` disabled, a private endpoint, and `privatelink.database.windows.net` private DNS linked to the VNet.
- Foundry: existing `dayforce-aisearch-resource` account and `gpt-5.4` deployment, accessed by the API's managed identity.

The demo parameter file defaults to the existing resources in subscription `3e9d738a-eb73-48bb-b967-e33eff4b0935`, resource group `dayforce-aisearch`:

- ACR: `3e9d738dayforceaisearch90b2acr`
- Foundry account: `dayforce-aisearch-resource`
- Foundry deployment: `gpt-5.4`
- VNet: `vnet-dayforce-foundry-agents-eus2`
- Container Apps subnet: `snet-valuecheck-container-apps` (created by the template)
- APIM: `dayforce-aisearch-aigateway`

## Build Images

Run from the repository root. This development machine is Windows ARM64, so target `linux/amd64` for Azure.

```powershell
$acr = "3e9d738dayforceaisearch90b2acr"
az acr login --name $acr

docker buildx build --platform linux/amd64 -t "$acr.azurecr.io/valuecheck-api:latest" ./backend --push
docker buildx build --platform linux/amd64 -t "$acr.azurecr.io/valuecheck-web:latest" ./frontend --push
```

## Deploy

Azure SQL is deployed with Entra-only authentication. The API user-assigned managed identity is set
as the SQL administrator and no SQL password is required.

```powershell
az login --tenant c86c0120-515f-48f6-bd0c-2c96501f65f2
az account set --subscription 3e9d738a-eb73-48bb-b967-e33eff4b0935

az deployment group create `
  --resource-group dayforce-aisearch `
  --template-file infra/secure-network.bicep `
  --parameters infra/secure-network.demo.bicepparam
```

## SQL Identity Bootstrap

The Bicep output `apiManagedIdentityPrincipalId` identifies the API Container App's managed identity. Connect to the SQL database as the configured Entra SQL administrator and grant only the permissions the app needs, for example:

```sql
CREATE USER [<api-managed-identity-name>] FROM EXTERNAL PROVIDER;
ALTER ROLE db_datareader ADD MEMBER [<api-managed-identity-name>];
ALTER ROLE db_datawriter ADD MEMBER [<api-managed-identity-name>];
```

For read-only source-of-truth access, omit `db_datawriter` and expose stored procedures or views with narrower grants.

The demo template also passes a secure SQL connection string secret to the API so `/health/ready` can validate private SQL connectivity immediately. Replace that with Managed Identity database users for production.