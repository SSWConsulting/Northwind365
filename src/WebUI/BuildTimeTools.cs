using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace Northwind.WebUI;

/// <summary>
/// Detects the tools that start the app at build or design time, without a database or the copied content files.
/// </summary>
internal static class BuildTimeTools
{
    // Entry assembly when 'Microsoft.Extensions.ApiDescription.Server' starts the app at build time to
    // generate the OpenAPI document
    private const string BuildTimeDocumentGenerator = "GetDocument.Insider";

    /// <summary>
    /// True under the build-time OpenAPI generator and under 'dotnet ef', which builds the host only to create the DbContexts.
    /// </summary>
    public static bool IsRunning =>
        Assembly.GetEntryAssembly()?.GetName().Name == BuildTimeDocumentGenerator || EF.IsDesignTime;
}
