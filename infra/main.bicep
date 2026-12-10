// Northwind 365 on Azure: one container on App Service (production + staging slot),
// Azure SQL with managed identity auth, ACR, Log Analytics and Application Insights.
//
// Deploy with infra/scripts/deploy-infra.sh (deployment name northwind365-main). The
// workflows find every resource in the resource group by type (infra/scripts/azure-context.sh),
// so nothing environment-specific is committed. PR previews are added by create-pr-environment.bicep.
// See infra/README.md.

@description('Short name used in every resource name. Lowercase letters and digits only: it is part of the container registry name, which allows nothing else.')
@minLength(3)
@maxLength(16)
param projectName string = 'northwind365'

param location string = resourceGroup().location

@description('App Service plan SKU (Linux). P0v3 is the smallest Premium v3 size; it supports slots.')
param planSku string = 'P0v3'

@minValue(1)
param skuCapacity int = 1

@description('SKU of the production database. Default: Basic, 5 DTU.')
param sqlDatabaseSku object = {
  name: 'Basic'
  tier: 'Basic'
  capacity: 5
}

// Microsoft's doc "Create server with Microsoft Entra-only authentication enabled" says the sid is the
// Application ID for applications, and managed identities are applications. Microsoft's own tooling
// sets the identity's principal (object) id instead: .NET Aspire (Aspire.Hosting.Azure.Sql, v17.0.0)
// and the Azure Verified Module tests for avm/res/sql/server. principalId is the default because it is
// the field-proven value. See infra/README.md, Troubleshooting, for the symptom and the switch.
@description('Which id of each managed identity is the SQL Entra admin sid. principalId (object id) is what Aspire and the AVM tests use; the docs text says client (application) id. Switch to clientId if the container log shows "Login failed for user \'<token-identified principal>\'".')
@allowed([
  'principalId'
  'clientId'
])
param sqlAdminSidSource string = 'principalId'

@description('Current image of the production slot (linuxFxVersion). deploy-infra.sh fills it in; empty on first deployment.')
param siteLinuxFxVersion string = ''

@description('Current image of the staging slot (linuxFxVersion). deploy-infra.sh fills it in; empty on first deployment.')
param stagingLinuxFxVersion string = ''

// Same 4-character suffix as SSW.Website: stable per subscription and resource group,
// and keeps the globally unique names (ACR, web app, SQL servers) from colliding.
var suffix = substring(guid(subscription().subscriptionId, resourceGroup().id), 0, 4)

var tags = {
  project: projectName
}

var names = {
  acr: 'acr${projectName}${suffix}'
  appIdentity: 'id-${projectName}-app-${suffix}'
  prIdentity: 'id-${projectName}-pr-${suffix}'
  logAnalytics: 'log-${projectName}-${suffix}'
  appInsights: 'appi-${projectName}-${suffix}'
  sqlServer: 'sql-${projectName}-${suffix}'
  previewSqlServer: 'sql-${projectName}-preview-${suffix}'
  plan: 'plan-${projectName}-${suffix}'
  site: 'app-${projectName}-${suffix}'
}

var databaseName = 'northwind'

module identities 'modules/identities.bicep' = {
  name: 'identities'
  params: {
    appIdentityName: names.appIdentity
    prIdentityName: names.prIdentity
    location: location
    tags: tags
  }
}

module acr 'modules/acr.bicep' = {
  name: 'acr'
  params: {
    name: names.acr
    location: location
    tags: tags
    pullPrincipalIds: [
      identities.outputs.appIdentityPrincipalId
      identities.outputs.prIdentityPrincipalId
    ]
  }
}

module monitoring 'modules/monitoring.bicep' = {
  name: 'monitoring'
  params: {
    logAnalyticsName: names.logAnalytics
    appInsightsName: names.appInsights
    location: location
    tags: tags
  }
}

module sql 'modules/sql.bicep' = {
  name: 'sql'
  params: {
    name: names.sqlServer
    location: location
    tags: tags
    adminIdentityName: identities.outputs.appIdentityName
    adminIdentityClientId: identities.outputs.appIdentityClientId
    adminIdentityPrincipalId: identities.outputs.appIdentityPrincipalId
    adminSidSource: sqlAdminSidSource
    databases: [
      {
        name: databaseName
        sku: sqlDatabaseSku
      }
    ]
  }
}

// PR databases (northwind-pr-<n>) are added by create-pr-environment.bicep.
module previewSql 'modules/sql.bicep' = {
  name: 'sql-preview'
  params: {
    name: names.previewSqlServer
    location: location
    tags: tags
    adminIdentityName: identities.outputs.prIdentityName
    adminIdentityClientId: identities.outputs.prIdentityClientId
    adminIdentityPrincipalId: identities.outputs.prIdentityPrincipalId
    adminSidSource: sqlAdminSidSource
  }
}

module appService 'modules/appService.bicep' = {
  name: 'appService'
  params: {
    siteName: names.site
    planName: names.plan
    location: location
    tags: tags
    planSku: planSku
    skuCapacity: skuCapacity
    identityId: identities.outputs.appIdentityId
    identityClientId: identities.outputs.appIdentityClientId
    sqlServerFqdn: sql.outputs.fullyQualifiedDomainName
    databaseName: databaseName
    appInsightsConnectionString: monitoring.outputs.appInsightsConnectionString
    siteLinuxFxVersion: siteLinuxFxVersion
    stagingLinuxFxVersion: stagingLinuxFxVersion
  }
  // App Service only pulls once the identity can: wait for the AcrPull assignments.
  dependsOn: [
    acr
  ]
}

output acrName string = acr.outputs.name
output acrLoginServer string = acr.outputs.loginServer
output appServiceName string = appService.outputs.siteName
output appServicePlanName string = appService.outputs.planName
output appServiceHostName string = appService.outputs.defaultHostName
output stagingHostName string = appService.outputs.stagingHostName
output appIdentityName string = identities.outputs.appIdentityName
output appIdentityId string = identities.outputs.appIdentityId
output appIdentityClientId string = identities.outputs.appIdentityClientId
output appIdentityPrincipalId string = identities.outputs.appIdentityPrincipalId
output prIdentityName string = identities.outputs.prIdentityName
output prIdentityId string = identities.outputs.prIdentityId
output prIdentityClientId string = identities.outputs.prIdentityClientId
output prIdentityPrincipalId string = identities.outputs.prIdentityPrincipalId
output sqlServerName string = sql.outputs.name
output sqlServerFqdn string = sql.outputs.fullyQualifiedDomainName
output sqlDatabaseName string = databaseName
output previewSqlServerName string = previewSql.outputs.name
output previewSqlServerFqdn string = previewSql.outputs.fullyQualifiedDomainName
output appInsightsName string = monitoring.outputs.appInsightsName
output logAnalyticsName string = monitoring.outputs.logAnalyticsName
