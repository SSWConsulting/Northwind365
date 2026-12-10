// Container registry for the app image. Basic SKU, no admin user: App Service
// pulls with a managed identity and GitHub Actions pushes with its own Entra login.

param name string
param location string
param tags object

@description('Principal ids that may pull images (AcrPull).')
param pullPrincipalIds array

// https://learn.microsoft.com/azure/role-based-access-control/built-in-roles/containers#acrpull
var acrPullRoleId = '7f951dda-4ed3-4680-a7ca-43fe172d538d'

resource acr 'Microsoft.ContainerRegistry/registries@2025-11-01' = {
  name: name
  location: location
  tags: tags
  sku: {
    name: 'Basic'
  }
  properties: {
    adminUserEnabled: false
    publicNetworkAccess: 'Enabled'
    // Registry-wide roles (AcrPull, AcrPush, AcrDelete) as the bootstrap and the slots expect.
    // The newer ABAC mode would need repository-scoped roles instead.
    roleAssignmentMode: 'LegacyRegistryPermissions'
    policies: {
      // App Service pulls with a managed identity, which uses an ARM-audience token. Set explicitly so
      // the pulls do not depend on the registry's default or on a change made in the portal.
      azureADAuthenticationAsArmPolicy: {
        status: 'enabled'
      }
    }
  }
}

// The deployer's role assignment is limited by an ABAC condition to AcrPull for
// service principals (managed identities are service principals), so these are
// the only role assignments it can make.
resource acrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = [
  for principalId in pullPrincipalIds: {
    name: guid(acr.id, principalId, acrPullRoleId)
    scope: acr
    properties: {
      roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', acrPullRoleId)
      principalId: principalId
      principalType: 'ServicePrincipal'
    }
  }
]

output name string = acr.name
output loginServer string = acr.properties.loginServer
