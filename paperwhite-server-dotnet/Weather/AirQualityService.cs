using System.Globalization;
using System.Text.Json;

namespace Paperwhite.TestServer.Weather;

internal sealed record AirQualityReading(decimal Value, string Pollutants);

internal sealed class AirQualityService(IHttpClientFactory clients, IConfiguration config, ILogger<AirQualityService> logger)
{
    private readonly double latitude = config.GetValue<double>("Weather:Latitude");
    private readonly double longitude = config.GetValue<double>("Weather:Longitude");
    private readonly SemaphoreSlim gate = new(1);
    private static readonly (string Field, string Label)[] Components =
    [
        ("european_aqi_pm2_5", "PM2.5"), ("european_aqi_pm10", "PM10"),
        ("european_aqi_ozone", "ozono"), ("european_aqi_nitrogen_dioxide", "NO₂"),
        ("european_aqi_sulphur_dioxide", "SO₂")
    ];
    private static readonly string CurrentFields = "european_aqi," + string.Join(",", Components.Select(c => c.Field));
    private AirQualityReading? cached;
    private DateTimeOffset retryAt;

    public async Task<AirQualityReading?> GetAsync(CancellationToken token)
    {
        await gate.WaitAsync(token);
        try
        {
            if (DateTimeOffset.UtcNow < retryAt) return cached;
            var url = FormattableString.Invariant($"https://air-quality-api.open-meteo.com/v1/air-quality?latitude={latitude}&longitude={longitude}&current={CurrentFields}");
            using var client = clients.CreateClient("OpenMeteo");
            using var json = await client.GetFromJsonAsync<JsonDocument>(url, token);
            cached = json is not null && json.RootElement.TryGetProperty("current", out var current)
                && current.ValueKind == JsonValueKind.Object && current.TryGetProperty("european_aqi", out var index)
                && index.ValueKind == JsonValueKind.Number && index.TryGetDecimal(out var value) && value >= 0
                ? new AirQualityReading(value, DominantPollutants(current, value)) : null;
            retryAt = DateTimeOffset.UtcNow.AddMinutes(cached is not null ? 15 : 1);
            return cached;
        }
        catch (Exception ex) when (!token.IsCancellationRequested && ex is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Indice europeo di qualità dell'aria non disponibile");
            cached = null;
            retryAt = DateTimeOffset.UtcNow.AddMinutes(1);
            return null;
        }
        finally { gate.Release(); }
    }

    private static string DominantPollutants(JsonElement current, decimal overall)
    {
        var labels = new List<string>();
        foreach (var (field, label) in Components)
        {
            if (current.TryGetProperty(field, out var item) && item.ValueKind == JsonValueKind.Number &&
                item.TryGetDecimal(out var index) && index == overall)
                labels.Add(label);
        }
        return labels.Count == 0 ? "inquinante n.d." : string.Join(" / ", labels);
    }

    public static string Label(AirQualityReading? reading)
    {
        if (reading is null) return "AQI europeo · non disponibile";
        var quality = reading.Value switch
        {
            <= 20 => "Buona",
            <= 40 => "Discreta",
            <= 60 => "Moderata",
            <= 80 => "Scarsa",
            <= 100 => "Molto scarsa",
            _ => "Estremamente scarsa"
        };
        return $"AQI europeo {reading.Value.ToString("G29", CultureInfo.GetCultureInfo("it-IT"))} · {quality} · {reading.Pollutants}";
    }
}
