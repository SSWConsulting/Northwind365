// A PR preview slot on the existing web app. Runs as the PR identity, against its own database
// on the preview SQL server. Same app settings function as production, so previews behave the same.

import { appSettings, linuxFxVersion, logsConfig } from 'appSettings.bicep'

param appServiceName string
param slotName string
param location string
param tags object

@description('Full image reference, e.g. acrx.azurecr.io/northwind365:pr-12-abc1234.')
param imageReference string

@description('Resource id of the PR identity.')
param identityId string
param identityClientId string

param sqlServerFqdn string
param databaseName string
param appInsightsConnectionString string

resource site 'Microsoft.Web/sites@2025-03-01' existing = {
  name: appServiceName
}

resource slot 'Microsoft.Web/sites/slots@2025-03-01' = {
  parent: site
  name: slotName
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
    serverFarmId: site.properties.serverFarmId
    httpsOnly: true
    clientAffinityEnabled: false
    siteConfig: {
      linuxFxVersion: linuxFxVersion(imageReference)
      acrUseManagedIdentityCreds: true
      acrUserManagedIdentityID: identityClientId
      alwaysOn: true
      healthCheckPath: '/health'
      http20Enabled: true
      minTlsVersion: '1.2'
      scmMinTlsVersion: '1.2'
      ftpsState: 'Disabled'
      appSettings: appSettings(sqlServerFqdn, databaseName, identityClientId, appInsightsConnectionString)
    }
  }
}

resource slotLogs 'Microsoft.Web/sites/slots/config@2025-03-01' = {
  parent: slot
  name: 'logs'
  properties: logsConfig()
}

output slotName string = slot.name
output defaultHostName string = slot.properties.defaultHostName
