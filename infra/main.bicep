// Thad the Barber infrastructure (issue #9). Deploy at subscription scope:
//   az deployment sub create --location eastus --parameters infra/nonprod.bicepparam
// See docs/environments.md for the one-time setup and the secrets to add after the first deploy.
targetScope = 'subscription'

import * as github from 'github.bicep'

@description('One hosted environment on the plan.')
type environmentConfig = {
  @description('Short name used in resource names: dev, test or prod.')
  name: string

  @description('ASPNETCORE_ENVIRONMENT for the API app.')
  aspnetEnvironment: string

  @description('GitHub environment whose jobs may deploy here (dev, test or production). The deploy identity trusts only that environment.')
  githubEnvironment: string

  @description('Browser origins the API allows besides its own web app (custom domains in prod). Seeded into Key Vault as Cors--AllowedOrigins--N.')
  extraCorsOrigins: string[]

  @description('Two Square alerts (email + SMS): a Square secret read by someone other than the API, and Square not connected. Prod only: nonprod uses the Square sandbox.')
  squareAlerts: bool?

  @description('Emails the shared action group when a contact-page question or issue arrives. On unless set to false.')
  contactAlerts: bool?

  @description('Three alerts for the shop\'s own texts (a send failed, a text not delivered, reminders not running; the last one only where the apps are always on). On unless set to false; texts are on wherever a Twilio Messaging Service is set, which is every environment for now.')
  textAlerts: bool?

  @description('Overrides the stage-wide restrictAppAccess for this environment, so one can stay public (client testing) while the others stay behind the allow list.')
  restrictAppAccess: bool?

  @description('Lets the admin (adminPrincipalId) sign with this environment\'s session-JWT key, so local runs under az login can issue session tokens. Dev only.')
  canAdminSignSessions: bool?

  @description('Gives the admin Storage Blob Data Contributor on this environment\'s media and content containers, for gallery and announcement edits in the portal. Otherwise Reader.')
  canAdminWriteMedia: bool?

  @description('Stops anonymous listing of the media container of this environment (publicAccess Blob). Turn on only after the UI that reads /api/gallery is live there (#204).')
  restrictMediaListing: bool?
}

@description('Stage used in shared resource names.')
@allowed([
  'nonprod'
  'prod'
])
param stage string

@description('Region. Also the last part of every resource name, so keep it short enough for the storage account (24 characters).')
param location string = 'eastus'

@description('App Service plan SKU. F1 is free and has no Always On; B1 turns Always On on.')
@allowed([
  'F1'
  'B1'
])
param planSku string

@description('Environments hosted on the plan. Each gets a web app, an API app, a Key Vault, App Insights and a media container.')
param environments environmentConfig[]

param nodeRuntime string = 'NODE|24-lts'

param dotnetRuntime string = 'DOTNETCORE|10.0'

@description('Log Analytics daily ingestion cap in GB. 0.15 GB/day keeps a month under the 5 GB free allowance.')
param logDailyCapGb string = '0.15'

@description('Monthly subscription budget in USD. One budget covers the whole subscription, so only one stage should create it.')
param budgetAmount int = 25

@description('Create the subscription budget. Prod turns it off so deploying prod never resets the budget nonprod owns.')
param createBudget bool = true

@description('First day of the first budget month (ISO 8601). Keep it fixed so re-runs make no changes.')
param budgetStartDate string

@description('Email that receives every alert (budget, Square).')
param alertEmail string

@description('US mobile number (10 digits) that gets the alerts by SMS too. Empty sends email only.')
param alertPhone string = ''

@description('Object ID of the owner. Gets Key Vault Secrets Officer on each vault so they can add the secrets. Empty skips it.')
param adminPrincipalId string = ''

param githubSubjectPrefix string = github.subjectPrefix

@description('Create the identity that pull requests use to run what-if (Reader on the subscription). One stage is enough.')
param createPreviewIdentity bool = false

@description('Put a CanNotDelete lock on the resource group. Remove the lock first to tear the stage down.')
param lockResourceGroup bool = true

@description('Deny public traffic to the apps except allowedIpRanges and Azure IPs (CI smoke tests). For nonprod; prod stays public.')
param restrictAppAccess bool

@description('Your public IPs or CIDRs. Allowed through the app restrictions and the Key Vault firewall.')
param allowedIpRanges string[] = []

@secure()
@description('Per-environment webhook keys by environment name, equal to Key Vault secret MediaWebhook--Key. An environment with a key gets its Event Grid subscription, so provide it only once the API of that environment with /api/webhooks/media is running (#204).')
param mediaWebhookKeys object = {}

param tags object = {
  app: 'thad-the-barber'
  stage: stage
}

// Naming: <type>-ttb-<env>-<region>, e.g. kv-ttb-prod-eastus (storage drops the hyphens).
resource rg 'Microsoft.Resources/resourceGroups@2024-03-01' = {
  name: 'rg-ttb-${stage}-${location}'
  location: location
  tags: tags
}

module shared 'modules/shared.bicep' = {
  scope: rg
  name: 'shared'
  params: {
    stage: stage
    location: location
    planSku: planSku
    logDailyCapGb: logDailyCapGb
    environments: environments
    githubSubjectPrefix: githubSubjectPrefix
    createPreviewIdentity: createPreviewIdentity
    lockResourceGroup: lockResourceGroup
    alertEmail: alertEmail
    alertPhone: alertPhone
    tags: tags
  }
}

module env 'modules/environment.bicep' = [
  for e in environments: {
    scope: rg
    name: 'env-${e.name}'
    params: {
      envName: e.name
      location: location
      planId: shared.outputs.planId
      workspaceId: shared.outputs.workspaceId
      storageName: shared.outputs.storageName
      mediaBaseUrl: '${shared.outputs.blobEndpoint}media-${e.name}'
      nodeRuntime: nodeRuntime
      dotnetRuntime: dotnetRuntime
      alwaysOn: planSku != 'F1'
      restrictAppAccess: e.?restrictAppAccess ?? restrictAppAccess
      allowedIpRanges: allowedIpRanges
      noIndex: stage != 'prod'
      aspnetEnvironment: e.aspnetEnvironment
      githubSubjectPrefix: githubSubjectPrefix
      githubEnvironment: e.githubEnvironment
      extraCorsOrigins: e.extraCorsOrigins
      adminPrincipalId: adminPrincipalId
      squareAlerts: e.?squareAlerts ?? false
      contactAlerts: e.?contactAlerts ?? true
      textAlerts: e.?textAlerts ?? true
      canAdminSignSessions: e.?canAdminSignSessions ?? false
      canAdminWriteMedia: e.?canAdminWriteMedia ?? false
      restrictMediaListing: e.?restrictMediaListing ?? false
      storageEventsTopicName: shared.outputs.storageEventsTopicName
      mediaWebhookKey: mediaWebhookKeys[?e.name] ?? ''
      actionGroupId: shared.outputs.actionGroupId
      tags: tags
    }
  }
]

// Pull requests preview infra changes with what-if (issue #10). Reader sees the current state; the custom role adds
// only the what-if and validate actions, so the preview identity can't create or change anything.
var reader = 'acdd72a7-3385-48ef-bd42-f606fba81ae7'

resource whatIfRole 'Microsoft.Authorization/roleDefinitions@2022-04-01' = if (createPreviewIdentity) {
  name: guid(subscription().id, 'ttb-what-if')
  properties: {
    roleName: 'TTB What-If Previewer'
    description: 'Runs ARM what-if and validate only. Pair with Reader and use --validation-level ProviderNoRbac.'
    type: 'CustomRole'
    assignableScopes: [
      subscription().id
    ]
    permissions: [
      {
        actions: [
          'Microsoft.Resources/deployments/whatIf/action'
          'Microsoft.Resources/deployments/validate/action'
        ]
        notActions: []
      }
    ]
  }
}

resource previewReader 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (createPreviewIdentity) {
  name: guid(subscription().id, 'github-preview', reader)
  properties: {
    principalId: shared.outputs.previewPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', reader)
  }
}

resource previewWhatIf 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (createPreviewIdentity) {
  name: guid(subscription().id, 'github-preview', 'ttb-what-if')
  properties: {
    principalId: shared.outputs.previewPrincipalId
    principalType: 'ServicePrincipal'
    roleDefinitionId: whatIfRole.id
  }
}

// The action group emails (and texts) the owner, so no separate addresses here.
var budgetContacts = {
  contactEmails: []
  contactGroups: [
    shared.outputs.actionGroupId
  ]
}

resource budget 'Microsoft.Consumption/budgets@2023-11-01' = if (createBudget) {
  name: 'budget-ttb-monthly'
  properties: {
    category: 'Cost'
    amount: budgetAmount
    timeGrain: 'Monthly'
    timePeriod: {
      startDate: budgetStartDate
    }
    notifications: {
      actual80: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 80
        thresholdType: 'Actual'
        contactEmails: budgetContacts.contactEmails
        contactGroups: budgetContacts.contactGroups
      }
      actual100: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 100
        thresholdType: 'Actual'
        contactEmails: budgetContacts.contactEmails
        contactGroups: budgetContacts.contactGroups
      }
      forecast100: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 100
        thresholdType: 'Forecasted'
        contactEmails: budgetContacts.contactEmails
        contactGroups: budgetContacts.contactGroups
      }
    }
  }
}

output resourceGroup string = rg.name
output storageAccount string = shared.outputs.storageName

@description('AZURE_CLIENT_ID repo variable, for the pull-request what-if. Empty when createPreviewIdentity is off.')
output previewClientId string = shared.outputs.previewClientId

output environments array = [
  for (e, i) in environments: {
    name: e.name
    webUrl: env[i].outputs.webUrl
    apiUrl: env[i].outputs.apiUrl
    keyVault: env[i].outputs.keyVaultName
    githubEnvironment: e.githubEnvironment
    deployClientId: env[i].outputs.deployClientId
  }
]
