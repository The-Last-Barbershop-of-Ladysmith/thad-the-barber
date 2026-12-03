// One environment (dev, test or prod): Key Vault, App Insights, the web and API apps, their role assignments,
// the CORS origin secrets, the environment's public media container and the identity GitHub deploys it with.

param envName string
param location string
param planId string
param workspaceId string
param storageName string
param mediaBaseUrl string
param nodeRuntime string
param dotnetRuntime string
param alwaysOn bool

@description('Tells the Express server to send noindex (every environment except prod).')
param noIndex bool

param aspnetEnvironment string

@description('Start of the GitHub OIDC subject claim, e.g. repo:<owner>@<id>/<repo>@<id>.')
param githubSubjectPrefix string

@description('GitHub environment (dev, test or production) whose jobs may sign in as this environment\'s deploy identity.')
param githubEnvironment string

param extraCorsOrigins string[]
param adminPrincipalId string
param restrictAppAccess bool
param allowedIpRanges string[]

@description('Deploy the Square alerts (prod only; nonprod uses the Square sandbox).')
param squareAlerts bool

@description('Deploy the alert that emails when a contact-page question or issue arrives.')
param contactAlerts bool

@description('Deploy the text alerts (#338). Leave on wherever texts are on (a Twilio Messaging Service is set): one of them fires when the reminder run is silent.')
param textAlerts bool

@description('Gives adminPrincipalId Key Vault Crypto User on the session-JWT key, for local runs (dev only).')
param canAdminSignSessions bool

@description('Gives adminPrincipalId Storage Blob Data Contributor on the media and content containers (gallery and announcement edits in the portal); otherwise Reader.')
param canAdminWriteMedia bool

@description('Stop anonymous listing of the media container (publicAccess Blob).')
param restrictMediaListing bool

@description('The shared storage system topic this subscription attaches to.')
param storageEventsTopicName string

@secure()
@description('Same value as Key Vault secret MediaWebhook--Key. Empty skips the subscription and leaves an existing one untouched.')
param mediaWebhookKey string

param actionGroupId string
param tags object

var keyVaultSecretsUser = '4633458b-17de-408a-b874-0445c86b69e6'
var keyVaultSecretsOfficer = 'b86a8fe4-44ce-4948-aee5-eccb2c155cd7'
var keyVaultCryptoUser = '12338af0-0e69-4776-bea7-57ae8d297424'
var websiteContributor = 'de139f84-1756-47ae-9be6-808fbbe84772'
var storageBlobDataContributor = 'ba92f5b4-2d11-453d-a403-e96b0029c9fe'
var storageBlobDataReader = '2a2b9908-6ea1-4ae2-8e65-a410df84e7d1'
var adminMediaRole = canAdminWriteMedia ? storageBlobDataContributor : storageBlobDataReader

var webAppName = 'as-ttb-ui-${envName}-${location}'
var apiAppName = 'as-ttb-api-${envName}-${location}'
var webOrigin = 'https://${webAppName}.azurewebsites.net'
var corsOrigins = concat([
  webOrigin
], extraCorsOrigins)

// Built from the name so the apps (which need the URI) can be created before the vault (whose firewall needs their IPs).
var keyVaultName = 'kv-ttb-${envName}-${location}'

// Key Vault IP rules take a bare address for a single host.
var yourIps = map(allowedIpRanges, ip => endsWith(ip, '/32') ? replace(ip, '/32', '') : ip)

// Square sends sandbox webhooks (#31) from these (https://developer.squareup.com/docs/webhooks/overview#static-ip-address).
// Only the IP-restricted nonprod APIs, which use the sandbox, need them.
var squareSandboxWebhookIps = [
  '54.212.177.79'
  '107.20.218.8'
]

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: 'ai-ttb-${envName}-${location}'
  location: location
  tags: tags
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: workspaceId
    IngestionMode: 'LogAnalytics'
  }
}

resource keyVault 'Microsoft.KeyVault/vaults@2024-11-01' = {
  name: keyVaultName
  location: location
  tags: tags
  properties: {
    tenantId: tenant().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 90
    enablePurgeProtection: true
    // Firewall: only the apps' outbound IPs and yours. ARM deployments (the CORS secrets, the JWT key) aren't affected.
    // On F1 the outbound IPs are shared and can change if Azure moves the app; re-deploy to refresh them.
    networkAcls: {
      defaultAction: 'Deny'
      bypass: 'AzureServices'
      ipRules: map(union(split(web.outputs.possibleOutboundIps, ','), split(api.outputs.possibleOutboundIps, ','), yourIps), ip => {
        value: ip
      })
    }
  }
}

// Every vault operation goes to Log Analytics, so reads of the Square secrets can be audited and alerted on (#23).
resource keyVaultAudit 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  name: 'audit-to-log-analytics'
  scope: keyVault
  properties: {
    workspaceId: workspaceId
    // The resource-specific AZKVAuditLogs table: smaller rows and typed columns, unlike the shared AzureDiagnostics.
    logAnalyticsDestinationType: 'Dedicated'
    logs: [
      {
        category: 'AuditEvent'
        enabled: true
      }
    ]
  }
}

module squareAlert 'square-alerts.bicep' = if (squareAlerts) {
  name: 'square-alerts-${envName}'
  params: {
    envName: envName
    location: location
    workspaceId: workspaceId
    keyVaultName: keyVault.name
    apiPrincipalId: api.outputs.principalId
    actionGroupId: actionGroupId
    tags: tags
  }
}

module contactAlert 'contact-alerts.bicep' = if (contactAlerts) {
  name: 'contact-alerts-${envName}'
  params: {
    envName: envName
    location: location
    workspaceId: workspaceId
    actionGroupId: actionGroupId
    storageName: storageName
    tags: tags
  }
}

module textAlert 'text-alerts.bicep' = if (textAlerts) {
  name: 'text-alerts-${envName}'
  params: {
    envName: envName
    location: location
    workspaceId: workspaceId
    actionGroupId: actionGroupId
    isAlwaysOn: alwaysOn
    tags: tags
  }
}

// Non-sensitive and owned by Bicep, so re-seeding on every run is safe.
resource corsSecrets 'Microsoft.KeyVault/vaults/secrets@2024-11-01' = [
  for (origin, i) in corsOrigins: {
    parent: keyVault
    name: 'Cors--AllowedOrigins--${i}'
    properties: {
      value: origin
      contentType: 'text/plain'
    }
  }
]

// ES256 session-JWT signing key. Key Vault generates it and it never leaves the vault.
// ARM creates keys only if they don't exist, so re-runs don't rotate it.
resource sessionJwtKey 'Microsoft.KeyVault/vaults/keys@2024-11-01' = {
  parent: keyVault
  name: 'session-jwt-signing'
  properties: {
    kty: 'EC'
    curveName: 'P-256'
    keyOps: [
      'sign'
      'verify'
    ]
  }
}

resource mediaContainer 'Microsoft.Storage/storageAccounts/blobServices/containers@2024-01-01' = {
  name: '${storageName}/default/media-${envName}'
  properties: {
    // 'Blob' serves a file by its exact URL only, since the API does the listing (#204).
    publicAccess: restrictMediaListing ? 'Blob' : 'Container'
  }
}

// Holds announcements.json. Private, so scheduled and expired announcements are only ever read by the API.
resource contentContainer 'Microsoft.Storage/storageAccounts/blobServices/containers@2024-01-01' = {
  name: '${storageName}/default/content-${envName}'
  properties: {
    publicAccess: 'None'
  }
}

module mediaEvents 'media-events.bicep' = if (!empty(mediaWebhookKey)) {
  name: 'media-events-${envName}'
  params: {
    envName: envName
    topicName: storageEventsTopicName
    apiUrl: api.outputs.url
    webhookKey: mediaWebhookKey
  }
  dependsOn: [
    contentContainer
    mediaContainer
  ]
}

module web 'app-service.bicep' = {
  name: '${envName}-ui'
  params: {
    name: webAppName
    location: location
    planId: planId
    runtime: nodeRuntime
    alwaysOn: alwaysOn
    restrictAccess: restrictAppAccess
    allowedIpRanges: allowedIpRanges
    tags: tags
    appSettings: {
      APPLICATIONINSIGHTS_CONNECTION_STRING: appInsights.properties.ConnectionString
      API_ORIGIN: 'https://${apiAppName}.azurewebsites.net'
      MEDIA_BASE_URL: mediaBaseUrl
      NOINDEX: string(noIndex)
      // Mount the zip (~25,000 node_modules files) instead of Kudu unpacking it, which 504'd on deploy.
      WEBSITE_RUN_FROM_PACKAGE: '1'
      // The 230 s default killed a slow Free-plan cold start (236 s on 2026-11-14) and left the site stopped.
      WEBSITES_CONTAINER_START_TIME_LIMIT: '600'
    }
  }
}

module api 'app-service.bicep' = {
  name: '${envName}-api'
  params: {
    name: apiAppName
    location: location
    planId: planId
    runtime: dotnetRuntime
    alwaysOn: alwaysOn
    restrictAccess: restrictAppAccess
    allowedIpRanges: concat(allowedIpRanges, squareSandboxWebhookIps)
    allowEventGrid: true
    tags: tags
    appSettings: {
      APPLICATIONINSIGHTS_CONNECTION_STRING: appInsights.properties.ConnectionString
      ASPNETCORE_ENVIRONMENT: aspnetEnvironment
      // App Service terminates TLS; this lets the API see X-Forwarded-Proto (so HSTS is sent on HTTPS requests) and the
      // client IP from X-Forwarded-For (the rate limits are per client IP).
      ASPNETCORE_FORWARDEDHEADERS_ENABLED: 'true'
      // A slow Free-plan cold start passed the 230 s default on 2026-12-02, so the deploy failed and the site was left stopped.
      WEBSITES_CONTAINER_START_TIME_LIMIT: '600'
    }
  }
}

resource webSecretsUser 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, webAppName, keyVaultSecretsUser)
  scope: keyVault
  properties: {
    principalId: web.outputs.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUser)
  }
}

resource apiSecretsUser 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, apiAppName, keyVaultSecretsUser)
  scope: keyVault
  properties: {
    principalId: api.outputs.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUser)
  }
}

resource apiJwtSigner 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(sessionJwtKey.id, apiAppName, keyVaultCryptoUser)
  scope: sessionJwtKey
  properties: {
    principalId: api.outputs.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultCryptoUser)
  }
}

resource adminJwtSigner 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (canAdminSignSessions && !empty(adminPrincipalId)) {
  name: guid(sessionJwtKey.id, 'admin', keyVaultCryptoUser)
  scope: sessionJwtKey
  properties: {
    principalId: adminPrincipalId
    principalType: 'User'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultCryptoUser)
  }
}

resource adminSecretsOfficer 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(adminPrincipalId)) {
  name: guid(keyVault.id, 'admin', keyVaultSecretsOfficer)
  scope: keyVault
  properties: {
    principalId: adminPrincipalId
    principalType: 'User'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsOfficer)
  }
}

// The storage account has shared keys off, so even Owner needs a data role to see or upload blobs.
resource adminMedia 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(adminPrincipalId)) {
  name: guid(mediaContainer.id, 'admin', adminMediaRole)
  scope: mediaContainer
  properties: {
    principalId: adminPrincipalId
    principalType: 'User'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', adminMediaRole)
  }
}

// Reads the gallery and announcement images, and (from the admin area) adds and deletes them. The API checks every file
// it stores is a JPEG, PNG, WebP or AVIF under 8 MB, and only an allowed Google account can ask. The earlier Reader
// assignment is left in place by an incremental deployment; it can be removed by hand.
resource apiMediaWriter 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(mediaContainer.id, apiAppName, storageBlobDataContributor)
  scope: mediaContainer
  properties: {
    principalId: api.outputs.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageBlobDataContributor)
  }
}

// Reads announcements.json and reviews.json, and writes one contact/ file per contact-page message (#286).
resource apiContentWriter 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(contentContainer.id, apiAppName, storageBlobDataContributor)
  scope: contentContainer
  properties: {
    principalId: api.outputs.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', storageBlobDataContributor)
  }
}

resource adminContent 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(adminPrincipalId)) {
  name: guid(contentContainer.id, 'admin', adminMediaRole)
  scope: contentContainer
  properties: {
    principalId: adminPrincipalId
    principalType: 'User'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', adminMediaRole)
  }
}

// GitHub Actions deploys with this identity (issue #10): OIDC, no stored secret. It trusts only jobs that run in
// this environment's GitHub environment, and can deploy only this environment's two apps.
resource deployIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2024-11-30' = {
  name: 'id-ttb-deploy-${envName}-${location}'
  location: location
  tags: tags

  resource github 'federatedIdentityCredentials' = {
    name: 'github-${githubEnvironment}'
    properties: {
      issuer: 'https://token.actions.githubusercontent.com'
      subject: '${githubSubjectPrefix}:environment:${githubEnvironment}'
      audiences: [
        'api://AzureADTokenExchange'
      ]
    }
  }
}

resource webSite 'Microsoft.Web/sites@2024-11-01' existing = {
  name: webAppName
}

resource apiSite 'Microsoft.Web/sites@2024-11-01' existing = {
  name: apiAppName
}

resource deployWeb 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(webAppName, 'github-deploy', websiteContributor)
  scope: webSite
  dependsOn: [
    web
  ]
  properties: {
    principalId: deployIdentity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', websiteContributor)
  }
}

resource deployApi 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(apiAppName, 'github-deploy', websiteContributor)
  scope: apiSite
  dependsOn: [
    api
  ]
  properties: {
    principalId: deployIdentity.properties.principalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', websiteContributor)
  }
}

output webUrl string = web.outputs.url
output apiUrl string = api.outputs.url
output keyVaultName string = keyVault.name

@description('AZURE_CLIENT_ID variable of the matching GitHub environment.')
output deployClientId string = deployIdentity.properties.clientId
