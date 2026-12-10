using Northwind.WebUI.Extensions;

namespace Northwind.WebUI.IntegrationTests.Common.Infrastructure.Web;

/// <summary>
/// Sends each request under the application's path base, so tests keep calling "/api/..." while the app answers
/// at "/app/api/...". Only the first request is rewritten: a redirect handler further down the chain follows
/// Location headers as they are.
/// </summary>
public class AppPathBaseHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is { IsAbsoluteUri: true } uri)
            request.RequestUri = new Uri(uri, SitePaths.App + uri.PathAndQuery);

        return base.SendAsync(request, cancellationToken);
    }
}
