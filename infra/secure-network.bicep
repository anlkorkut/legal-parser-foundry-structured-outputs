targetScope = 'resourceGroup'

@description('Location for new resources. Existing Foundry, ACR, and VNet resources may live in other resource groups when parameterized.')
param location string = resourceGroup().location

@description('Location for Azure SQL. Kept separate because some subscriptions restrict SQL provisioning by region.')
param sqlLocation string = 'swedencentral'

@description('Short environment suffix used in resource names.')
param environmentName string = 'demo'

@description('Container image for the ASP.NET Core API. Build from ./backend and push to the existing ACR.')
param apiImage string

@description('Container image for the Next.js frontend. Build from ./frontend and push to the existing ACR.')
param webImage string

@description('Name of the existing Azure Container Registry used to pull API and frontend images.')
param containerRegistryName string = '3e9d738dayforceaisearch90b2acr'

@description('Name of the existing Azure AI Services / Foundry account that hosts the parser deployment.')
param foundryAccountName string = 'dayforce-aisearch-resource'

@description('Foundry chat model deployment that supports Structured Outputs.')
param foundryDeploymentName string = 'gpt-5.4'

@description('Foundry / Azure OpenAI data-plane API version used by the backend structured-output parser.')
param foundryApiVersion string = '2024-10-21'

@description('Tenant ID used by local Azure CLI auth and hosted managed identity auth.')
param tenantId string = 'c86c0120-515f-48f6-bd0c-2c96501f65f2'

@description('Existing VNet that hosts the Container Apps environment subnet and SQL private endpoint subnet.')
param existingVnetName string = 'vnet-dayforce-foundry-agents-eus2'

@description('Subnet created or updated for the Container Apps environment. It must be delegated to Microsoft.App/environments.')
param containerAppsSubnetName string = 'snet-valuecheck-container-apps'

@description('Address prefix for the Container Apps environment subnet. Use /23 or larger for Azure Container Apps.')
param containerAppsSubnetAddressPrefix string = '172.24.2.0/23'

@description('Subnet created or updated for private endpoints. It must not be delegated.')
param privateEndpointSubnetName string = 'snet-private-endpoints'

@description('Address prefix for the private endpoint subnet added to the existing VNet.')
param privateEndpointSubnetAddressPrefix string = '172.24.10.0/24'

@description('Azure SQL logical server name. Must be globally unique.')
param sqlServerName string = toLower('valuecheck-sql-${uniqueString(subscription().id, resourceGroup().id, environmentName, sqlLocation)}')

@description('Azure SQL database name that represents ValueCheck source-of-truth legal data.')
param sqlDatabaseName string = 'valuecheck-legal-source'

@description('Display name used for the API managed identity SQL administrator.')
param sqlEntraAdministratorLogin string = 'valuecheck-api-managed-identity'

@description('User-assigned managed identity name used by the API for Foundry and Azure SQL data-plane access.')
param apiIdentityName string = take(toLower('valuecheck-${environmentName}-api-uai'), 128)

@description('Name of the private DNS zone for Azure SQL private endpoints.')
param sqlPrivateDnsZoneName string = 'privatelink${environment().suffixes.sqlServerHostname}'

@description('Optional Application Insights connection string to pass through to the backend.')
param applicationInsightsConnectionString string = ''

@description('Existing API Management service used as an API facade for ValueCheck API routes.')
param apimServiceName string = 'dayforce-aisearch-aigateway'

@description('API Management API identifier for this app.')
param apimApiId string = 'valuecheck-legal-parser'

@description('API Management public path prefix for this app API.')
param apimApiPath string = 'valuecheck'

@description('Tags applied to new resources.')
param tags object = {
  workload: 'valuecheck-legal-parser'
  dataBoundary: 'private-sql'
}

var namePrefix = toLower('valuecheck-${environmentName}')
var logAnalyticsName = take('${namePrefix}-law-${uniqueString(resourceGroup().id)}', 63)
var managedEnvironmentName = take('${namePrefix}-cae', 32)
var apiContainerAppName = take('${namePrefix}-api', 32)
var webContainerAppName = take('${namePrefix}-web', 32)
var sqlPrivateEndpointName = take('${namePrefix}-sql-pe', 80)
var sqlPrivateDnsLinkName = take('${namePrefix}-sql-dns-link', 80)
var containerPullIdentityName = take('${namePrefix}-pull-uai', 128)
var foundryEndpoint = 'https://${foundryAccountName}.cognitiveservices.azure.com/'
var acrCredentials = existingRegistry.listCredentials()
var acrUsername = acrCredentials.username
var acrPassword = acrCredentials.passwords[0].value
var acrPullRoleDefinitionId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
var cognitiveServicesOpenAiUserRoleDefinitionId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '5e0bd9bd-7b93-4f28-af87-19fc36ad61bd')
var frontendUrl = 'https://${webContainerAppName}.${containerAppsEnvironment.properties.defaultDomain}'
var internalApiUrl = 'https://${apiContainerAppName}.internal.${containerAppsEnvironment.properties.defaultDomain}'

var apimOperations = [
  {
    name: 'upload-file'
    displayName: 'Upload file'
    method: 'POST'
    urlTemplate: '/api/files/upload'
    templateParameters: []
  }
  {
    name: 'analyze-columns'
    displayName: 'Analyze columns'
    method: 'POST'
    urlTemplate: '/api/files/analyze-columns'
    templateParameters: []
  }
  {
    name: 'start-parse'
    displayName: 'Start parse job'
    method: 'POST'
    urlTemplate: '/api/parse'
    templateParameters: []
  }
  {
    name: 'get-parse-status'
    displayName: 'Get parse status'
    method: 'GET'
    urlTemplate: '/api/parse/{id}/status'
    templateParameters: [
      {
        name: 'id'
        type: 'string'
        required: true
      }
    ]
  }
  {
    name: 'get-parse-preview'
    displayName: 'Get parse preview'
    method: 'GET'
    urlTemplate: '/api/parse/{id}/preview'
    templateParameters: [
      {
        name: 'id'
        type: 'string'
        required: true
      }
    ]
  }
  {
    name: 'download-parse'
    displayName: 'Download parse result'
    method: 'GET'
    urlTemplate: '/api/parse/{id}/download'
    templateParameters: [
      {
        name: 'id'
        type: 'string'
        required: true
      }
    ]
  }
  {
    name: 'health'
    displayName: 'Health'
    method: 'GET'
    urlTemplate: '/api/health'
    templateParameters: []
  }
  {
    name: 'readiness'
    displayName: 'Readiness'
    method: 'GET'
    urlTemplate: '/api/health/ready'
    templateParameters: []
  }
]

resource existingRegistry 'Microsoft.ContainerRegistry/registries@2023-11-01-preview' existing = {
  name: containerRegistryName
}

resource existingFoundry 'Microsoft.CognitiveServices/accounts@2024-10-01' existing = {
  name: foundryAccountName
}

resource existingApim 'Microsoft.ApiManagement/service@2024-05-01' existing = {
  name: apimServiceName
}

resource existingVnet 'Microsoft.Network/virtualNetworks@2024-05-01' existing = {
  name: existingVnetName
}

resource containerAppsSubnet 'Microsoft.Network/virtualNetworks/subnets@2024-05-01' = {
  parent: existingVnet
  name: containerAppsSubnetName
  properties: {
    addressPrefix: containerAppsSubnetAddressPrefix
    delegations: [
      {
        name: 'Microsoft.App.environments'
        properties: {
          serviceName: 'Microsoft.App/environments'
        }
      }
    ]
  }
}

resource privateEndpointSubnet 'Microsoft.Network/virtualNetworks/subnets@2024-05-01' = {
  parent: existingVnet
  name: privateEndpointSubnetName
  properties: {
    addressPrefix: privateEndpointSubnetAddressPrefix
    privateEndpointNetworkPolicies: 'Disabled'
  }
}

resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: logAnalyticsName
  location: location
  tags: tags
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: 30
  }
}

resource containerPullIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: containerPullIdentityName
  location: location
  tags: tags
}

resource apiIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: apiIdentityName
  location: location
  tags: tags
}

resource containerPullAcrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(existingRegistry.id, containerPullIdentity.id, 'acr-pull')
  scope: existingRegistry
  properties: {
    principalId: containerPullIdentity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: acrPullRoleDefinitionId
  }
}

resource containerAppsEnvironment 'Microsoft.App/managedEnvironments@2025-02-02-preview' = {
  name: managedEnvironmentName
  location: location
  tags: tags
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logAnalytics.properties.customerId
        sharedKey: logAnalytics.listKeys().primarySharedKey
      }
    }
    publicNetworkAccess: 'Enabled'
    vnetConfiguration: {
      infrastructureSubnetId: containerAppsSubnet.id
      internal: false
    }
    workloadProfiles: [
      {
        name: 'Consumption'
        workloadProfileType: 'Consumption'
      }
    ]
  }
}

resource sqlServer 'Microsoft.Sql/servers@2024-05-01-preview' = {
  name: sqlServerName
  location: sqlLocation
  tags: tags
  properties: {
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Disabled'
    version: '12.0'
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true
      login: sqlEntraAdministratorLogin
      principalType: 'Application'
      sid: apiIdentity.properties.principalId
      tenantId: tenantId
    }
  }
}

resource sqlDatabase 'Microsoft.Sql/servers/databases@2024-05-01-preview' = {
  parent: sqlServer
  name: sqlDatabaseName
  location: sqlLocation
  tags: tags
  sku: {
    name: 'Basic'
    tier: 'Basic'
  }
  properties: {
    requestedBackupStorageRedundancy: 'Local'
  }
}

resource sqlPrivateDnsZone 'Microsoft.Network/privateDnsZones@2024-06-01' = {
  name: sqlPrivateDnsZoneName
  location: 'global'
  tags: tags
}

resource sqlPrivateDnsZoneLink 'Microsoft.Network/privateDnsZones/virtualNetworkLinks@2024-06-01' = {
  parent: sqlPrivateDnsZone
  name: sqlPrivateDnsLinkName
  location: 'global'
  properties: {
    registrationEnabled: false
    virtualNetwork: {
      id: existingVnet.id
    }
  }
}

resource sqlPrivateEndpoint 'Microsoft.Network/privateEndpoints@2024-05-01' = {
  name: sqlPrivateEndpointName
  location: location
  tags: tags
  properties: {
    subnet: {
      id: privateEndpointSubnet.id
    }
    privateLinkServiceConnections: [
      {
        name: 'sqlServer'
        properties: {
          groupIds: [
            'sqlServer'
          ]
          privateLinkServiceId: sqlServer.id
        }
      }
    ]
  }
}

resource sqlPrivateDnsZoneGroup 'Microsoft.Network/privateEndpoints/privateDnsZoneGroups@2024-05-01' = {
  parent: sqlPrivateEndpoint
  name: 'default'
  properties: {
    privateDnsZoneConfigs: [
      {
        name: 'sql'
        properties: {
          privateDnsZoneId: sqlPrivateDnsZone.id
        }
      }
    ]
  }
}

resource apiContainerApp 'Microsoft.App/containerApps@2025-02-02-preview' = {
  name: apiContainerAppName
  location: location
  tags: tags
  identity: {
    type: 'SystemAssigned,UserAssigned'
    userAssignedIdentities: {
      '${containerPullIdentity.id}': {}
      '${apiIdentity.id}': {}
    }
  }
  properties: {
    managedEnvironmentId: containerAppsEnvironment.id
    configuration: {
      activeRevisionsMode: 'Single'
      registries: [
        {
          server: existingRegistry.properties.loginServer
          username: acrUsername
          passwordSecretRef: 'acr-password'
        }
      ]
      secrets: [
        {
          name: 'acr-password'
          value: acrPassword
        }
      ]
      ingress: {
        external: false
        targetPort: 8080
        transport: 'auto'
      }
    }
    template: {
      containers: [
        {
          name: 'api'
          image: apiImage
          env: [
            {
              name: 'VALUECHECK_Foundry__Endpoint'
              value: foundryEndpoint
            }
            {
              name: 'VALUECHECK_Foundry__DeploymentName'
              value: foundryDeploymentName
            }
            {
              name: 'VALUECHECK_Foundry__ApiVersion'
              value: foundryApiVersion
            }
            {
              name: 'VALUECHECK_Foundry__TenantId'
              value: tenantId
            }
            {
              name: 'VALUECHECK_Foundry__ManagedIdentityClientId'
              value: apiIdentity.properties.clientId
            }
            {
              name: 'VALUECHECK_Sql__Server'
              value: sqlServer.properties.fullyQualifiedDomainName
            }
            {
              name: 'VALUECHECK_Sql__Database'
              value: sqlDatabase.name
            }
            {
              name: 'VALUECHECK_Sql__ManagedIdentityClientId'
              value: apiIdentity.properties.clientId
            }
            {
              name: 'VALUECHECK_Sql__ConnectionTimeoutSeconds'
              value: '15'
            }
            {
              name: 'VALUECHECK_Cors__AllowedOrigins__0'
              value: frontendUrl
            }
            {
              name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
              value: applicationInsightsConnectionString
            }
          ]
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
        }
      ]
      scale: {
        minReplicas: 1
        maxReplicas: 3
      }
    }
  }
  dependsOn: [
    containerPullAcrPull
  ]
}

resource webContainerApp 'Microsoft.App/containerApps@2025-02-02-preview' = {
  name: webContainerAppName
  location: location
  tags: tags
  identity: {
    type: 'SystemAssigned,UserAssigned'
    userAssignedIdentities: {
      '${containerPullIdentity.id}': {}
    }
  }
  properties: {
    managedEnvironmentId: containerAppsEnvironment.id
    configuration: {
      activeRevisionsMode: 'Single'
      registries: [
        {
          server: existingRegistry.properties.loginServer
          username: acrUsername
          passwordSecretRef: 'acr-password'
        }
      ]
      secrets: [
        {
          name: 'acr-password'
          value: acrPassword
        }
      ]
      ingress: {
        external: true
        targetPort: 3000
        transport: 'auto'
      }
    }
    template: {
      containers: [
        {
          name: 'web'
          image: webImage
          env: [
            {
              name: 'BACKEND_API_BASE_URL'
              value: internalApiUrl
            }
          ]
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
        }
      ]
      scale: {
        minReplicas: 1
        maxReplicas: 3
      }
    }
  }
  dependsOn: [
    containerPullAcrPull
  ]
}

resource apiFoundryOpenAiUser 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(existingFoundry.id, apiIdentity.id, 'foundry-openai-user')
  scope: existingFoundry
  properties: {
    principalId: apiIdentity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: cognitiveServicesOpenAiUserRoleDefinitionId
  }
}

resource apimApi 'Microsoft.ApiManagement/service/apis@2024-05-01' = {
  parent: existingApim
  name: apimApiId
  properties: {
    apiRevision: '1'
    apiType: 'http'
    displayName: 'ValueCheck Legal Parser API'
    path: apimApiPath
    protocols: [
      'https'
    ]
    serviceUrl: frontendUrl
    subscriptionRequired: false
    type: 'http'
  }
}

resource apimApiOperations 'Microsoft.ApiManagement/service/apis/operations@2024-05-01' = [for operation in apimOperations: {
  parent: apimApi
  name: operation.name
  properties: {
    displayName: operation.displayName
    method: operation.method
    urlTemplate: operation.urlTemplate
    templateParameters: operation.templateParameters
    responses: [
      {
        statusCode: 200
      }
    ]
  }
}]

output frontendUrl string = frontendUrl
output apimApiUrl string = 'https://${apimServiceName}.azure-api.net/${apimApiPath}'
output internalApiUrl string = internalApiUrl
output sqlServerFullyQualifiedDomainName string = sqlServer.properties.fullyQualifiedDomainName
output sqlPublicNetworkAccess string = sqlServer.properties.publicNetworkAccess
output sqlDatabaseId string = sqlDatabase.id
output apiManagedIdentityPrincipalId string = apiContainerApp.identity.principalId
output apiUserAssignedIdentityPrincipalId string = apiIdentity.properties.principalId
output apiUserAssignedIdentityClientId string = apiIdentity.properties.clientId
output containerPullIdentityPrincipalId string = containerPullIdentity.properties.principalId
output foundryEndpoint string = foundryEndpoint
output foundryDeployment string = foundryDeploymentName