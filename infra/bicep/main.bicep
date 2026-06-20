@description('Environment name')
param env string = 'dev'

@description('Azure region')
param location string = resourceGroup().location

var prefix = 'india-research-${env}'

// ─── App Service Plan ───────────────────────────────────────────────
resource appServicePlan 'Microsoft.Web/serverfarms@2023-01-01' = {
  name: '${prefix}-asp'
  location: location
  sku: { name: 'B2', tier: 'Basic' }
  properties: { reserved: true }
  kind: 'linux'
}

// ─── .NET 9 API App ─────────────────────────────────────────────────
resource apiApp 'Microsoft.Web/sites@2023-01-01' = {
  name: '${prefix}-api'
  location: location
  properties: {
    serverFarmId: appServicePlan.id
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|9.0'
      cors: {
        allowedOrigins: ['https://${prefix}-web.azurestaticapps.net']
        supportCredentials: true
      }
      appSettings: [
        { name: 'ASPNETCORE_ENVIRONMENT', value: env == 'prod' ? 'Production' : 'Development' }
        { name: 'AzureFoundry__Endpoint', value: '' }
        { name: 'AzureFoundry__ApiKey', value: '' }
        { name: 'AzureFoundry__ModelName', value: 'gpt-4o' }
        { name: 'ConnectionStrings__Redis', value: '' }
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: appInsights.properties.ConnectionString }
      ]
    }
    httpsOnly: true
  }
}

// ─── Static Web App (Angular) ────────────────────────────────────────
resource staticWebApp 'Microsoft.Web/staticSites@2023-01-01' = {
  name: '${prefix}-web'
  location: location
  sku: { name: 'Standard', tier: 'Standard' }
  properties: {
    buildProperties: {
      appLocation: '/frontend'
      outputLocation: 'dist/india-research-ai/browser'
    }
  }
}

// ─── Azure Cache for Redis ───────────────────────────────────────────
resource redis 'Microsoft.Cache/redis@2023-08-01' = {
  name: '${prefix}-redis'
  location: location
  properties: {
    sku: { name: 'Basic', family: 'C', capacity: 0 }
    enableNonSslPort: false
    minimumTlsVersion: '1.2'
  }
}

// ─── Application Insights ───────────────────────────────────────────
resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: '${prefix}-ai'
  location: location
  kind: 'web'
  properties: { Application_Type: 'web' }
}

// ─── Azure AI Foundry Hub ────────────────────────────────────────────
resource aiHub 'Microsoft.MachineLearningServices/workspaces@2024-04-01' = {
  name: '${prefix}-ai-hub'
  location: location
  kind: 'Hub'
  identity: { type: 'SystemAssigned' }
  properties: {
    friendlyName: 'IndiaResearchAI Foundry Hub'
    description: 'Azure AI Foundry hub for IndiaResearchAI multi-agent pipeline'
  }
}

// ─── Outputs ────────────────────────────────────────────────────────
output apiUrl string = 'https://${apiApp.properties.defaultHostName}'
output webUrl string = 'https://${staticWebApp.properties.defaultHostname}'
output appInsightsKey string = appInsights.properties.InstrumentationKey
