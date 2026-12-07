using System.Net;
using System.Net.Sockets;
using Paperwhite.TestServer.Endpoints;
using Paperwhite.TestServer.Middleware;
using Paperwhite.TestServer.Rendering;

const int port = 8765;

var address = args.Length == 0 ? IPAddress.Loopback.ToString() : args[0];
if (!IPAddress.TryParse(address, out var ipAddress) ||
    ipAddress.AddressFamily != AddressFamily.InterNetwork || ipAddress.ToString() != address)
{
    Console.Error.WriteLine("Specifica un indirizzo IPv4 locale.");
    return 1;
}

var builder = WebApplication.CreateBuilder();
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Listen(ipAddress, port);
});
builder.Services.AddOpenApi();
builder.Services.AddHttpClient("OpenMeteo", client => client.Timeout = TimeSpan.FromSeconds(8));
builder.Services.AddSingleton<Paperwhite.TestServer.Weather.WeatherService>();
builder.Services.AddSingleton<Paperwhite.TestServer.Weather.AirQualityService>();
builder.Services.AddSingleton<DashboardRenderer>();

var app = builder.Build();
app.UseMiddleware<AccessLogMiddleware>();
app.UsePaperwhiteRequestRules();
app.UseExceptionHandler(errorApp => errorApp.Run(context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    return Task.CompletedTask;
}));

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapPaperwhiteEndpoints();

await app.RunAsync();
return 0;


