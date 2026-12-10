// One database on an existing SQL server. Used for the PR preview databases.

param serverName string
param name string
param location string
param tags object
param sku object

resource server 'Microsoft.Sql/servers@2025-01-01' existing = {
  name: serverName
}

resource database 'Microsoft.Sql/servers/databases@2025-01-01' = {
  parent: server
  name: name
  location: location
  tags: tags
  sku: sku
}

output name string = database.name
