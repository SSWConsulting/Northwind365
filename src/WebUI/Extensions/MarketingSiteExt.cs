using Microsoft.Extensions.FileProviders;

namespace Northwind.WebUI.Extensions;

/// <summary>
/// Paths that split the site: the static marketing site at the root and the application under <see cref="App"/>.
/// </summary>
public static class SitePaths
{
    /// <summary>
    /// Path base of the application: the SPA, the API, the OpenAPI document and Scalar.
    /// </summary>
    public const string App = "/app";
}

public static class MarketingSiteExt
{
    private const string MarketingSiteFolder = "MarketingSite";
    private const string NotFoundPage = "404.html";

    // The marketing pages share the application's origin, so any script on them can read the SPA's sessionStorage
    // (refresh token). Only this origin's files and Google's tag may run; everything else is what index.html and
    // 404.html load. The application under /app does not get this header.
    private static readonly string ContentSecurityPolicy = string.Join("; ",
        // Anything not listed below (fonts, media, manifests, workers): this origin only. The pages load no fonts
        "default-src 'self'",
        // js/analytics.js and gtag.js. No 'unsafe-inline': an injected inline script or event handler does not run
        "script-src 'self' https://www.googletagmanager.com",
        // Google's hosts here and in connect-src are its documented policy for "Google Analytics without any Ads
        // features" (https://developers.google.com/tag-platform/security/guides/csp). Linking Ads or turning on
        // Google Signals needs the longer list on that page.
        // Our images; data: SVGs in bootstrap.min.css; GA image beacons
        "img-src 'self' data: https://www.googletagmanager.com https://*.google-analytics.com",
        // GA collection requests (fetch/sendBeacon)
        "connect-src 'self' https://www.googletagmanager.com https://*.google-analytics.com https://*.google.com",
        // Our style sheets; 'unsafe-inline' for the style="" attributes in the pages
        "style-src 'self' 'unsafe-inline'",
        // The two YouTube embeds in index.html
        "frame-src https://www.youtube.com",
        "object-src 'none'",
        "base-uri 'self'",
        "form-action 'self'",
        "frame-ancestors 'self'");

    /// <summary>
    /// Serves the static marketing site for every request whose path is not under <paramref name="appPath"/>.
    /// The branch is terminal: a root path that is not a marketing file gets the 404 page, so nothing at the
    /// root (for example <c>/api/...</c>) reaches routing. Every response of the branch carries a Content-Security-Policy.
    /// </summary>
    public static IApplicationBuilder UseMarketingSite(this IApplicationBuilder app, PathString appPath)
    {
        var fileProvider = CreateFileProvider(app.ApplicationServices);

        // StartsWithSegments uses the same rules as UsePathBase: whole segments, case-insensitive
        app.MapWhen(
            context => !context.Request.Path.StartsWithSegments(appPath),
            site =>
            {
                // First, so pages, assets and the 404 page all get it
                site.Use((context, next) =>
                {
                    context.Response.Headers.ContentSecurityPolicy = ContentSecurityPolicy;
                    return next(context);
                });
                site.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fileProvider });
                site.UseStaticFiles(new StaticFileOptions { FileProvider = fileProvider });
                site.Run(context => WriteNotFoundAsync(context, fileProvider));
            });

        return app;
    }

    /// <summary>
    /// Redirects <c>/app</c> to <c>/app/</c>, and a wrong-case path base such as <c>/APP/x</c> to <c>/app/x</c>,
    /// keeping the query string and any outer path base (for example an IIS virtual application: <c>/vdir/APP</c>
    /// to <c>/vdir/app/</c>). Runs after <c>UsePathBase(SitePaths.App)</c>.
    /// </summary>
    public static IApplicationBuilder UseAppCanonicalPath(this IApplicationBuilder app)
    {
        app.Use((context, next) =>
        {
            var request = context.Request;
            var pathBase = request.PathBase.Value ?? string.Empty;

            // UsePathBase appends the segment as the request spelled it to any outer path base, so only the end is ours.
            // The leading '/' in SitePaths.App makes this a whole-segment match
            var isCanonical = request.Path.HasValue && pathBase.EndsWith(SitePaths.App, StringComparison.Ordinal);
            if (isCanonical)
                return next(context);

            var outerPathBase = pathBase.EndsWith(SitePaths.App, StringComparison.OrdinalIgnoreCase)
                ? pathBase[..^SitePaths.App.Length]
                : pathBase;
            var path = request.Path.HasValue ? request.Path : new PathString("/");

            // Always starts with a single '/' and a segment, never '//host', so it cannot redirect off the site
            var location = new PathString(outerPathBase).Add(SitePaths.App).Add(path).ToUriComponent()
                + request.QueryString.ToUriComponent();

            // 308 keeps the method and body, so a POST to /APP/api/... is not turned into a GET
            context.Response.Redirect(location, permanent: true, preserveMethod: true);
            return Task.CompletedTask;
        });

        return app;
    }

    private static IFileProvider CreateFileProvider(IServiceProvider services)
    {
        // The files are linked Content in WebUI.csproj, copied next to the assembly. Tools that start the app without
        // them (build-time OpenAPI generation, 'dotnet ef') get an empty provider instead of an exception.
        var root = Path.Combine(AppContext.BaseDirectory, MarketingSiteFolder);
        if (Directory.Exists(root))
            return new PhysicalFileProvider(root);

        // Otherwise every root URL is an empty 404 while /health stays healthy: say so once at startup
        if (!BuildTimeTools.IsRunning)
        {
            services.GetRequiredService<ILoggerFactory>()
                .CreateLogger(typeof(MarketingSiteExt))
                .LogWarning(
                    "The marketing site folder {MarketingSitePath} does not exist, so every path outside {AppPath} returns 404",
                    root, SitePaths.App);
        }

        return new NullFileProvider();
    }

    private static async Task WriteNotFoundAsync(HttpContext context, IFileProvider fileProvider)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;

        if (!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method))
            return;

        var page = fileProvider.GetFileInfo(NotFoundPage);
        if (!page.Exists)
            return;

        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.ContentLength = page.Length;

        if (HttpMethods.IsHead(context.Request.Method))
            return;

        await context.Response.SendFileAsync(page, context.RequestAborted);
    }
}
