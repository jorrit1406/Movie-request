using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.RequestMovies.Services;

public sealed class RequestMoviesWebStartupFilter : IStartupFilter
{
    private const string ClientScriptPath = "/RequestMovies/client.js";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use(InjectClientScriptAsync);
            next(app);
        };
    }

    private static async Task InjectClientScriptAsync(HttpContext context, Func<Task> next)
    {
        if (!HttpMethods.IsGet(context.Request.Method) || !IsWebAppShell(context.Request.Path))
        {
            await next().ConfigureAwait(false);
            return;
        }

        context.Request.Headers.Remove("Accept-Encoding");
        context.Request.Headers.Remove("Range");
        context.Request.Headers.Remove("If-Range");
        context.Request.Headers.Remove("If-None-Match");
        context.Request.Headers.Remove("If-Modified-Since");

        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await next().ConfigureAwait(false);
        }
        finally
        {
            context.Response.Body = originalBody;
        }

        buffer.Position = 0;
        if (context.Response.StatusCode != StatusCodes.Status200OK
            || context.Response.ContentType?.Contains("text/html", StringComparison.OrdinalIgnoreCase) != true)
        {
            await buffer.CopyToAsync(originalBody, context.RequestAborted).ConfigureAwait(false);
            return;
        }

        string html;
        using (var reader = new StreamReader(buffer, Encoding.UTF8, true, leaveOpen: true))
        {
            html = await reader.ReadToEndAsync().ConfigureAwait(false);
        }

        var closingBodyIndex = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        if (closingBodyIndex < 0 || html.Contains(ClientScriptPath, StringComparison.OrdinalIgnoreCase))
        {
            buffer.Position = 0;
            await buffer.CopyToAsync(originalBody, context.RequestAborted).ConfigureAwait(false);
            return;
        }

        var webAppBasePath = GetWebAppBasePath(context.Request.PathBase, context.Request.Path);
        var scriptPath = webAppBasePath.Add(new PathString(ClientScriptPath)).Value;
        var scriptTag = $"<script src=\"{HtmlEncoder.Default.Encode(scriptPath!)}\" defer></script>\n";
        html = html.Insert(closingBodyIndex, scriptTag);

        var bytes = Encoding.UTF8.GetBytes(html);
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.ContentLength = bytes.Length;
        context.Response.Headers["Cache-Control"] = "no-cache, no-store, must-revalidate";
        context.Response.Headers.Remove("ETag");
        context.Response.Headers.Remove("Last-Modified");
        context.Response.Headers.Remove("Accept-Ranges");
        await originalBody.WriteAsync(bytes, context.RequestAborted).ConfigureAwait(false);
    }

    private static bool IsWebAppShell(PathString path)
    {
        var value = path.Value;
        return value is not null
            && (value.EndsWith("/web/index.html", StringComparison.OrdinalIgnoreCase)
                || value.EndsWith("/web/", StringComparison.OrdinalIgnoreCase)
                || value.EndsWith("/web", StringComparison.OrdinalIgnoreCase));
    }

    private static PathString GetWebAppBasePath(PathString pathBase, PathString path)
    {
        var pathValue = path.Value;
        if (pathValue is null)
        {
            return pathBase;
        }

        var webPathIndex = pathValue.LastIndexOf("/web", StringComparison.OrdinalIgnoreCase);
        if (webPathIndex <= 0)
        {
            return pathBase;
        }

        var requestPrefix = pathValue[..webPathIndex];
        var currentBase = pathBase.Value;
        return string.IsNullOrEmpty(currentBase)
            ? new PathString(requestPrefix)
            : requestPrefix.StartsWith(currentBase, StringComparison.OrdinalIgnoreCase)
                ? pathBase
                : pathBase.Add(new PathString(requestPrefix));
    }
}
