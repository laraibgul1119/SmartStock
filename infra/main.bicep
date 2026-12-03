targetScope = 'resourceGroup'

@description('Short environment name used in resource names (for example dev, staging, prod).')
@minLength(1)
@maxLength(20)
param environmentName string = 'dev'

@description('Azure region for every resource.')
param location string = resourceGroup().location

@description('Base name for the application resources.')
@minLength(3)
@maxLength(30)
param appName string = 'smartstock'

@description('Azure SQL administrator login.')
@minLength(1)
@maxLength(128)
param sqlAdminLogin string = 'smartstockadmin'

@description('Azure SQL administrator password. Set SQL_ADMIN_PASSWORD in the azd environment; never commit it.')
@secure()
@minLength(8)
param sqlAdminPassword string

var suffix = uniqueString(resourceGroup().id)
var webAppName = toLower('${appName}-${environmentName}-${suffix}')
var sqlServerName = toLower('sql-${appName}-${suffix}')
var keyVaultName = toLower('kv-${suffix}')
var managedIdentityName = toLower('${appName}-id-${suffix}')
var databaseName = 'SmartStock'
var connectionStringSecretName = 'ConnectionStrings--DefaultConnection'
var keyVaultUri = 'https://${keyVaultName}${environment().suffixes.keyvaultDns}/'

// The app authenticates to Key Vault with this user-assigned identity, so no
// secret or connection string ever has to live in appsettings or App Service settings.
resource managedIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: managedIdentityName
  location: location
}

resource appServicePlan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: '${appName}-plan-${suffix}'
  location: location
  sku: {
    name: 'B1'
    tier: 'Basic'
  }
  kind: 'linux'
  properties: {
    reserved: true
  }
}

resource sqlServer 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: sqlServerName
  location: location
  properties: {
    administratorLogin: sqlAdminLogin
    administratorLoginPassword: sqlAdminPassword
    version: '12.0'
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
  }
}

resource sqlDatabase 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: databaseName
  location: location
  sku: {
    name: 'Basic'
    tier: 'Basic'
  }
  properties: {
    collation: 'SQL_Latin1_General_CP1_CI_AS'
    maxSizeBytes: 2147483648
  }
}

// App Service needs a route to Azure SQL. The 0.0.0.0 rule allows Azure
// services only; tighten this with private endpoints for production workloads.
resource sqlFirewall 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = {
  parent: sqlServer
  name: 'AllowAzureServices'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: keyVaultName
  location: location
  properties: {
    tenantId: subscription().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: false
    softDeleteRetentionInDays: 7
    publicNetworkAccess: 'Enabled'
    accessPolicies: [
      {
        // The deployment principal needs write access so the connection string
        // secret can be created during this deployment.
        tenantId: subscription().tenantId
        objectId: deployer().objectId
        permissions: {
          secrets: ['all']
        }
      }
      {
        // The web app's managed identity only gets read access.
        tenantId: subscription().tenantId
        objectId: managedIdentity.properties.principalId
        permissions: {
          secrets: ['get', 'list']
        }
      }
    ]
  }
}

resource sqlConnectionString 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: connectionStringSecretName
  properties: {
    value: 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Database=${databaseName};User ID=${sqlAdminLogin};Password=${sqlAdminPassword};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;MultipleActiveResultSets=True'
  }
}

resource webApp 'Microsoft.Web/sites@2023-12-01' = {
  name: webAppName
  location: location
  kind: 'app,linux'
  tags: {
    'azd-service-name': 'web'
  }
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${managedIdentity.id}': {}
    }
  }
  properties: {
    serverFarmId: appServicePlan.id
    httpsOnly: true
    clientAffinityEnabled: false
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      alwaysOn: true
      ftpsState: 'Disabled'
      minTlsVersion: '1.2'
      http20Enabled: true
      appSettings: [
        {
          name: 'ASPNETCORE_ENVIRONMENT'
          value: 'Production'
        }
        {
          name: 'Azure__KeyVaultUri'
          value: keyVaultUri
        }
        {
          // DefaultAzureCredential uses this client id to select the
          // user-assigned managed identity attached to the web app.
          name: 'AZURE_CLIENT_ID'
          value: managedIdentity.properties.clientId
        }
        {
          name: 'Caching__Enabled'
          value: 'true'
        }
        {
          name: 'Caching__DashboardTtlSeconds'
          value: '20'
        }
        {
          name: 'Caching__StockTtlSeconds'
          value: '10'
        }
      ]
    }
  }
  dependsOn: [
    sqlConnectionString
  ]
}

output webAppName string = webApp.name
output webAppUrl string = 'https://${webApp.properties.defaultHostName}'
output keyVaultUri string = keyVaultUri
output sqlServerFqdn string = sqlServer.properties.fullyQualifiedDomainName
