using System.Globalization;
using Paperwhite.TestServer.Weather;
using SkiaSharp;

namespace Paperwhite.TestServer.Rendering;

internal sealed class DashboardRenderer(WeatherService weather, AirQualityService airQuality)
{
    private static readonly CultureInfo Italian = CultureInfo.GetCultureInfo("it-IT");

    public async Task<byte[]> RenderAsync(bool landscape, string timestamp, CancellationToken token)
    {
        var forecastTask = weather.GetAsync(token);
        var airQualityTask = airQuality.GetAsync(token);
        await Task.WhenAll(forecastTask, airQualityTask);
        var (forecast, stale) = await forecastTask;
        using var bitmap = new SKBitmap(1072, 1448, SKColorType.Gray8, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        int width = landscape ? bitmap.Height : bitmap.Width;
        int height = landscape ? bitmap.Width : bitmap.Height;
        if (landscape) { canvas.Translate(0, bitmap.Height); canvas.RotateDegrees(-90); }

        using var face = SKTypeface.FromFamilyName("sans-serif", SKFontStyle.Normal);
        using var bold = SKTypeface.FromFamilyName("sans-serif", SKFontStyle.Bold);
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        void Text(string value, float x, float y, float size, bool strong = false, float maxWidth = float.PositiveInfinity)
        {
            using var font = new SKFont(strong ? bold : face, size);
            var measured = font.MeasureText(value);
            if (measured > maxWidth) font.Size *= maxWidth / measured;
            canvas.DrawText(value, x, y, SKTextAlign.Left, font, paint);
        }
        void Rule(float y) => canvas.DrawLine(42, y, width - 42, y, paint);

        Text(weather.City, 42, 90, 62, true, width * .35f - 64);
        Text(AirQualityService.Label(await airQualityTask), width * .35f, 90, 40, maxWidth: width * .65f - 42);
        Rule(117);
        if (forecast is null)
        {
            Text("Meteo non disponibile", 42, 245, 58, true);
            Text("In attesa dei dati da Open-Meteo", 42, 315, 38);
        }
        else
        {
            var localNow = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, forecast.TimeZone).DateTime;
            var today = forecast.Days.Find(day => day.Date == DateOnly.FromDateTime(localNow));
            SunArc.Draw(canvas, new SKRect(width * .58f, 142, width - 42, 282), today, localNow, face);
            WeatherIcon.Draw(canvas, forecast.Code, 42, 139, 210, forecast.IsNight);
            Text(Temperature(forecast.Temperature), 278, 265, 126, true);
            Text(Condition(forecast.Code), 278, 330, 48);
            Text((stale ? "Ultimi dati disponibili" : "Dati locali") + " · " + forecast.Time, 42, 395, 32);
            float top = landscape ? 480 : 540;
            float conditionX = width * .22f;
            float rangeX = width * .52f;
            float rainX = width * .70f;
            float windX = width * .82f;
            float headingSize = landscape ? 36 : 30;
            Text("Giorno", 42, top, headingSize, true);
            Text("Previsione", conditionX, top, headingSize, true);
            Text("Min / Max °C", rangeX, top, headingSize, true);
            Text("Pioggia", rainX, top, headingSize, true);
            Text("Vento max", windX, top, headingSize, true);
            float row = (height - top - 155) / 5f;
            foreach (var day in forecast.Days)
            {
                Rule(top + 18);
                top += row;
                Text(day.Date.ToString("ddd dd", Italian), 42, top, 36);
                WeatherIcon.Draw(canvas, day.Code, conditionX - 70, top - 48, 62);
                Text(Condition(day.Code), conditionX, top, 36, maxWidth: rangeX - conditionX - 14);
                Text($"{Temperature(day.Minimum)} / {Temperature(day.Maximum)}", rangeX, top, 32);
                Text(day.Rain.HasValue ? $"{day.Rain}%" : "—", rainX, top, 36);
                Text(day.MaxWindKmh is double speed ? $"{speed.ToString("0", Italian)} km/h" : "—", windX, top, 32);
            }
        }
        Rule(height - 100);
        Text("Open-Meteo · CAMS ENSEMBLE", 42, height - 46, 32, maxWidth: width * .42f - 65);
        Text($"Render server · {timestamp}", width * .42f, height - 46, 32);
        // La differenza con il bianco inverte tutti i livelli di grigio.
        canvas.DrawColor(SKColors.White, SKBlendMode.Difference);
        canvas.Flush();
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private static string Temperature(double? value) =>
        value.HasValue ? ((int)Math.Round(value.Value, MidpointRounding.AwayFromZero)).ToString(Italian) + "°" : "—";

    private static string Condition(int? code) => code switch
    {
        0 => "Sereno", 1 => "Quasi sereno", 2 => "Poco nuvoloso", 3 => "Coperto",
        45 or 48 => "Nebbia", 51 or 53 or 55 => "Pioviggine", 56 or 57 => "Pioviggine gelata",
        61 or 63 or 65 => "Pioggia", 66 or 67 => "Pioggia gelata", 71 or 73 or 75 or 77 => "Neve",
        80 or 81 or 82 => "Rovesci", 85 or 86 => "Rovesci di neve", 95 => "Temporale",
        96 or 99 => "Temporale e grandine", _ => "—"
    };
}

