@description('Ubicación de Azure para todos los recursos')
param location string = resourceGroup().location

@description('Prefijo base del entorno (minúsculas y números, 3-12 caracteres)')
@minLength(3)
@maxLength(12)
param environmentName string = 'shopdemo'

@description('Usuario administrador de Azure SQL Server')
param sqlAdminLogin string = 'shopdemoadmin'

@secure()
@description('Contraseña del administrador de Azure SQL Server (pasar por CLI o secreto CI/CD)')
param sqlAdminPassword string

@description('Tag de las imágenes Docker publicadas en ACR')
param imageTag string = 'latest'

@description('Usar imágenes placeholder iniciales antes del primer push a ACR')
param usePlaceholderImages bool = false

var suffix = uniqueString(resourceGroup().id)
var acrName = toLower(replace('${environmentName}acr${suffix}', '-', ''))
var sqlServerName = toLower('${environmentName}-sql-${suffix}')
var eventHubNsName = toLower('${environmentName}-eh-${suffix}')
var logAnalyticsName = '${environmentName}-law-${suffix}'
var appInsightsName = '${environmentName}-ai-${suffix}'
var acaEnvName = '${environmentName}-aca-env'
var eventHubName = 'shopdemo-events'
var placeholderImage = 'mcr.microsoft.com/azuredocs/containerapps-helloworld:latest'

// 1. Observabilidad (Log Analytics + Application Insights)
resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: logAnalyticsName
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: appInsightsName
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logAnalytics.id
  }
}

// 2. Azure Container Registry (ACR)
resource acr 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: acrName
  location: location
  sku: { name: 'Basic' }
  properties: {
    adminUserEnabled: false
  }
}

// 3. Managed Identity compartida para AcrPull (sin credenciales estáticas)
resource pullIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${environmentName}-acr-pull-id'
  location: location
}

var acrPullRoleId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')

resource acrPullAssignment 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(acr.id, pullIdentity.id, acrPullRoleId)
  scope: acr
  properties: {
    roleDefinitionId: acrPullRoleId
    principalId: pullIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// 4. Azure SQL Server + 3 bases de datos independientes (Catalog, Orders, Inventory)
resource sqlServer 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: sqlServerName
  location: location
  properties: {
    administratorLogin: sqlAdminLogin
    administratorLoginPassword: sqlAdminPassword
    minimalTlsVersion: '1.2'
  }
}

resource sqlAllowAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = {
  parent: sqlServer
  name: 'AllowAzureServices'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource catalogDb 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: 'ShopDemoCatalog'
  location: location
  sku: { name: 'Basic', tier: 'Basic' }
}

resource ordersDb 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: 'ShopDemoOrders'
  location: location
  sku: { name: 'Basic', tier: 'Basic' }
}

resource inventoryDb 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sqlServer
  name: 'ShopDemoInventory'
  location: location
  sku: { name: 'Basic', tier: 'Basic' }
}

// 5. Azure Event Hubs (Hito 5)
resource eventHubNs 'Microsoft.EventHub/namespaces@2024-01-01' = {
  name: eventHubNsName
  location: location
  sku: { name: 'Basic', tier: 'Basic', capacity: 1 }
}

resource eventHub 'Microsoft.EventHub/namespaces/eventhubs@2024-01-01' = {
  parent: eventHubNs
  name: eventHubName
  properties: {
    messageRetentionInDays: 1
    partitionCount: 2
  }
}

resource eventHubAuthRule 'Microsoft.EventHub/namespaces/authorizationRules@2024-01-01' existing = {
  parent: eventHubNs
  name: 'RootManageSharedAccessKey'
}

// 6. Azure Container Apps Environment
resource acaEnv 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: acaEnvName
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logAnalytics.properties.customerId
        sharedKey: logAnalytics.listKeys().primarySharedKey
      }
    }
  }
}

var catalogConn = 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Initial Catalog=ShopDemoCatalog;User ID=${sqlAdminLogin};Password=${sqlAdminPassword};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;'
var ordersConn = 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Initial Catalog=ShopDemoOrders;User ID=${sqlAdminLogin};Password=${sqlAdminPassword};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;'
var inventoryConn = 'Server=tcp:${sqlServer.properties.fullyQualifiedDomainName},1433;Initial Catalog=ShopDemoInventory;User ID=${sqlAdminLogin};Password=${sqlAdminPassword};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;'
var eventHubConn = eventHubAuthRule.listKeys().primaryConnectionString

// 7. Container Apps: Catalog, Inventory, Analytics, Orders
resource catalogApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${environmentName}-catalog'
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${pullIdentity.id}': {} }
  }
  dependsOn: [acrPullAssignment, catalogDb]
  properties: {
    managedEnvironmentId: acaEnv.id
    configuration: {
      ingress: { external: true, targetPort: 8080, transport: 'auto' }
      registries: usePlaceholderImages ? [] : [{ server: acr.properties.loginServer, identity: pullIdentity.id }]
      secrets: [
        { name: 'db-conn', value: catalogConn }
        { name: 'eh-conn', value: eventHubConn }
      ]
    }
    template: {
      containers: [
        {
          name: 'catalog'
          image: usePlaceholderImages ? placeholderImage : '${acr.properties.loginServer}/shopdemo-catalog:${imageTag}'
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'ConnectionStrings__CatalogDatabase', secretRef: 'db-conn' }
            { name: 'Messaging__EventHubsConnectionString', secretRef: 'eh-conn' }
            { name: 'Messaging__EventHubName', value: eventHubName }
            { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsights.properties.ConnectionString }
          ]
          probes: [
            { type: 'Liveness', httpGet: { path: '/alive', port: 8080 }, initialDelaySeconds: 10, periodSeconds: 30 }
            { type: 'Readiness', httpGet: { path: '/health', port: 8080 }, initialDelaySeconds: 10, periodSeconds: 15 }
          ]
        }
      ]
      scale: { minReplicas: 1, maxReplicas: 5 }
    }
  }
}

resource inventoryApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${environmentName}-inventory'
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${pullIdentity.id}': {} }
  }
  dependsOn: [acrPullAssignment, inventoryDb]
  properties: {
    managedEnvironmentId: acaEnv.id
    configuration: {
      ingress: { external: true, targetPort: 8080, transport: 'auto' }
      registries: usePlaceholderImages ? [] : [{ server: acr.properties.loginServer, identity: pullIdentity.id }]
      secrets: [
        { name: 'db-conn', value: inventoryConn }
        { name: 'eh-conn', value: eventHubConn }
      ]
    }
    template: {
      containers: [
        {
          name: 'inventory'
          image: usePlaceholderImages ? placeholderImage : '${acr.properties.loginServer}/shopdemo-inventory:${imageTag}'
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'ConnectionStrings__InventoryDatabase', secretRef: 'db-conn' }
            { name: 'Messaging__EventHubsConnectionString', secretRef: 'eh-conn' }
            { name: 'Messaging__EventHubName', value: eventHubName }
            { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsights.properties.ConnectionString }
          ]
          probes: [
            { type: 'Liveness', httpGet: { path: '/alive', port: 8080 }, initialDelaySeconds: 10, periodSeconds: 30 }
            { type: 'Readiness', httpGet: { path: '/health', port: 8080 }, initialDelaySeconds: 10, periodSeconds: 15 }
          ]
        }
      ]
      scale: { minReplicas: 1, maxReplicas: 5 }
    }
  }
}

resource analyticsApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${environmentName}-analytics'
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${pullIdentity.id}': {} }
  }
  dependsOn: [acrPullAssignment]
  properties: {
    managedEnvironmentId: acaEnv.id
    configuration: {
      ingress: { external: true, targetPort: 8080, transport: 'auto' }
      registries: usePlaceholderImages ? [] : [{ server: acr.properties.loginServer, identity: pullIdentity.id }]
      secrets: [
        { name: 'eh-conn', value: eventHubConn }
      ]
    }
    template: {
      containers: [
        {
          name: 'analytics'
          image: usePlaceholderImages ? placeholderImage : '${acr.properties.loginServer}/shopdemo-analytics:${imageTag}'
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'Messaging__EventHubsConnectionString', secretRef: 'eh-conn' }
            { name: 'Messaging__EventHubName', value: eventHubName }
            { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsights.properties.ConnectionString }
          ]
          probes: [
            { type: 'Liveness', httpGet: { path: '/alive', port: 8080 }, initialDelaySeconds: 10, periodSeconds: 30 }
            { type: 'Readiness', httpGet: { path: '/health', port: 8080 }, initialDelaySeconds: 10, periodSeconds: 15 }
          ]
        }
      ]
      scale: { minReplicas: 1, maxReplicas: 3 }
    }
  }
}

resource ordersApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${environmentName}-orders'
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${pullIdentity.id}': {} }
  }
  dependsOn: [acrPullAssignment, ordersDb]
  properties: {
    managedEnvironmentId: acaEnv.id
    configuration: {
      ingress: { external: true, targetPort: 8080, transport: 'auto' }
      registries: usePlaceholderImages ? [] : [{ server: acr.properties.loginServer, identity: pullIdentity.id }]
      secrets: [
        { name: 'db-conn', value: ordersConn }
        { name: 'eh-conn', value: eventHubConn }
      ]
    }
    template: {
      containers: [
        {
          name: 'orders'
          image: usePlaceholderImages ? placeholderImage : '${acr.properties.loginServer}/shopdemo-orders:${imageTag}'
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'ConnectionStrings__OrdersDatabase', secretRef: 'db-conn' }
            { name: 'Services__Catalog__BaseUrl', value: 'https://${catalogApp.properties.configuration.ingress.fqdn}/' }
            { name: 'Services__Inventory__BaseUrl', value: 'https://${inventoryApp.properties.configuration.ingress.fqdn}/' }
            { name: 'Messaging__EventHubsConnectionString', secretRef: 'eh-conn' }
            { name: 'Messaging__EventHubName', value: eventHubName }
            { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsights.properties.ConnectionString }
          ]
          probes: [
            { type: 'Liveness', httpGet: { path: '/alive', port: 8080 }, initialDelaySeconds: 10, periodSeconds: 30 }
            { type: 'Readiness', httpGet: { path: '/health', port: 8080 }, initialDelaySeconds: 10, periodSeconds: 15 }
          ]
        }
      ]
      scale: { minReplicas: 1, maxReplicas: 5 }
    }
  }
}

// 8. Container App: Servidor MCP de IA (Hito 14b)
resource mcpApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${environmentName}-mcp'
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${pullIdentity.id}': {} }
  }
  dependsOn: [acrPullAssignment]
  properties: {
    managedEnvironmentId: acaEnv.id
    configuration: {
      ingress: { external: true, targetPort: 8080, transport: 'auto' }
      registries: usePlaceholderImages ? [] : [{ server: acr.properties.loginServer, identity: pullIdentity.id }]
    }
    template: {
      containers: [
        {
          name: 'mcp'
          image: usePlaceholderImages ? placeholderImage : '${acr.properties.loginServer}/shopdemo-mcp:${imageTag}'
          resources: { cpu: json('0.25'), memory: '0.5Gi' }
          env: [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'Services__Catalog__BaseUrl', value: 'https://${catalogApp.properties.configuration.ingress.fqdn}/' }
            { name: 'Services__Orders__BaseUrl', value: 'https://${ordersApp.properties.configuration.ingress.fqdn}/' }
            { name: 'Services__Inventory__BaseUrl', value: 'https://${inventoryApp.properties.configuration.ingress.fqdn}/' }
            { name: 'Services__Analytics__BaseUrl', value: 'https://${analyticsApp.properties.configuration.ingress.fqdn}/' }
            { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsights.properties.ConnectionString }
          ]
          probes: [
            { type: 'Liveness', httpGet: { path: '/alive', port: 8080 }, initialDelaySeconds: 10, periodSeconds: 30 }
            { type: 'Readiness', httpGet: { path: '/health', port: 8080 }, initialDelaySeconds: 10, periodSeconds: 15 }
          ]
        }
      ]
      scale: { minReplicas: 1, maxReplicas: 3 }
    }
  }
}

output acrLoginServer string = acr.properties.loginServer
output acrName string = acr.name
output appInsightsId string = appInsights.id
output catalogUrl string = 'https://${catalogApp.properties.configuration.ingress.fqdn}'
output ordersUrl string = 'https://${ordersApp.properties.configuration.ingress.fqdn}'
output inventoryUrl string = 'https://${inventoryApp.properties.configuration.ingress.fqdn}'
output analyticsUrl string = 'https://${analyticsApp.properties.configuration.ingress.fqdn}'
output mcpUrl string = 'https://${mcpApp.properties.configuration.ingress.fqdn}'
