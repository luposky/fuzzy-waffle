using System.Globalization;
using Paperwhite.TestServer.Weather;
using SkiaSharp;

namespace Paperwhite.TestServer.Rendering;

internal static class SunArc
{
    public static void Draw(SKCanvas canvas, SKRect box, ForecastDay? day, DateTime now, SKTypeface face)
    {
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        using var font = new SKFont(face, 27);
        if (day?.Sunrise is not DateTime rise || day.Sunset is not DateTime set ||
            set <= rise || rise.Date != now.Date || set.Date != now.Date)
        {
            canvas.DrawText("Orari solari non disponibili", box.MidX, box.MidY,
                SKTextAlign.Center, font, paint);
            return;
        }

        float radiusX = box.Width / 2 - 15;
        float horizon = box.Bottom - 54;
        float radiusY = horizon - box.Top - 12;
        var ellipse = new SKRect(box.MidX - radiusX, horizon - radiusY,
            box.MidX + radiusX, horizon + radiusY);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 4;
        canvas.DrawArc(ellipse, 180, 180, false, paint);
        canvas.DrawLine(ellipse.Left, horizon, ellipse.Right, horizon, paint);

        double progress = Math.Clamp((now - rise) / (set - rise), 0, 1);
        double angle = Math.PI * (1 - progress);
        float x = box.MidX + radiusX * (float)Math.Cos(angle);
        float y = horizon - radiusY * (float)Math.Sin(angle);
        bool daylight = now >= rise && now <= set;
        if (!daylight) y = horizon + 13;
        paint.Style = SKPaintStyle.Fill;
        paint.Color = SKColors.White;
        canvas.DrawCircle(x, y, 13, paint);
        paint.Color = SKColors.Black;
        paint.Style = daylight ? SKPaintStyle.Fill : SKPaintStyle.Stroke;
        canvas.DrawCircle(x, y, 9, paint);
        paint.Style = SKPaintStyle.Fill;
        canvas.DrawText("Alba " + rise.ToString("HH:mm", CultureInfo.InvariantCulture),
            box.Left, box.Bottom, SKTextAlign.Left, font, paint);
        canvas.DrawText("Tramonto " + set.ToString("HH:mm", CultureInfo.InvariantCulture),
            box.Right, box.Bottom, SKTextAlign.Right, font, paint);
    }
}
