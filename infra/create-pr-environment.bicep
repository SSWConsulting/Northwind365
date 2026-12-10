// Creates or updates the preview for one pull request:
// - database northwind-pr-<n> on the preview SQL server
// - slot pr-<n> on the web app, running the given image as the PR identity
// One deployment does both, and running it again updates the image. It makes no role
// assignments: the PR identity already has AcrPull and is the preview server's Entra admin
// (main.bicep). Deploy with infra/scripts/pr-env-up.sh; delete with pr-env-down.sh.

@minValue(1)
param prNumber int

@description('Full image reference (contains a "/"), or just a tag of imageName in the registry.')
param imageTag string

param imageName string = 'northwind365'

param location string = resourceGroup().location

// Existing resources, all from the outputs of the northwind365-main deployment.
param acrName string
param appServiceName string
param previewSqlServerName string
param prIdentityName string
param appInsightsName string

@description('SKU of the preview database. Default: Basic, 5 DTU.')
param sqlDatabaseSku object = {
  name: 'Basic'
  tier: 'Basic'
  capacity: 5
}

var slotName = 'pr-${prNumber}'
var databaseName = 'northwind-pr-${prNumber}'

var tags = {
  project: 'northwind365'
  'pr-number': string(prNumber)
}

resource acr 'Microsoft.ContainerRegistry/registries@2025-11-01' existing = {
  name: acrName
}

resource previewSql 'Microsoft.Sql/servers@2025-01-01' existing = {
  name: previewSqlServerName
}

resource prIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2024-11-30' existing = {
  name: prIdentityName
}

resource appInsights 'Microsoft.Insights/components@2020-02-02' existing = {
  name: appInsightsName
}

var imageReference = contains(imageTag, '/') ? imageTag : '${acr.properties.loginServer}/${imageName}:${imageTag}'

module database 'modules/sqlDatabase.bicep' = {
  name: '${slotName}-database'
  params: {
    serverName: previewSql.name
    name: databaseName
    location: location
    tags: tags
    sku: sqlDatabaseSku
  }
}

module slot 'modules/appService-pr-slot.bicep' = {
  name: '${slotName}-slot'
  params: {
    appServiceName: appServiceName
    slotName: slotName
    location: location
    tags: tags
    imageReference: imageReference
    identityId: prIdentity.id
    identityClientId: prIdentity.properties.clientId
    sqlServerFqdn: previewSql.properties.fullyQualifiedDomainName
    // From the module output, so the slot (whose entrypoint migrates the database) waits for it.
    databaseName: database.outputs.name
    appInsightsConnectionString: appInsights.properties.ConnectionString
  }
}

output slotName string = slot.outputs.slotName
output databaseName string = database.outputs.name
output slotHostName string = slot.outputs.defaultHostName
output imageReference string = imageReference
