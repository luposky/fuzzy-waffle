using System.Globalization;
using System.Text.Json;

namespace Paperwhite.TestServer.Weather;

internal sealed record ForecastDay(DateOnly Date, double? Minimum, double? Maximum, int? Rain, double? MaxWindKmh, int? Code, DateTime? Sunrise, DateTime? Sunset);
internal sealed record Forecast(string Time, double? Temperature, int? Code, bool IsNight, TimeZoneInfo TimeZone, List<ForecastDay> Days);

internal sealed class WeatherService(IHttpClientFactory clients, IConfiguration config, ILogger<WeatherService> logger)
{
    public string City { get; } = config["Weather:City"] ?? "Roma";
    private readonly double latitude = config.GetValue<double>("Weather:Latitude");
    private readonly double longitude = config.GetValue<double>("Weather:Longitude");
    private readonly SemaphoreSlim gate = new(1);
    private Forecast? cached;
    private DateTimeOffset retryAt;
    private bool stale;

    private static DateTime? SolarTime(JsonElement daily, string field, int index)
    {
        if (!daily.TryGetProperty(field, out var times) || times.ValueKind != JsonValueKind.Array ||
            index >= times.GetArrayLength() || times[index].ValueKind != JsonValueKind.String)
            return null;

        return DateTime.TryParseExact(times[index].GetString(), "yyyy-MM-dd'T'HH:mm",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;
    }

    public async Task<(Forecast? Data, bool Stale)> GetAsync(CancellationToken token)
    {
        await gate.WaitAsync(token);
        try
        {
            if (DateTimeOffset.UtcNow < retryAt) return (cached, stale);
            var url = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={latitude}&longitude={longitude}&timezone=auto&wind_speed_unit=kmh&forecast_days=5&current=temperature_2m,weather_code,is_day&daily=sunrise,sunset,weather_code,temperature_2m_min,temperature_2m_max,precipitation_probability_max,wind_speed_10m_max");
            using var client = clients.CreateClient("OpenMeteo");
            using var json = await client.GetFromJsonAsync<JsonDocument>(url, token)
                ?? throw new JsonException("Risposta vuota.");
            var current = json.RootElement.GetProperty("current");
            var daily = json.RootElement.GetProperty("daily");
            var dates = daily.GetProperty("time");
            daily.TryGetProperty("wind_speed_10m_max", out var wind);
            var days = new List<ForecastDay>();
            for (int i = 0; i < dates.GetArrayLength(); i++)
            {
                days.Add(new(DateOnly.ParseExact(dates[i].GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                    daily.GetProperty("temperature_2m_min")[i].Deserialize<double?>(),
                    daily.GetProperty("temperature_2m_max")[i].Deserialize<double?>(),
                    daily.GetProperty("precipitation_probability_max")[i].Deserialize<int?>(),
                    wind.ValueKind == JsonValueKind.Array && i < wind.GetArrayLength() ? wind[i].Deserialize<double?>() : null,
                    daily.GetProperty("weather_code")[i].Deserialize<int?>(), SolarTime(daily, "sunrise", i), SolarTime(daily, "sunset", i)));
            }
            var zoneId = json.RootElement.GetProperty("timezone").GetString();
            if (zoneId is null || !TimeZoneInfo.TryFindSystemTimeZoneById(zoneId, out var zone))
            {
                var offset = TimeSpan.FromSeconds(json.RootElement.GetProperty("utc_offset_seconds").GetInt32());
                zone = TimeZoneInfo.CreateCustomTimeZone("Forecast", offset, "Forecast", "Forecast");
            }
            cached = new(current.GetProperty("time").GetString()!.Replace('T', ' '),
                current.GetProperty("temperature_2m").Deserialize<double?>(),
                current.GetProperty("weather_code").Deserialize<int?>(), current.TryGetProperty("is_day", out var daylight) && daylight.Deserialize<int?>() == 0, zone, days);
            stale = false;
            retryAt = DateTimeOffset.UtcNow.AddMinutes(15);
            return (cached, stale);
        }
        catch (Exception ex) when (!token.IsCancellationRequested && ex is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or FormatException or InvalidOperationException or IndexOutOfRangeException)
        {
            logger.LogWarning(ex, "Previsioni Open-Meteo non disponibili");
            stale = true;
            retryAt = DateTimeOffset.UtcNow.AddMinutes(1);
            return (cached, stale);
        }
        finally { gate.Release(); }
    }
}
