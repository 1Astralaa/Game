using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.Rendering;

namespace DeepContract.Game.World
{
    /// <summary>
    /// What Nereid Biogenics left lying on the seafloor when it pulled out: supply crates with
    /// the logo on, chemical drums, sensor tripods with their lights still blinking, mooring
    /// buoys straining on their chains, and the odd dead survey drone. Scattered a few per
    /// chunk, more of it the further you go from the boat.
    /// </summary>
    public static class Equipment
    {
        public static void Place(MeshBuilder b, ColliderGrid colliders, Seabed seabed, ref SeededRandom rng, Vector3 p, float yaw)
        {
            int kind = rng.RangeInt(0, 6);
            switch (kind)
            {
                case 0: case 1: Crate(b, colliders, ref rng, p, yaw); break;
                case 2: Drums(b, colliders, ref rng, p); break;
                case 3: Tripod(b, colliders, ref rng, p, yaw); break;
                case 4: Buoy(b, colliders, ref rng, p); break;
                default: Drone(b, colliders, seabed, ref rng, p, yaw); break;
            }
        }

        private static Color Worn(Color c, ref SeededRandom rng) => MeshBuilder.Shade(c, rng.Range(0.7f, 0.95f));

        /// <summary>A supply crate, half sunk and tilted, with the logo on its side.</summary>
        private static void Crate(MeshBuilder b, ColliderGrid colliders, ref SeededRandom rng, Vector3 p, float yaw)
        {
            float w = rng.Range(1.1f, 1.6f), h = rng.Range(0.8f, 1.1f), d = rng.Range(0.9f, 1.2f);
            float tilt = rng.Range(-0.18f, 0.18f);
            Matrix place = Matrix.CreateRotationZ(tilt) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(p + new Vector3(0f, h * 0.38f, 0f));
            Matrix keep = b.Transform;
            b.Transform = place;
            Color body = Worn(Palette.NereidWhite, ref rng), band = Worn(Palette.NereidTeal, ref rng);
            b.AddBox(Vector3.Zero, new Vector3(w, h, d), body);
            // Teal straps and corner posts.
            b.AddBox(new Vector3(-w * 0.32f, 0f, 0f), new Vector3(0.12f, h + 0.04f, d + 0.04f), band);
            b.AddBox(new Vector3(w * 0.32f, 0f, 0f), new Vector3(0.12f, h + 0.04f, d + 0.04f), band);
            b.AddBox(new Vector3(0f, h * 0.5f, 0f), new Vector3(w * 0.9f, 0.05f, d * 0.9f), MeshBuilder.Shade(body, 0.85f));
            b.Transform = keep;
            NereidLogo.Build(b, Matrix.CreateScale(h * 0.62f) * Matrix.CreateTranslation(0f, 0f, d * 0.5f + 0.012f) * place);
            colliders.Add(new BoxCollider(Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(place.Translation), new Vector3(w, h, d) * 0.5f));
            // A spilled sample jar or two beside it.
            for (int i = rng.RangeInt(0, 3); i > 0; i--)
            {
                Vector3 j = p + new Vector3(rng.Range(-1.4f, 1.4f), 0.1f, rng.Range(-1.4f, 1.4f));
                Shapes.Prism(b, j, j + new Vector3(rng.Range(-0.2f, 0.2f), 0.25f, 0.1f), 0.08f, 0.08f, 6, Palette.LabGlass, capTop: true);
            }
        }

        /// <summary>A few chemical drums with hazard bands, some on their sides.</summary>
        private static void Drums(MeshBuilder b, ColliderGrid colliders, ref SeededRandom rng, Vector3 p)
        {
            int n = rng.RangeInt(2, 5);
            for (int i = 0; i < n; i++)
            {
                Vector3 c = p + new Vector3(rng.Range(-1.3f, 1.3f), 0f, rng.Range(-1.3f, 1.3f));
                Color body = Worn(rng.Chance(0.5f) ? Palette.NereidNavy : Palette.NereidWhite, ref rng);
                Color band = Worn(Palette.Biohazard, ref rng);
                if (rng.Chance(0.45f))
                {
                    // Fallen over.
                    float a = rng.Angle();
                    Vector3 dir = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a)) * 0.45f;
                    Vector3 lo = c + new Vector3(0f, 0.3f, 0f) - dir, hi = c + new Vector3(0f, 0.3f, 0f) + dir;
                    Shapes.Prism(b, lo, hi, 0.3f, 0.3f, 10, body, capTop: true);
                    Shapes.Prism(b, Vector3.Lerp(lo, hi, 0.45f), Vector3.Lerp(lo, hi, 0.58f), 0.31f, 0.31f, 10, band);
                    colliders.Add(new SphereCollider(c + new Vector3(0f, 0.3f, 0f), 0.4f));
                }
                else
                {
                    Shapes.Prism(b, c - new Vector3(0f, 0.1f, 0f), c + new Vector3(0f, 0.85f, 0f), 0.3f, 0.3f, 10, body, capTop: true);
                    Shapes.Prism(b, c + new Vector3(0f, 0.5f, 0f), c + new Vector3(0f, 0.62f, 0f), 0.31f, 0.31f, 10, band);
                    colliders.Add(new SphereCollider(c + new Vector3(0f, 0.4f, 0f), 0.42f));
                }
            }
        }

        /// <summary>A monitoring tripod: three legs, an instrument pod, and a light that still glows.</summary>
        private static void Tripod(MeshBuilder b, ColliderGrid colliders, ref SeededRandom rng, Vector3 p, float yaw)
        {
            float h = rng.Range(1.6f, 2.4f);
            Vector3 top = p + new Vector3(0f, h, 0f);
            Color leg = Worn(Palette.NereidWhite, ref rng);
            for (int i = 0; i < 3; i++)
            {
                float a = yaw + i * MathF.Tau / 3f;
                Vector3 foot = p + new Vector3(MathF.Cos(a), -0.1f, MathF.Sin(a)) * 0.9f;
                foot.Y = p.Y - 0.1f;
                Shapes.Prism(b, foot, top, 0.05f, 0.04f, 5, leg);
            }
            Shapes.Prism(b, top - new Vector3(0f, 0.35f, 0f), top + new Vector3(0f, 0.25f, 0f), 0.26f, 0.22f, 8, Worn(Palette.NereidTeal, ref rng), capTop: true);
            Shapes.Prism(b, top + new Vector3(0f, 0.25f, 0f), top + new Vector3(0f, 0.42f, 0f), 0.08f, 0.06f, 6, MeshBuilder.Glowing(rng.Chance(0.5f) ? Palette.BeaconRed : Palette.ScreenGlow), capTop: true);
            // An antenna whip.
            Shapes.Prism(b, top, top + new Vector3(0.15f, 1.1f, 0.05f), 0.015f, 0.01f, 4, Palette.DarkMetal);
            colliders.Add(new SphereCollider(top, 0.35f));
        }

        /// <summary>A mooring buoy straining upward on its chain from a concrete sinker.</summary>
        private static void Buoy(MeshBuilder b, ColliderGrid colliders, ref SeededRandom rng, Vector3 p)
        {
            b.AddBox(p + new Vector3(0f, 0.2f, 0f), new Vector3(0.9f, 0.5f, 0.9f), Worn(Palette.Concrete, ref rng));
            float len = MathF.Min(rng.Range(3f, 9f), MathF.Max(1.5f, -p.Y - 2f));
            Vector3 drift = new Vector3(rng.Range(-0.6f, 0.6f), 0f, rng.Range(-0.6f, 0.6f));
            Vector3 top = p + new Vector3(0f, 0.45f + len, 0f) + drift;
            Shapes.Prism(b, p + new Vector3(0f, 0.45f, 0f), top, 0.03f, 0.03f, 4, Palette.RustDark, swayTo: 0.5f);
            Color shell = Worn(Palette.NereidTeal, ref rng);
            Shapes.Prism(b, top, top + new Vector3(0f, 0.9f, 0f), 0.45f, 0.45f, 10, shell, swayFrom: 0.5f, swayTo: 0.6f, capTop: true);
            Shapes.Prism(b, top + new Vector3(0f, 0.38f, 0f), top + new Vector3(0f, 0.52f, 0f), 0.46f, 0.46f, 10, Worn(Palette.NereidWhite, ref rng), swayFrom: 0.55f, swayTo: 0.55f);
            colliders.Add(new SphereCollider(p + new Vector3(0f, 0.25f, 0f), 0.6f));
        }

        /// <summary>A dead survey drone (an ROV), nose down in the silt, tether trailing off.</summary>
        private static void Drone(MeshBuilder b, ColliderGrid colliders, Seabed seabed, ref SeededRandom rng, Vector3 p, float yaw)
        {
            Matrix place = Matrix.CreateRotationX(rng.Range(0.1f, 0.35f)) * Matrix.CreateRotationZ(rng.Range(-0.2f, 0.2f))
                         * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(p + new Vector3(0f, 0.4f, 0f));
            Matrix keep = b.Transform;
            b.Transform = place;
            Color frame = Worn(Palette.NereidWhite, ref rng), body = Worn(Palette.NereidTeal, ref rng);
            b.AddBox(new Vector3(0f, 0.15f, 0f), new Vector3(1.2f, 0.45f, 1.7f), body);
            b.AddBox(new Vector3(0f, -0.2f, 0f), new Vector3(1.3f, 0.12f, 1.8f), frame);
            b.AddBox(new Vector3(0f, 0.15f, 0.9f), new Vector3(0.5f, 0.3f, 0.12f), Palette.Glass);
            b.AddBox(new Vector3(0.25f, 0.42f, 0.86f), new Vector3(0.16f, 0.1f, 0.06f), MeshBuilder.Glowing(Palette.LampGlow));
            b.AddBox(new Vector3(-0.25f, 0.42f, 0.86f), new Vector3(0.16f, 0.1f, 0.06f), Palette.DarkMetal);
            for (int s = -1; s <= 1; s += 2)
                b.AddBox(new Vector3(s * 0.72f, 0.1f, -0.5f), new Vector3(0.2f, 0.32f, 0.5f), Palette.DarkMetal);
            b.Transform = keep;
            NereidLogo.Build(b, Matrix.CreateScale(0.34f) * Matrix.CreateRotationY(MathHelper.PiOver2) * Matrix.CreateTranslation(0.61f, 0.15f, 0f) * place);
            colliders.Add(new SphereCollider(place.Translation, 0.9f));
            // Tether snaking away.
            Vector3 prev = Vector3.Transform(new Vector3(0f, 0.3f, -0.9f), place);
            float a = yaw + MathF.PI;
            for (int i = 0; i < 5; i++)
            {
                a += rng.Range(-0.6f, 0.6f);
                Vector3 next = prev + new Vector3(MathF.Sin(a), 0f, MathF.Cos(a)) * 1.2f;
                next.Y = seabed.HeightAt(next.X, next.Z) + 0.06f;
                Shapes.Prism(b, prev, next, 0.04f, 0.04f, 4, Palette.Biohazard);
                prev = next;
            }
        }
    }
}
