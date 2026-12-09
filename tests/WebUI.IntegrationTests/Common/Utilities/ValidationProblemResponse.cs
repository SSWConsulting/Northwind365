using System.Net.Http.Json;

namespace Northwind.WebUI.IntegrationTests.Common.Utilities;

/// <summary>
/// The body of a 400 validation problem response: errors keyed by property name
/// </summary>
public record ValidationProblemResponse(string? Title, int Status, Dictionary<string, string[]> Errors);

public static class HttpResponseMessageExtensions
{
    public static async Task<ValidationProblemResponse> ReadValidationProblemAsync(this HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemResponse>(cancellationToken);
        return problem ?? throw new InvalidOperationException("The response did not contain a validation problem");
    }

    /// <summary>
    /// The file name from the Content-Disposition header
    /// </summary>
    public static string? GetDownloadFileName(this HttpResponseMessage response) =>
        response.Content.Headers.ContentDisposition?.FileNameStar ??
        response.Content.Headers.ContentDisposition?.FileName?.Trim('"');
}
