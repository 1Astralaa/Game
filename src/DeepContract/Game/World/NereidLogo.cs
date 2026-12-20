using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.Rendering;

namespace DeepContract.Game.World
{
    /// <summary>
    /// The Nereid Biogenics mark, built from geometry so it can be stamped on labs, crates
    /// and the boat: a teal ring around a white trident whose shaft is twisted into a
    /// double helix, on a navy disc. The same design is drawn in SVG on the title screen.
    /// Built in its own plane (x right, y up, facing +z), one unit across.
    /// </summary>
    public static class NereidLogo
    {
        /// <param name="place">Where the logo goes: scale, rotation and position (its centre).</param>
        public static void Build(MeshBuilder b, Matrix place, bool glow = false)
        {
            Matrix keep = b.Transform;
            b.Transform = place;
            Color disc = Palette.NereidNavy;
            Color ring = glow ? MeshBuilder.Glowing(Palette.NereidTeal) : Palette.NereidTeal;
            Color mark = glow ? MeshBuilder.Glowing(new Color(230, 240, 240)) : new Color(226, 232, 232);

            // Navy disc.
            const int seg = 28;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * MathF.Tau / seg, a1 = (i + 1) * MathF.Tau / seg;
                b.AddTriangle(Vector3.Zero, P(MathF.Cos(a0) * 0.5f, MathF.Sin(a0) * 0.5f, 0f), P(MathF.Cos(a1) * 0.5f, MathF.Sin(a1) * 0.5f, 0f), disc);
            }
            // Ring.
            const float z = 0.01f;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * MathF.Tau / seg, a1 = (i + 1) * MathF.Tau / seg;
                Vector3 o0 = P(MathF.Cos(a0) * 0.46f, MathF.Sin(a0) * 0.46f, z), o1 = P(MathF.Cos(a1) * 0.46f, MathF.Sin(a1) * 0.46f, z);
                Vector3 i0 = P(MathF.Cos(a0) * 0.39f, MathF.Sin(a0) * 0.39f, z), i1 = P(MathF.Cos(a1) * 0.39f, MathF.Sin(a1) * 0.39f, z);
                b.AddQuad(i0, o0, o1, i1, ring);
            }
            // Trident: three prongs on a crossbar.
            const float z2 = 0.02f;
            Rect(b, -0.03f, -0.05f, 0.03f, 0.27f, z2, mark);          // centre prong
            Tip(b, 0f, 0.27f, 0.07f, z2, mark);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.17f;
                Rect(b, x - 0.028f, 0.02f, x + 0.028f, 0.2f, z2, mark);
                Tip(b, x, 0.2f, 0.06f, z2, mark);
            }
            Rect(b, -0.2f, -0.02f, 0.2f, 0.035f, z2, mark);           // crossbar
            // The shaft: two strands twisting round each other.
            const int steps = 8;
            for (int s = 0; s < 2; s++)
            {
                for (int i = 0; i < steps; i++)
                {
                    float y0 = -0.02f - i * 0.04f, y1 = y0 - 0.04f;
                    float x0 = MathF.Sin(i * 0.9f + s * MathF.PI) * 0.055f, x1 = MathF.Sin((i + 1) * 0.9f + s * MathF.PI) * 0.055f;
                    Color c = s == 0 ? mark : ring;
                    b.AddQuad(P(x0 - 0.018f, y0, z2 + s * 0.004f), P(x1 - 0.018f, y1, z2 + s * 0.004f), P(x1 + 0.018f, y1, z2 + s * 0.004f), P(x0 + 0.018f, y0, z2 + s * 0.004f), c);
                }
            }
            b.Transform = keep;
        }

        private static Vector3 P(float x, float y, float z) => new Vector3(x, y, z);

        private static void Rect(MeshBuilder b, float x0, float y0, float x1, float y1, float z, Color c) =>
            b.AddQuad(P(x0, y0, z), P(x1, y0, z), P(x1, y1, z), P(x0, y1, z), c);

        private static void Tip(MeshBuilder b, float x, float y, float w, float z, Color c) =>
            b.AddTriangle(P(x - w * 0.5f, y, z), P(x + w * 0.5f, y, z), P(x, y + w * 1.1f, z), c);
    }
}
