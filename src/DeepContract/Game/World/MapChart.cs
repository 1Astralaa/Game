using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.World
{
    /// <summary>
    /// The Company survey chart behind the map screen: a small depth picture of the seabed
    /// around a point, north (-Z) up, coloured by depth with contour lines. Made as a BMP
    /// in a data URL so the Blazor UI can show it as a plain image.
    /// </summary>
    public static class MapChart
    {
        public const int Size = 96;

        private static readonly (float depth, Color color)[] Ramp =
        {
            (0f, new Color(132, 206, 192)),
            (12f, new Color(70, 160, 172)),
            (35f, new Color(36, 104, 146)),
            (80f, new Color(20, 62, 108)),
            (180f, new Color(10, 28, 58)),
            (400f, new Color(4, 10, 24)),
        };

        private static Color DepthColor(float d)
        {
            if (d <= Ramp[0].depth) return Ramp[0].color;
            for (int i = 0; i < Ramp.Length - 1; i++)
                if (d < Ramp[i + 1].depth)
                    return Color.Lerp(Ramp[i].color, Ramp[i + 1].color, (d - Ramp[i].depth) / (Ramp[i + 1].depth - Ramp[i].depth));
            return Ramp[^1].color;
        }

        /// <summary>Metres between contour lines for a chart this many metres across.</summary>
        public static float ContourStep(float span) => span <= 300f ? 5f : span <= 800f ? 10f : 25f;

        /// <summary>Builds the chart: <paramref name="span"/> metres across, centred on (cx, cz).</summary>
        public static string Build(Seabed seabed, float cx, float cz, float span)
        {
            var depth = new float[Size * Size];
            float cell = span / Size;
            for (int r = 0; r < Size; r++)
                for (int c = 0; c < Size; c++)
                {
                    float x = cx - span * 0.5f + (c + 0.5f) * cell;
                    float z = cz - span * 0.5f + (r + 0.5f) * cell;
                    depth[r * Size + c] = MathF.Max(0f, -seabed.HeightAt(x, z));
                }

            float step = ContourStep(span);
            int rowBytes = Size * 3; // 288: already a multiple of 4
            var bmp = new byte[54 + rowBytes * Size];
            WriteHeader(bmp, rowBytes);
            for (int r = 0; r < Size; r++)
            {
                // BMP rows run bottom-up; chart row 0 is the north edge.
                int o = 54 + (Size - 1 - r) * rowBytes;
                for (int c = 0; c < Size; c++)
                {
                    float d = depth[r * Size + c];
                    Color col = DepthColor(d);
                    int band = (int)(d / step);
                    bool contour = (c + 1 < Size && (int)(depth[r * Size + c + 1] / step) != band)
                                || (r + 1 < Size && (int)(depth[(r + 1) * Size + c] / step) != band);
                    float k = contour ? 0.72f : 1f;
                    bmp[o++] = (byte)(col.B * k);
                    bmp[o++] = (byte)(col.G * k);
                    bmp[o++] = (byte)(col.R * k);
                }
            }
            return "data:image/bmp;base64," + Convert.ToBase64String(bmp);
        }

        private static void WriteHeader(byte[] b, int rowBytes)
        {
            int image = rowBytes * Size, file = 54 + image;
            b[0] = (byte)'B'; b[1] = (byte)'M';
            I32(b, 2, file);
            I32(b, 10, 54);
            I32(b, 14, 40);
            I32(b, 18, Size);
            I32(b, 22, Size);
            b[26] = 1;   // planes
            b[28] = 24;  // bits per pixel
            I32(b, 34, image);
            I32(b, 38, 2835); I32(b, 42, 2835);
        }

        private static void I32(byte[] b, int at, int v)
        {
            b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); b[at + 2] = (byte)(v >> 16); b[at + 3] = (byte)(v >> 24);
        }
    }
}
