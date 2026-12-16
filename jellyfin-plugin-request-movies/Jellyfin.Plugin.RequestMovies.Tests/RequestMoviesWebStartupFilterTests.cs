using System;
using System.IO;
using System.Threading.Tasks;
using Jellyfin.Plugin.RequestMovies.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Jellyfin.Plugin.RequestMovies.Tests;

public class RequestMoviesWebStartupFilterTests
{
    [Fact]
    public async Task InjectsClientScriptIntoJellyfinWebShellOnlyOnce()
    {
        const string html = "<html><body></body></html>";

        var result = await ExecuteAsync("/web/index.html", html);

        Assert.Equal(1, CountOccurrences(result, "/RequestMovies/client.js"));
        Assert.Contains("<script src=\"/RequestMovies/client.js\" defer></script>", result);
    }

    [Fact]
    public async Task LeavesNonWebResponsesUnchanged()
    {
        const string html = "<html><body>content</body></html>";

        var result = await ExecuteAsync("/api/system/info", html);

        Assert.Equal(html, result);
    }

    [Fact]
    public async Task DoesNotAddASecondScriptWhenALegacyLoaderIsPresent()
    {
        const string html = "<html><body><script src=\"/RequestMovies/client.js?v=1.2.9\"></script></body></html>";

        var result = await ExecuteAsync("/web/index.html", html);

        Assert.Equal(1, CountOccurrences(result, "/RequestMovies/client.js"));
    }

    [Fact]
    public async Task PreservesReverseProxyPathWhenInjectingClientScript()
    {
        var result = await ExecuteAsync("/web/index.html", "<html><body></body></html>", "/jellyfin");

        Assert.Contains("src=\"/jellyfin/RequestMovies/client.js\"", result);
    }

    private static async Task<string> ExecuteAsync(string requestPath, string responseHtml, string pathBase = "")
    {
        var appBuilder = new ApplicationBuilder(new ServiceCollection().BuildServiceProvider());
        var filter = new RequestMoviesWebStartupFilter();
        var configureApp = filter.Configure(app => app.Run(async context =>
        {
            context.Response.ContentType = "text/html; charset=utf-8";
            await context.Response.WriteAsync(responseHtml);
        }));
        configureApp(appBuilder);

        var responseBody = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = new PathString(requestPath);
        context.Request.PathBase = new PathString(pathBase);
        context.Response.Body = responseBody;

        await appBuilder.Build()(context);
        responseBody.Position = 0;
        using var reader = new StreamReader(responseBody);
        return await reader.ReadToEndAsync();
    }

    private static int CountOccurrences(string value, string search)
    {
        var count = 0;
        var offset = 0;
        while ((offset = value.IndexOf(search, offset, StringComparison.Ordinal)) >= 0)
        {
            count++;
            offset += search.Length;
        }

        return count;
    }
}
