using SkiaSharp;

namespace Paperwhite.TestServer.Rendering;

// Monochrome glyphs based on paperwhite-weather's icons.py, in a 100 × 100 drawing space.
internal static class WeatherIcon
{
    public static void Draw(SKCanvas canvas, int? code, float x, float y, float size, bool night = false)
    {
        using var state = new SKAutoCanvasRestore(canvas, true);
        canvas.Translate(x, y);
        canvas.Scale(size / 100);
        using var ink = new SKPaint { IsAntialias = true, Color = SKColors.Black, StrokeCap = SKStrokeCap.Round };
        void Line(float x1, float y1, float x2, float y2, float weight = 5)
        {
            ink.StrokeWidth = weight;
            canvas.DrawLine(x1, y1, x2, y2, ink);
        }
        void Cloud(float cx, float cy, float scale)
        {
            using var transform = new SKAutoCanvasRestore(canvas, true);
            canvas.Translate(cx, cy);
            canvas.Scale(scale);
            canvas.DrawRoundRect(-43, -1, 86, 23, 12, 12, ink);
            canvas.DrawCircle(-17, -5, 17, ink);
            canvas.DrawCircle(8, -13, 23, ink);
        }
        void Sky(float cx, float cy, float radius)
        {
            canvas.DrawCircle(cx, cy, radius, ink);
            if (night)
            {
                ink.Color = SKColors.White;
                canvas.DrawCircle(cx + radius * .43f, cy - radius * .30f, radius * .82f, ink);
                ink.Color = SKColors.Black;
                return;
            }
            for (int i = 0; i < 8; i++)
            {
                var angle = i * MathF.PI / 4;
                var dx = MathF.Cos(angle);
                var dy = MathF.Sin(angle);
                Line(cx + dx * (radius + 7), cy + dy * (radius + 7),
                     cx + dx * (radius + 16), cy + dy * (radius + 16));
            }
        }

        switch (code)
        {
            case 0 or 1:
                Sky(50, 50, night ? 32 : 23);
                break;
            case 2:
                Sky(36, 34, 15);
                ink.Color = SKColors.White;
                Cloud(56, 61, .94f);
                ink.Color = SKColors.Black;
                Cloud(56, 61, .80f);
                break;
            case 3:
                Cloud(50, 54, 1);
                break;
            case 45 or 48:
                Cloud(50, 36, .72f);
                Line(15, 61, 85, 61); Line(25, 73, 78, 73); Line(30, 85, 68, 85);
                break;
            case 51 or 53 or 55 or 56 or 57:
                Cloud(50, 42, .84f);
                foreach (var dx in new[] { 30, 50, 70 }) canvas.DrawCircle(dx, 73, 4, ink);
                canvas.DrawCircle(40, 85, 4, ink); canvas.DrawCircle(60, 85, 4, ink);
                break;
            case 61 or 63 or 65 or 66 or 67 or 80 or 81 or 82:
                Cloud(50, 42, .84f);
                for (int dx = 30; dx <= 70; dx += 20) Line(dx + 4, 68, dx - 4, 86);
                break;
            case 71 or 73 or 75 or 77 or 85 or 86:
                Cloud(50, 42, .84f);
                for (int dx = 26; dx <= 74; dx += 24)
                {
                    Line(dx - 8, 77, dx + 8, 77, 3);
                    Line(dx - 4, 70, dx + 4, 84, 3);
                    Line(dx + 4, 70, dx - 4, 84, 3);
                }
                break;
            case 95 or 96 or 99:
                Cloud(50, 39, .84f);
                using (var bolt = new SKPathBuilder())
                {
                    bolt.MoveTo(56, 58); bolt.LineTo(37, 79); bolt.LineTo(49, 79);
                    bolt.LineTo(43, 97); bolt.LineTo(67, 69); bolt.LineTo(55, 69);
                    bolt.Close();
                    using var path = bolt.Detach();
                    canvas.DrawPath(path, ink);
                }
                break;
            default:
                ink.Style = SKPaintStyle.Stroke;
                ink.StrokeWidth = 5;
                canvas.DrawCircle(50, 50, 31, ink);
                Line(37, 50, 63, 50);
                break;
        }
    }
}

