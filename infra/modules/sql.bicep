// An Azure SQL logical server with Entra-only authentication. Its Entra admin is
// a user-assigned managed identity, so there is no SQL password anywhere.

param name string
param location string
param tags object

@description('Name of the managed identity that is the Entra admin. Used as the admin login name.')
param adminIdentityName string

@description('Client (application) id of the admin identity.')
param adminIdentityClientId string

@description('Principal (object) id of the admin identity.')
param adminIdentityPrincipalId string

@description('Which id of the admin identity goes into the admin sid. See infra/README.md, Troubleshooting.')
@allowed([
  'principalId'
  'clientId'
])
param adminSidSource string

@description('Databases to create on the server. Each is { name: string, sku: object }.')
param databases array = []

var adminSid = adminSidSource == 'clientId' ? adminIdentityClientId : adminIdentityPrincipalId

resource server 'Microsoft.Sql/servers@2025-01-01' = {
  name: name
  location: location
  tags: tags
  properties: {
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
    // Used only when the server is created: a server without a SQL login needs its Entra admin up front.
    // Later changes go through the administrators child resource below, because the server API
    // does not update this block on an existing server.
    administrators: {
      administratorType: 'ActiveDirectory'
      azureADOnlyAuthentication: true
      login: adminIdentityName
      principalType: 'Application'
      sid: adminSid
      tenantId: tenant().tenantId
    }
  }
}

// Declared as well as the inline block: on an existing server this is what applies a change of
// admin (for example switching adminSidSource). Same values as the inline block, so a redeploy
// with no change is a no-op.
resource admin 'Microsoft.Sql/servers/administrators@2025-01-01' = {
  parent: server
  name: 'ActiveDirectory'
  properties: {
    administratorType: 'ActiveDirectory'
    login: adminIdentityName
    sid: adminSid
    tenantId: tenant().tenantId
  }
}

// Keep SQL authentication off even if someone turns it on by hand. Applied after the admin,
// because Entra-only authentication needs an Entra admin.
resource entraOnly 'Microsoft.Sql/servers/azureADOnlyAuthentications@2025-01-01' = {
  parent: server
  name: 'Default'
  properties: {
    azureADOnlyAuthentication: true
  }
  dependsOn: [
    admin
  ]
}

// 0.0.0.0 - 0.0.0.0 is the documented "Allow Azure services and resources to access this server" rule.
// The runners never connect to SQL; only App Service does.
resource allowAzure 'Microsoft.Sql/servers/firewallRules@2025-01-01' = {
  parent: server
  name: 'AllowAllWindowsAzureIps'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource database 'Microsoft.Sql/servers/databases@2025-01-01' = [
  for db in databases: {
    parent: server
    name: db.name
    location: location
    tags: tags
    sku: db.sku
  }
]

output name string = server.name
output fullyQualifiedDomainName string = server.properties.fullyQualifiedDomainName
