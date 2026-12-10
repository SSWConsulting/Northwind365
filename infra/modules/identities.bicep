// Two user-assigned identities:
// - app: production and the staging slot. Pulls images, Entra admin of the production SQL server.
// - pr:  every PR preview slot. Pulls images, Entra admin of the preview SQL server.
// PR code never runs as the app identity, so it can never reach production data.

param appIdentityName string
param prIdentityName string
param location string
param tags object

resource appIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2024-11-30' = {
  name: appIdentityName
  location: location
  tags: tags
}

resource prIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2024-11-30' = {
  name: prIdentityName
  location: location
  tags: tags
}

output appIdentityId string = appIdentity.id
output appIdentityName string = appIdentity.name
output appIdentityClientId string = appIdentity.properties.clientId
output appIdentityPrincipalId string = appIdentity.properties.principalId
output prIdentityId string = prIdentity.id
output prIdentityName string = prIdentity.name
output prIdentityClientId string = prIdentity.properties.clientId
output prIdentityPrincipalId string = prIdentity.properties.principalId
