using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Northwind.WebUI.Extensions;

namespace Northwind.WebUI.IntegrationTests.Middleware;

/// <summary>
/// Runs <see cref="MarketingSiteExt.UseAppCanonicalPath"/> on its own, with the path base that UsePathBase would leave,
/// including an outer path base such as an IIS virtual application. Needs no database.
/// </summary>
public class AppCanonicalPathTests
{
    private const string NextRan = "next";

    [Theory]
    [InlineData("/app", "/")]
    [InlineData("/app", "/api/products")]
    [InlineData("/vdir/app", "/")]
    [InlineData("/vdir/app", "/api/products")]
    public async Task Should_PassTheRequestOn_WhenThePathIsCanonical(string pathBase, string path)
    {
        // Arrange
        var context = CreateContext(pathBase, path);

        // Act
        await InvokeAsync(context);

        // Assert
        context.Items.Should().ContainKey(NextRan);
        context.Response.Headers.Location.Should().BeEmpty();
    }

    [Theory]
    [InlineData("/app", "", "", "/app/")]
    [InlineData("/app", "", "?tab=1", "/app/?tab=1")]
    [InlineData("/APP", "/x", "?y=1", "/app/x?y=1")]
    [InlineData("/vdir/app", "", "", "/vdir/app/")]
    [InlineData("/vdir/APP", "/x", "?y=1", "/vdir/app/x?y=1")]
    [InlineData("/VDir/App", "/x", "", "/VDir/app/x")]
    [InlineData("/v dir/APP", "/a b", "", "/v%20dir/app/a%20b")]
    [InlineData("/APP", "//evil.example", "", "/app//evil.example")]
    [InlineData("", "/x", "", "/app/x")]
    public async Task Should_RedirectToTheCanonicalPath_KeepingTheOuterPathBase(
        string pathBase, string path, string query, string expectedLocation)
    {
        // Arrange
        var context = CreateContext(pathBase, path, query);

        // Act
        await InvokeAsync(context);

        // Assert
        context.Items.Should().NotContainKey(NextRan);
        context.Response.StatusCode.Should().Be(StatusCodes.Status308PermanentRedirect);
        context.Response.Headers.Location.ToString().Should().Be(expectedLocation);
    }

    private static DefaultHttpContext CreateContext(string pathBase, string path, string query = "")
    {
        var context = new DefaultHttpContext();
        context.Request.PathBase = new PathString(pathBase);
        context.Request.Path = new PathString(path);
        context.Request.QueryString = new QueryString(query);
        return context;
    }

    private static Task InvokeAsync(HttpContext context)
    {
        var app = new ApplicationBuilder(new ServiceCollection().BuildServiceProvider());
        app.UseAppCanonicalPath();
        app.Run(c =>
        {
            c.Items[NextRan] = true;
            return Task.CompletedTask;
        });

        return app.Build()(context);
    }
}
