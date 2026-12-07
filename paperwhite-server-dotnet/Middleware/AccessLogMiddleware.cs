using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;

namespace Paperwhite.TestServer.Middleware;

internal sealed class AccessLogMiddleware(RequestDelegate next, IWebHostEnvironment environment)
{
    private readonly TimeZoneInfo rome = TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");
    private readonly string logPath = Path.Combine(environment.ContentRootPath, "access.log");
    private readonly object logLock = new();

    public Task InvokeAsync(HttpContext context)
    {
        var timestamp = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, rome)
            .ToString("dd/MM/yy, HH:mm:ss", CultureInfo.InvariantCulture);
        var rawTarget = context.Features.Get<IHttpRequestFeature>()?.RawTarget ?? context.Request.Path.Value ?? "";
        var path = rawTarget.Split('?', 2)[0];
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "-";
        var method = context.Request.Method;

        context.Features.Set(new PaperwhiteRequest(path, timestamp));
        context.Response.OnCompleted(() =>
        {
            var outcome = context.RequestAborted.IsCancellationRequested
                ? "interrotta"
                : context.Response.StatusCode.ToString(CultureInfo.InvariantCulture);
            WriteLine($"[{timestamp}] {ip} {method} {JsonSerializer.Serialize(path)} {outcome}");
            return Task.CompletedTask;
        });

        return next(context);
    }

    private void WriteLine(string line)
    {
        lock (logLock)
        {
            Console.WriteLine(line);
            try
            {
                File.AppendAllText(logPath, line + Environment.NewLine);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Errore di scrittura di access.log: {error.Message}");
            }
        }
    }
}

internal sealed record PaperwhiteRequest(string Path, string Timestamp);
