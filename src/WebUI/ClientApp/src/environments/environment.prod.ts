export const environment = {
    production: true,
    // Empty means the same origin: the web project serves both the SPA and the API, and the
    // AuthorizeInterceptor only adds the bearer token to same-origin requests.
    apiBaseUrl: ""
};
