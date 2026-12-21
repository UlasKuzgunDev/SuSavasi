using UnityEngine;

namespace WaterWar.Client.LookDev
{
    /// <summary>Generate tileable hand-painted-look textures for the look-dev scene. Output is sRGB display color.</summary>
    public static class StylizedTextureGenerator
    {
        public enum Kind
        {
            Grass,
            Stone,
            Wood,
        }

        public static Color32[] Generate(Kind kind, int size)
        {
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    Color color = kind switch
                    {
                        Kind.Grass => GrassColor(u, v),
                        Kind.Stone => StoneColor(u, v),
                        _ => WoodColor(u, v),
                    };
                    pixels[y * size + x] = color;
                }
            }
            return pixels;
        }

        static Color GrassColor(float u, float v)
        {
            float broad = Fbm(u, v, 2, 2, 11);
            float medium = Fbm(u, v, 4, 2, 23);
            float t = Mathf.Clamp01((broad * 0.8f + medium * 0.2f - 0.25f) / 0.5f);
            // Soft posterize for a painted look.
            t = Mathf.Lerp(t, Mathf.Round(t * 4f) / 4f, 0.3f);

            var dark = new Color(0.14f, 0.38f, 0.15f);
            var mid = new Color(0.29f, 0.58f, 0.21f);
            var light = new Color(0.50f, 0.76f, 0.29f);
            Color color = t < 0.5f ? Color.Lerp(dark, mid, t * 2f) : Color.Lerp(mid, light, (t - 0.5f) * 2f);

            float patch = Smooth(0.54f, 0.60f, Fbm(u, v, 5, 2, 37));
            color = Color.Lerp(color, color * new Color(0.78f, 0.86f, 0.80f), patch);

            // Short brush strokes: mildly stretched noise.
            float stroke = PeriodicNoise(u, v, 12, 6, 41) - 0.5f;
            color += new Color(stroke * 0.025f, stroke * 0.035f, stroke * 0.015f);

            float fleck = Smooth(0.72f, 0.90f, PeriodicNoise(u, v, 16, 16, 53));
            color = Color.Lerp(color, light * 1.05f, fleck * 0.12f);

            color.a = 1f;
            return color;
        }

        static Color StoneColor(float u, float v)
        {
            const int cells = 5;
            Worley(u, v, cells, 71, out float nearest, out float second, out float cellId);
            float edge = second - nearest;

            float tint = (cellId - 0.5f) * 0.14f;
            var stone = new Color(0.62f + tint, 0.63f + tint * 0.8f, 0.68f + tint * 0.6f);
            var mortar = new Color(0.30f, 0.32f, 0.38f);

            float detail = Fbm(u, v, 14, 3, 83) - 0.5f;
            Color color = stone + new Color(detail * 0.16f, detail * 0.16f, detail * 0.17f);

            float bevel = Smooth(0.0f, 0.22f, edge);
            color *= Mathf.Lerp(0.78f, 1.06f, bevel);

            float crack = 1f - Smooth(0.0f, 0.045f, edge);
            color = Color.Lerp(color, mortar, crack);

            color.a = 1f;
            return color;
        }

        static Color WoodColor(float u, float v)
        {
            const int planks = 4;
            float plankPos = u * planks;
            int plankIndex = Mathf.FloorToInt(plankPos);
            float inPlank = plankPos - plankIndex;

            float plankTint = (Hash(plankIndex, 7, 97) - 0.5f) * 0.16f;
            float offsetV = Hash(plankIndex, 3, 99);

            float warp = (PeriodicNoise(u, v, 8, 4, 101) - 0.5f) * 0.05f;
            float grain = PeriodicNoise(u + warp, v, 44, 3, 103);
            float rings = 0.5f + 0.5f * Mathf.Sin((grain * 9f + offsetV * 6f) * Mathf.PI);
            float fine = PeriodicNoise(u, v, 120, 5, 107);

            var light = new Color(0.83f, 0.59f, 0.33f);
            var dark = new Color(0.60f, 0.38f, 0.19f);
            Color color = Color.Lerp(dark, light, rings * 0.6f + fine * 0.4f);
            color += new Color(plankTint, plankTint * 0.8f, plankTint * 0.5f);

            float gap = 1f - Smooth(0.0f, 0.035f, Mathf.Min(inPlank, 1f - inPlank));
            color = Color.Lerp(color, new Color(0.26f, 0.15f, 0.07f), gap);

            color.a = 1f;
            return color;
        }

        // Worley noise on a wrapping grid; outputs nearest and second nearest distance (in cell units) and a cell id in 0..1.
        static void Worley(float u, float v, int cells, int seed, out float nearest, out float second, out float cellId)
        {
            float px = u * cells;
            float py = v * cells;
            int cx = Mathf.FloorToInt(px);
            int cy = Mathf.FloorToInt(py);

            nearest = 10f;
            second = 10f;
            cellId = 0f;
            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    int nx = cx + ox;
                    int ny = cy + oy;
                    int wx = Wrap(nx, cells);
                    int wy = Wrap(ny, cells);
                    float fx = nx + 0.15f + Hash(wx, wy, seed) * 0.7f;
                    float fy = ny + 0.15f + Hash(wx, wy, seed + 1) * 0.7f;
                    float dx = fx - px;
                    float dy = fy - py;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < nearest)
                    {
                        second = nearest;
                        nearest = d;
                        cellId = Hash(wx, wy, seed + 2);
                    }
                    else if (d < second)
                    {
                        second = d;
                    }
                }
            }
        }

        // Fractal noise that tiles at the unit square. basePeriod is the lattice size of the first octave.
        static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            float total = 0f;
            int period = basePeriod;
            for (int i = 0; i < octaves; i++)
            {
                sum += PeriodicNoise(u, v, period, period, seed + i * 13) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
                period *= 2;
            }
            return sum / total;
        }

        // Value noise on a periodic lattice (periodX x periodY cells over the unit square).
        static float PeriodicNoise(float u, float v, int periodX, int periodY, int seed)
        {
            float px = u * periodX;
            float py = v * periodY;
            int x0 = Mathf.FloorToInt(px);
            int y0 = Mathf.FloorToInt(py);
            float fx = Quintic(px - x0);
            float fy = Quintic(py - y0);

            float a = Hash(Wrap(x0, periodX), Wrap(y0, periodY), seed);
            float b = Hash(Wrap(x0 + 1, periodX), Wrap(y0, periodY), seed);
            float c = Hash(Wrap(x0, periodX), Wrap(y0 + 1, periodY), seed);
            float d = Hash(Wrap(x0 + 1, periodX), Wrap(y0 + 1, periodY), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Quintic(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static int Wrap(int value, int period)
        {
            int r = value % period;
            return r < 0 ? r + period : r;
        }

        // Deterministic hash to 0..1.
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
