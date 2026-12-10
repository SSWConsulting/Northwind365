using System.Text.RegularExpressions;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Site;

/// <summary>
/// The marketing pages' Content-Security-Policy (MarketingSiteExt) allows scripts only from files on this origin and
/// from Google's tag. A script the policy blocks fails silently in the browser, so these checks fail here instead.
/// They read the copied site in the test output and need no database.
/// </summary>
public partial class MarketingSiteFileTests
{
    private static readonly string SiteFolder = Path.Combine(AppContext.BaseDirectory, "MarketingSite");

    private static readonly HashSet<string> JavaScriptTypes =
        new(StringComparer.OrdinalIgnoreCase) { "text/javascript", "application/javascript", "module" };

    public static TheoryData<string> Pages => new(
        Directory.EnumerateFiles(SiteFolder, "*.html").Select(Path.GetFileName).OfType<string>());

    [Fact]
    public void Site_ShouldBeCopiedToTheOutput()
    {
        // Arrange
        var page = Path.Combine(SiteFolder, "index.html");

        // Act
        var exists = File.Exists(page);

        // Assert
        exists.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Page_ShouldOnlyLoadScriptsFromAllowedSources(string page)
    {
        // Arrange
        var html = File.ReadAllText(Path.Combine(SiteFolder, page));

        // Act
        var scripts = ScriptElement().Matches(html);

        // Assert
        foreach (Match script in scripts)
        {
            // A data block (for example type="application/ld+json") is not run, so the policy does not apply to it
            var type = ScriptType().Match(script.Groups["attributes"].Value);
            if (type.Success && !JavaScriptTypes.Contains(type.Groups["type"].Value))
                continue;

            var src = ScriptSource().Match(script.Groups["attributes"].Value);
            src.Success.Should().BeTrue($"{page} must not have an inline script (put it in js/): {script.Value}");
            script.Groups["body"].Value.Should().BeNullOrWhiteSpace($"{page} must not have an inline script body");

            var url = src.Groups["url"].Value;
            var isSameOrigin = !url.Contains(':', StringComparison.Ordinal) && !url.StartsWith("//", StringComparison.Ordinal);
            var isAllowed = isSameOrigin || url.StartsWith("https://www.googletagmanager.com/", StringComparison.Ordinal);
            isAllowed.Should().BeTrue($"{page} loads '{url}', which the Content-Security-Policy does not allow");
        }
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Page_ShouldNotUseInlineEventHandlersOrJavaScriptUrls(string page)
    {
        // Arrange
        var html = File.ReadAllText(Path.Combine(SiteFolder, page));

        // Act
        var inlineScript = InlineScriptAttribute().Matches(html).Select(m => m.Value);

        // Assert
        inlineScript.Should().BeEmpty($"the Content-Security-Policy blocks inline script in {page}");
    }

    [GeneratedRegex(@"<script(?<attributes>[^>]*)>(?<body>.*?)</script\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ScriptElement();

    [GeneratedRegex(@"\ssrc\s*=\s*[""'](?<url>[^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex ScriptSource();

    [GeneratedRegex(@"\stype\s*=\s*[""']?(?<type>[^""'\s>]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ScriptType();

    // Only inside a tag: an on...= attribute, or a javascript: URL in an attribute that takes a URL. Page text is not matched.
    [GeneratedRegex(@"<[^>]*\son[a-z]+\s*=[^>]*>|<[^>]*\s(?:href|src|action|formaction)\s*=\s*[""']?\s*javascript:[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex InlineScriptAttribute();
}
