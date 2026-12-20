using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.Rendering;

namespace DeepContract.Game.World
{
    /// <summary>
    /// Procedural seabed decorations. Each method writes into the builder at a world
    /// position and registers colliders for anything solid and large enough to matter.
    /// </summary>
    public static class Props
    {
        public static void Rock(MeshBuilder b, ColliderGrid colliders, ref SeededRandom rng, Vector3 pos, float size, Color color)
        {
            float squash = rng.Range(0.5f, 0.9f);
            b.Transform = Matrix.CreateScale(size * rng.Range(0.8f, 1.2f), size * squash, size)
                        * Matrix.CreateRotationY(rng.Angle())
                        * Matrix.CreateTranslation(pos + new Vector3(0f, size * squash * 0.3f, 0f));
            int first = b.VertexCount;
            Shapes.Blob(b, ref rng, color, 0.28f);
            b.Transform = Matrix.Identity;
            // Weathered stone, not cut gems: bend the facet normals outwards.
            b.RoundNormals(first, pos + new Vector3(0f, size * squash * 0.3f, 0f), 0.7f, squash);
            if (size > 0.5f)
                colliders.Add(new SphereCollider(pos + new Vector3(0f, size * squash * 0.3f, 0f), size * MathF.Max(squash, 0.75f) * 0.85f));
        }

        public static void BrainCoral(MeshBuilder b, ColliderGrid colliders, ref SeededRandom rng, Vector3 pos, float radius)
        {
            Color c = rng.Chance(0.5f) ? new Color(204, 152, 96) : Palette.Coral[rng.RangeInt(0, Palette.Coral.Length)];
            b.Transform = Matrix.CreateScale(radius, radius * 0.62f, radius) * Matrix.CreateRotationY(rng.Angle())
                        * Matrix.CreateTranslation(pos + new Vector3(0f, radius * 0.3f, 0f));
            Shapes.Blob(b, ref rng, c, 0.12f, 0.2f);
            b.Transform = Matrix.Identity;
            if (radius > 0.6f)
                colliders.Add(new SphereCollider(pos + new Vector3(0f, radius * 0.3f, 0f), radius * 0.75f));
        }

        public static void BranchCoral(MeshBuilder b, ref SeededRandom rng, Vector3 pos, float scale)
        {
            Color c = Palette.Coral[rng.RangeInt(0, Palette.Coral.Length)];
            int trunks = rng.RangeInt(1, 4);
            for (int i = 0; i < trunks; i++)
            {
                Vector3 dir = Vector3.Normalize(new Vector3(rng.Range(-0.4f, 0.4f), 1f, rng.Range(-0.4f, 0.4f)));
                Branch(b, ref rng, pos, dir, scale * rng.Range(0.5f, 0.8f), scale * 0.09f, 2, c, 0f);
            }
        }

        private static void Branch(MeshBuilder b, ref SeededRandom rng, Vector3 from, Vector3 dir, float len, float radius, int depth, Color c, float sway)
        {
            Vector3 to = from + dir * len;
            float swayTo = sway + 0.05f;
            Shapes.Prism(b, from, to, radius, radius * 0.7f, 4, c, sway, swayTo, capTop: depth == 0);
            if (depth <= 0) return;
            int kids = rng.RangeInt(2, 4);
            for (int k = 0; k < kids; k++)
            {
                Vector3 nd = Vector3.Normalize(dir + new Vector3(rng.Range(-0.8f, 0.8f), rng.Range(0.1f, 0.5f), rng.Range(-0.8f, 0.8f)));
                Branch(b, ref rng, to, nd, len * rng.Range(0.55f, 0.8f), radius * 0.7f, depth - 1, MeshBuilder.Shade(c, 1.08f), swayTo);
            }
        }

        public static void FanCoral(MeshBuilder b, ref SeededRandom rng, Vector3 pos, float radius)
        {
            Color c = Palette.Coral[rng.RangeInt(0, Palette.Coral.Length)];
            float yaw = rng.Angle();
            Vector3 side = new Vector3(MathF.Cos(yaw), 0f, MathF.Sin(yaw));
            const int segments = 6;
            Vector3 centre = pos + new Vector3(0f, 0.05f, 0f);
            for (int s = 0; s < segments; s++)
            {
                float a0 = MathHelper.ToRadians(15f + 150f * s / segments);
                float a1 = MathHelper.ToRadians(15f + 150f * (s + 1) / segments);
                float r0 = radius * rng.Range(0.8f, 1.05f);
                Vector3 p0 = centre + (side * MathF.Cos(a0) + Vector3.Up * MathF.Sin(a0)) * r0;
                Vector3 p1 = centre + (side * MathF.Cos(a1) + Vector3.Up * MathF.Sin(a1)) * r0;
                Color sc = MeshBuilder.Shade(c, 0.9f + 0.2f * (s & 1));
                b.AddTriangle(centre, p1, p0, sc, 0f, 0.3f, 0.3f);
                b.AddTriangle(centre, p0, p1, sc, 0f, 0.3f, 0.3f);
            }
        }

        public static void Sponges(MeshBuilder b, ref SeededRandom rng, Vector3 pos)
        {
            Color c = Palette.Sponge[rng.RangeInt(0, Palette.Sponge.Length)];
            int n = rng.RangeInt(2, 6);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = pos + new Vector3(rng.Range(-0.35f, 0.35f), 0f, rng.Range(-0.35f, 0.35f));
                float h = rng.Range(0.4f, 1.3f);
                float r = rng.Range(0.12f, 0.22f);
                Vector3 top = p + new Vector3(rng.Range(-0.1f, 0.1f), h, rng.Range(-0.1f, 0.1f));
                Shapes.Prism(b, p - new Vector3(0, 0.1f, 0), top, r * 0.8f, r, 5, MeshBuilder.Shade(c, rng.Range(0.85f, 1.1f)), 0f, 0.05f);
            }
        }

        public static void Seagrass(MeshBuilder b, ref SeededRandom rng, Vector3 pos, Color color)
        {
            int n = rng.RangeInt(4, 8);
            for (int i = 0; i < n; i++)
            {
                float a = rng.Angle();
                Vector3 lean = new Vector3(MathF.Cos(a), 0f, MathF.Sin(a));
                Vector3 dir = Vector3.Normalize(Vector3.Up + lean * rng.Range(0.1f, 0.45f));
                Vector3 side = Vector3.Normalize(Vector3.Cross(dir, lean + new Vector3(0.01f, 0, 0)));
                Vector3 p = pos + lean * rng.Range(0f, 0.25f) - new Vector3(0, 0.05f, 0);
                Shapes.Blade(b, p, dir, side, rng.Range(0.35f, 0.9f), rng.Range(0.06f, 0.1f),
                    MeshBuilder.Shade(color, rng.Range(0.8f, 1.15f)), 0f, 0.45f);
            }
        }

        /// <summary>A kelp strand reaching most of the way to the surface; sways hard at the top.</summary>
        public static void Kelp(MeshBuilder b, ref SeededRandom rng, Vector3 pos, float height, bool dead = false)
        {
            int segs = Math.Max(3, (int)MathF.Ceiling(height / 1.8f));
            float segLen = height / segs;
            float leanA = rng.Angle();
            Vector3 lean = new Vector3(MathF.Cos(leanA), 0f, MathF.Sin(leanA)) * rng.Range(0.02f, 0.08f);
            Color stalk = dead ? Palette.RustDark : Palette.KelpStalk;
            Color leafA = dead ? Palette.Rust : Palette.KelpLeaf;
            Color leafB = dead ? Palette.RustDark : Palette.KelpLeafDark;
            Vector3 prev = pos - new Vector3(0f, 0.2f, 0f);
            float leafAngle = rng.Angle();
            for (int k = 1; k <= segs; k++)
            {
                float t = (float)k / segs;
                Vector3 next = pos + Vector3.Up * (k * segLen) + lean * (k * segLen);
                float s0 = (float)(k - 1) / segs, s1 = t;
                Shapes.Prism(b, prev, next, 0.07f * (1.1f - s0 * 0.5f), 0.07f * (1.1f - s1 * 0.5f), 3, stalk, s0, s1, twist: k * 0.7f);

                // One or two leaves per node, rotating around the stalk.
                int leaves = k == segs ? 3 : rng.RangeInt(1, 3);
                for (int l = 0; l < leaves; l++)
                {
                    leafAngle += 2.4f;
                    Vector3 outDir = new Vector3(MathF.Cos(leafAngle), 0f, MathF.Sin(leafAngle));
                    Vector3 dir = Vector3.Normalize(outDir * 0.55f + Vector3.Up);
                    Vector3 side = Vector3.Normalize(Vector3.Cross(dir, outDir));
                    Shapes.Blade(b, next, dir, side, rng.Range(0.9f, 1.7f), rng.Range(0.25f, 0.42f),
                        (l & 1) == 0 ? leafA : leafB, s1, MathF.Min(1f, s1 + 0.12f));
                }
                prev = next;
            }
        }

        /// <summary>Rock pinnacle (wreck plain and abyss).</summary>
        public static void Spire(MeshBuilder b, ColliderGrid colliders, ref SeededRandom rng, Vector3 pos, float height, Color color)
        {
            float r = height * rng.Range(0.12f, 0.2f);
            int levels = 3;
            Vector3 prev = pos - new Vector3(0f, 0.5f, 0f);
            float prevR = r;
            for (int i = 1; i <= levels; i++)
            {
                Vector3 next = pos + new Vector3(rng.Range(-0.4f, 0.4f) * r, height * i / levels, rng.Range(-0.4f, 0.4f) * r);
                float nr = r * (1f - i / (float)(levels + 0.6f));
                Shapes.Prism(b, prev, next, prevR, nr, 5, MeshBuilder.Shade(color, rng.Range(0.85f, 1.1f)), capTop: i == levels, twist: i * 0.5f);
                colliders.Add(new SphereCollider((prev + next) * 0.5f, (prevR + nr) * 0.55f + 0.3f));
                prev = next;
                prevR = nr;
            }
        }

        public static void TubeWorms(MeshBuilder b, ref SeededRandom rng, Vector3 pos)
        {
            int n = rng.RangeInt(5, 11);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = pos + new Vector3(rng.Range(-0.5f, 0.5f), -0.05f, rng.Range(-0.5f, 0.5f));
                float h = rng.Range(0.5f, 1.6f);
                Vector3 top = p + new Vector3(rng.Range(-0.15f, 0.15f), h, rng.Range(-0.15f, 0.15f));
                Shapes.Prism(b, p, top, 0.05f, 0.04f, 3, Palette.TubeWorm, 0f, 0.12f);
                Shapes.Prism(b, top, top + new Vector3(0, 0.18f, 0), 0.06f, 0.1f, 4, Palette.TubeWormTip, 0.12f, 0.16f, capTop: true);
            }
        }

        /// <summary>Junk on the wreck plain: crates and barrels.</summary>
        public static void Debris(MeshBuilder b, ColliderGrid colliders, ref SeededRandom rng, Vector3 pos)
        {
            if (rng.Chance(0.55f))
            {
                float s = rng.Range(0.6f, 1.3f);
                b.Transform = Matrix.CreateRotationX(rng.Range(-0.3f, 0.3f)) * Matrix.CreateRotationY(rng.Angle())
                            * Matrix.CreateTranslation(pos + new Vector3(0, s * 0.35f, 0));
                b.AddBox(Vector3.Zero, new Vector3(s, s * 0.8f, s), rng.Chance(0.5f) ? Palette.Rust : Palette.OldPaint);
                b.Transform = Matrix.Identity;
                colliders.Add(new SphereCollider(pos + new Vector3(0, s * 0.35f, 0), s * 0.6f));
            }
            else
            {
                float yaw = rng.Angle();
                Vector3 axis = new Vector3(MathF.Cos(yaw), 0f, MathF.Sin(yaw)) * 0.55f;
                Vector3 c = pos + new Vector3(0f, 0.3f, 0f);
                Shapes.Prism(b, c - axis, c + axis, 0.33f, 0.33f, 6, rng.Chance(0.5f) ? Palette.Rust : new Color(52, 84, 130), capTop: true);
                colliders.Add(new SphereCollider(c, 0.5f));
            }
        }
    }
}
