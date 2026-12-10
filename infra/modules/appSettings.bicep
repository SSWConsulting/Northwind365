// The app settings of every slot: production, staging and each PR preview.
// One function, so the slots cannot drift apart. Only the database and the
// identity change between them.
//
// None of these are slot-sticky: a swap moves them with the image, and that is
// fine because production and staging get the same values.

@export()
@description('App settings for a slot, as the name/value array that siteConfig.appSettings expects.')
func appSettings(
  sqlServerFqdn string,
  databaseName string,
  identityClientId string,
  appInsightsConnectionString string
) array => [
  {
    // Managed identity login. User Id picks the user-assigned identity by its client id.
    name: 'ConnectionStrings__Northwind'
    value: 'Server=tcp:${sqlServerFqdn},1433;Database=${databaseName};Authentication=Active Directory Managed Identity;User Id=${identityClientId};Encrypt=True;'
  }
  {
    // Tells DefaultAzureCredential and ManagedIdentityCredential (Azure.Identity) which user-assigned
    // identity to use: the slots have no system-assigned one. No app code uses a token credential
    // today (SQL names the identity in its connection string above); this is for the next Azure SDK
    // client. The Azure Monitor exporter does not use it: UseAzureMonitor() with no Credential sends
    // with the instrumentation key in APPLICATIONINSIGHTS_CONNECTION_STRING, which works because
    // monitoring.bicep leaves local authentication on (DisableLocalAuth unset). Turning local
    // authentication off would need a Credential in UseAzureMonitor() and a Monitoring Metrics
    // Publisher role assignment for the identity.
    name: 'AZURE_CLIENT_ID'
    value: identityClientId
  }
  {
    name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
    value: appInsightsConnectionString
  }
  {
    // App Service terminates TLS; trust its X-Forwarded-* headers so redirects and links use https.
    name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED'
    value: 'true'
  }
  {
    name: 'WEBSITES_PORT'
    value: '8080'
  }
  {
    // The entrypoint runs migrations (and seeds an empty database) before the web app starts.
    name: 'WEBSITES_CONTAINER_START_TIME_LIMIT'
    value: '600'
  }
  {
    name: 'WEBSITES_ENABLE_APP_SERVICE_STORAGE'
    value: 'false'
  }
  {
    name: 'WEBSITE_SWAP_WARMUP_PING_PATH'
    value: '/health'
  }
  {
    name: 'WEBSITE_SWAP_WARMUP_PING_STATUSES'
    value: '200'
  }
  {
    name: 'Seed__Enabled'
    value: 'true'
  }
  {
    // Bicep creates every database at the intended SKU. The migrator must never create one.
    name: 'Database__CreateIfMissing'
    value: 'false'
  }
]

@export()
@description('The linuxFxVersion of a container image reference.')
func linuxFxVersion(imageReference string) string => 'DOCKER|${imageReference}'

@export()
@description('Container logs to the App Service file system, kept for a short time. Read them with az webapp log download.')
func logsConfig() object => {
  httpLogs: {
    fileSystem: {
      enabled: true
      retentionInDays: 3
      retentionInMb: 35
    }
  }
  applicationLogs: {
    fileSystem: {
      level: 'Information'
    }
  }
  detailedErrorMessages: {
    enabled: false
  }
  failedRequestsTracing: {
    enabled: false
  }
}
