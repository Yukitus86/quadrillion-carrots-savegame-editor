using QCEditor.Unity;

namespace QCEditor.Core;

/// <summary>
/// Self-generated "hologram" map used when the game installation cannot be found.
/// Land masses are metaballs around the known object positions, fields are soil patches –
/// nothing of the game's own map art is used.
/// </summary>
public static class FallbackMap
{
    private static readonly Dictionary<MapLayer, Rgba> Cache = new();

    public static Rgba Get(MapLayer layer)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(layer, out var img)) return img;
            img = Render(layer);
            Cache[layer] = img;
            return img;
        }
    }

    /// <summary>Renders at half the game's map resolution (the view stretches it to full size).</summary>
    private static Rgba Render(MapLayer layer)
    {
        var full = MapData.ImageSize(layer);
        int w = (int)full.Width / 2, h = (int)full.Height / 2;
        var land = new float[w * h];
        var soil = new float[w * h];
        var objs = MapData.Objects.Where(o => MapData.LayerOf(o.X, o.Y, o.Z) == layer && !(o.X == 0 && o.Z == 0)).ToList();

        void Splat(float[] f, double cx, double cy, double r, double weight)
        {
            int x0 = Math.Max(0, (int)(cx - 2.2 * r)), x1 = Math.Min(w - 1, (int)(cx + 2.2 * r));
            int y0 = Math.Max(0, (int)(cy - 2.2 * r)), y1 = Math.Min(h - 1, (int)(cy + 2.2 * r));
            double inv = 1.0 / (r * r);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double dx = x - cx, dy = y - cy;
                    f[y * w + x] += (float)(weight * Math.Exp(-(dx * dx + dy * dy) * inv));
                }
        }

        double scale = layer == MapLayer.Cave ? 1.6 : 1.0;   // the cave map is zoomed in more
        foreach (var o in objs)
        {
            var p = MapData.ToPixel(layer, o.X, o.Z);
            double cx = p.X / 2, cy = p.Y / 2;
            Splat(land, cx, cy, 30 * scale, 1.0);
            if (o.Kind == MapKind.Field) Splat(soil, cx, cy, 24 * scale, 1.0);
        }

        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                double f = land[i], s = soil[i];
                // background: deep navy with a faint grid
                double r = 6, g = 12, b = 20;
                if (x % 32 == 0 || y % 32 == 0) { r = 12; g = 26; b = 40; }
                if (f > 0.32 && f < 0.5)
                {
                    // outer glow
                    double k = (f - 0.32) / 0.18;
                    r += 63 * k * 0.25; g += 224 * k * 0.25; b += 255 * k * 0.25;
                }
                if (f >= 0.5)
                {
                    // land
                    r = 16; g = 36; b = 52;
                    if (s > 0.45) { double k = Math.Min(1, (s - 0.45) / 0.25); r = Lerp(r, 70, k); g = Lerp(g, 52, k); b = Lerp(b, 34, k); }
                    if (f < 0.62) { double k = 1 - (f - 0.5) / 0.12; r = Lerp(r, 63, k); g = Lerp(g, 224, k); b = Lerp(b, 255, k); } // coast line
                    if ((x + y) % 6 == 0 && s <= 0.45) { r += 6; g += 10; b += 12; } // subtle hatching
                }
                int q = i * 4;
                px[q] = (byte)Math.Clamp(b, 0, 255); px[q + 1] = (byte)Math.Clamp(g, 0, 255); px[q + 2] = (byte)Math.Clamp(r, 0, 255); px[q + 3] = 255;
            }
        return new Rgba(w, h, px);
    }

    private static double Lerp(double a, double b, double k) => a + (b - a) * k;
}
