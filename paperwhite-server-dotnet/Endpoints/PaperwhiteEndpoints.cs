using System.Text.Json;
using Microsoft.AspNetCore.Http.HttpResults;
using Paperwhite.TestServer.Middleware;
using Paperwhite.TestServer.Rendering;

namespace Paperwhite.TestServer.Endpoints;

internal static class PaperwhiteEndpoints
{
    private const string HealthPath = "/health";
    private const string PortraitPath = "/dashboard/portrait.png";
    private const string LandscapePath = "/dashboard/landscape.png";

    public static void UsePaperwhiteRequestRules(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            // Il server Node confronta il percorso originale, inclusi maiuscole e slash finali.
            var path = context.Features.Get<PaperwhiteRequest>()!.Path;
            var isPaperwhiteRoute = path is HealthPath or PortraitPath or LandscapePath;
            if (!isPaperwhiteRoute && !(app.Environment.IsDevelopment() && path == "/openapi/v1.json"))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            var method = context.Request.Method;
            if (isPaperwhiteRoute && (HttpMethods.IsGet(method) || HttpMethods.IsHead(method)))
            {
                context.Response.Headers.CacheControl = "no-store";
            }

            await next(context);
        });
    }

    public static void MapPaperwhiteEndpoints(this WebApplication app)
    {
        var renderer = app.Services.GetRequiredService<DashboardRenderer>();
        var health = JsonSerializer.SerializeToUtf8Bytes(
            new HealthResponse("paperwhite-weather"), JsonSerializerOptions.Web);
        string[] methods = [HttpMethods.Get, HttpMethods.Head];

        app.MapMethods(HealthPath, methods, () => TypedResults.Bytes(health, "application/json; charset=utf-8"))
            .WithSummary("Identità del server Paperwhite")
            .Produces<HealthResponse>();
        app.MapMethods(PortraitPath, methods, (Delegate)((HttpContext context) => Render(context, renderer, landscape: false)))
            .WithSummary("PNG con timestamp per il Kindle in verticale");
        app.MapMethods(LandscapePath, methods, (Delegate)((HttpContext context) => Render(context, renderer, landscape: true)))
            .WithSummary("PNG con timestamp per il Kindle in orizzontale");
    }

    private static async Task<FileContentHttpResult> Render(HttpContext context, DashboardRenderer renderer, bool landscape)
    {
        var timestamp = context.Features.Get<PaperwhiteRequest>()!.Timestamp;
        return TypedResults.Bytes(await renderer.RenderAsync(landscape, timestamp, context.RequestAborted), "image/png");
    }
}

/// <summary>Identità usata dal Kindle per riconoscere il server sulla rete locale.</summary>
internal sealed record HealthResponse(string Service);


