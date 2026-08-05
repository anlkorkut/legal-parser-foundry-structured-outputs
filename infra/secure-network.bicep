targetScope = 'resourceGroup'

@description('Location for new resources. Existing Foundry, ACR, and VNet resources may live in other resource groups when parameterized.')
param location string = resourceGroup().location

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

@description('Existing subnet delegated to Microsoft.App/environments for the Container Apps environment.')
param containerAppsSubnetName string = 'snet-agent-injection'

@description('Subnet created or updated for private endpoints. It must not be delegated.')
param privateEndpointSubnetName string = 'snet-private-endpoints'

@description('Address prefix for the private endpoint subnet added to the existing VNet.')
param privateEndpointSubnetAddressPrefix string = '172.24.10.0/24'

@description('Azure SQL logical server name. Must be globally unique.')
param sqlServerName string = toLower('valuecheck-sql-${uniqueString(subscription().id, resourceGroup().id, environmentName)}')

@description('Azure SQL database name that represents ValueCheck source-of-truth legal data.')
param sqlDatabaseName string = 'valuecheck-legal-source'

@description('SQL administrator login used only for provisioning and initial Entra user setup.')
param sqlAdministratorLogin string = 'valuecheckadmin'

@secure()
@description('SQL administrator password. Pass from an environment variable or secure parameter store; do not commit it.')
param sqlAdministratorPassword string

@description('Optional Entra administrator display name for the SQL server.')
param entraSqlAdministratorLogin string = ''

@description('Optional Entra administrator object ID for the SQL server.')
param entraSqlAdministratorObjectId string = ''

@description('Name of the private DNS zone for Azure SQL private endpoints.')
param sqlPrivateDnsZoneName string = 'privatelink${environment().suffixes.sqlServerHostname}'

@description('Optional Application Insights connection string to pass through to the backend.')
param applicationInsightsConnectionString string = ''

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
var foundryEndpoint = 'https://${foundryAccountName}.cognitiveservices.azure.com/'
var acrPullRoleDefinitionId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
var cognitiveServicesOpenAiUserRoleDefinitionId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '5e0bd9bd-7b93-4f28-af87-19fc36ad61bd')

resource existingRegistry 'Microsoft.ContainerRegistry/registries@2023-11-01-preview' existing = {
  name: containerRegistryName
}

resource existingFoundry 'Microsoft.CognitiveServices/accounts@2024-10-01' existing = {
  name: foundryAccountName
}

resource existingVnet 'Microsoft.Network/virtualNetworks@2024-05-01' existing = {
  name: existingVnetName
}

resource containerAppsSubnet 'Microsoft.Network/virtualNetworks/subnets@2024-05-01' existing = {
  parent: existingVnet
  name: containerAppsSubnetName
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
  location: location
  tags: tags
  properties: union({
    administratorLogin: sqlAdministratorLogin
    administratorLoginPassword: sqlAdministratorPassword
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Disabled'
    version: '12.0'
  }, !empty(entraSqlAdministratorLogin) && !empty(entraSqlAdministratorObjectId) ? {
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: false
      login: entraSqlAdministratorLogin
      principalType: 'User'
      sid: entraSqlAdministratorObjectId
      tenantId: tenantId
    }
  } : {})
}

resource sqlDatabase 'Microsoft.Sql/servers/databases@2024-05-01-preview' = {
  parent: sqlServer
  name: sqlDatabaseName
  location: location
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
    type: 'SystemAssigned'
  }
  properties: {
    managedEnvironmentId: containerAppsEnvironment.id
    configuration: {
      activeRevisionsMode: 'Single'
      registries: [
        {
          server: existingRegistry.properties.loginServer
          identity: 'system'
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
              name: 'VALUECHECK_Sql__Server'
              value: sqlServer.properties.fullyQualifiedDomainName
            }
            {
              name: 'VALUECHECK_Sql__Database'
              value: sqlDatabase.name
            }
            {
              name: 'VALUECHECK_Sql__ConnectionTimeoutSeconds'
              value: '15'
            }
            {
              name: 'VALUECHECK_Cors__AllowedOrigins__0'
              value: 'https://${webContainerAppName}.${containerAppsEnvironment.properties.defaultDomain}'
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
}

resource webContainerApp 'Microsoft.App/containerApps@2025-02-02-preview' = {
  name: webContainerAppName
  location: location
  tags: tags
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    managedEnvironmentId: containerAppsEnvironment.id
    configuration: {
      activeRevisionsMode: 'Single'
      registries: [
        {
          server: existingRegistry.properties.loginServer
          identity: 'system'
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
              value: 'https://${apiContainerAppName}.${containerAppsEnvironment.properties.defaultDomain}'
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
}

resource apiAcrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(existingRegistry.id, apiContainerApp.id, 'acr-pull')
  scope: existingRegistry
  properties: {
    principalId: apiContainerApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: acrPullRoleDefinitionId
  }
}

resource webAcrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(existingRegistry.id, webContainerApp.id, 'acr-pull')
  scope: existingRegistry
  properties: {
    principalId: webContainerApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: acrPullRoleDefinitionId
  }
}

resource apiFoundryOpenAiUser 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(existingFoundry.id, apiContainerApp.id, 'foundry-openai-user')
  scope: existingFoundry
  properties: {
    principalId: apiContainerApp.identity.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: cognitiveServicesOpenAiUserRoleDefinitionId
  }
}

output frontendUrl string = 'https://${webContainerAppName}.${containerAppsEnvironment.properties.defaultDomain}'
output internalApiUrl string = 'https://${apiContainerAppName}.${containerAppsEnvironment.properties.defaultDomain}'
output sqlServerFullyQualifiedDomainName string = sqlServer.properties.fullyQualifiedDomainName
output sqlPublicNetworkAccess string = sqlServer.properties.publicNetworkAccess
output sqlDatabaseId string = sqlDatabase.id
output apiManagedIdentityPrincipalId string = apiContainerApp.identity.principalId
output foundryEndpoint string = foundryEndpoint
output foundryDeployment string = foundryDeploymentName