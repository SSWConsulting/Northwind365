// Linux App Service plan, the container web app (production) and its permanent staging slot.

import { appSettings, linuxFxVersion, logsConfig } from 'appSettings.bicep'

param siteName string
param planName string
param location string
param tags object

param planSku string
param skuCapacity int

@description('Resource id of the user-assigned identity for production and staging.')
param identityId string
param identityClientId string

param sqlServerFqdn string
param databaseName string
param appInsightsConnectionString string

// The release pipeline owns the image (az webapp config container set), not this template.
// Bicep cannot leave linuxFxVersion out safely: a PUT of Microsoft.Web/sites with a siteConfig
// may reset it, and the documentation does not promise that it is kept. So deploy-infra.sh reads
// the image each slot runs now and passes it back in, and a redeploy leaves the images alone
// (what-if shows no change). Empty means the slot does not exist yet: it starts on a placeholder
// image until the first release replaces it.
@description('Current linuxFxVersion of the production slot. Empty on first deployment.')
param siteLinuxFxVersion string = ''

@description('Current linuxFxVersion of the staging slot. Empty on first deployment.')
param stagingLinuxFxVersion string = ''

// A small public image. Only runs until the first release; its health check may fail meanwhile.
var placeholderLinuxFxVersion = linuxFxVersion('mcr.microsoft.com/appsvc/staticsite:latest')

var settings = appSettings(sqlServerFqdn, databaseName, identityClientId, appInsightsConnectionString)

var siteConfigBase = {
  acrUseManagedIdentityCreds: true
  acrUserManagedIdentityID: identityClientId
  alwaysOn: true
  healthCheckPath: '/health'
  http20Enabled: true
  minTlsVersion: '1.2'
  scmMinTlsVersion: '1.2'
  ftpsState: 'Disabled'
  appSettings: settings
}

resource plan 'Microsoft.Web/serverfarms@2025-03-01' = {
  name: planName
  location: location
  tags: tags
  kind: 'linux'
  sku: {
    name: planSku
    capacity: skuCapacity
  }
  properties: {
    reserved: true // Linux
  }
}

resource site 'Microsoft.Web/sites@2025-03-01' = {
  name: siteName
  location: location
  tags: tags
  kind: 'app,linux,container'
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityId}': {}
    }
  }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    clientAffinityEnabled: false
    siteConfig: union(siteConfigBase, {
      linuxFxVersion: empty(siteLinuxFxVersion) ? placeholderLinuxFxVersion : siteLinuxFxVersion
    })
  }
}

resource siteLogs 'Microsoft.Web/sites/config@2025-03-01' = {
  parent: site
  name: 'logs'
  properties: logsConfig()
}

resource staging 'Microsoft.Web/sites/slots@2025-03-01' = {
  parent: site
  name: 'staging'
  location: location
  tags: tags
  kind: 'app,linux,container'
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityId}': {}
    }
  }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    clientAffinityEnabled: false
    siteConfig: union(siteConfigBase, {
      linuxFxVersion: empty(stagingLinuxFxVersion) ? placeholderLinuxFxVersion : stagingLinuxFxVersion
    })
  }
}

resource stagingLogs 'Microsoft.Web/sites/slots/config@2025-03-01' = {
  parent: staging
  name: 'logs'
  properties: logsConfig()
}

output siteName string = site.name
output planName string = plan.name
output defaultHostName string = site.properties.defaultHostName
output stagingHostName string = staging.properties.defaultHostName
