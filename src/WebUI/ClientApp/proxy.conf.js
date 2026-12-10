const { env } = require('process');

const target = env.ASPNETCORE_HTTPS_PORT ? `https://localhost:${env.ASPNETCORE_HTTPS_PORT}` :
  env.ASPNETCORE_URLS ? env.ASPNETCORE_URLS.split(';')[0] : 'https://localhost:44376';

// The app runs under the /app path base (SitePaths.App in WebUI) on both servers, so paths are proxied as they are:
// /app/api/... on 'ng serve' goes to /app/api/... on the web project.
const PROXY_CONFIG = [
  {
    context: [
      "/app/api",
      "/app/openapi",
      "/app/scalar"
   ],
    proxyTimeout: 10000,
    target: target,
    secure: false,
    headers: {
      Connection: 'Keep-Alive'
    }
  }
]

module.exports = PROXY_CONFIG;
