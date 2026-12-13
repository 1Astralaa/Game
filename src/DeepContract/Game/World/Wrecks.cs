using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DeepContract.Game.Rendering;

namespace DeepContract.Game.World
{
    /// <summary>
    /// A sunken ship lying on the seabed. Local space: keel at y = 0, bow towards +X,
    /// beam across Z. Hollow, with a hole torn in the port side, gaps in the deck and
    /// a bulkhead doorway, so divers can get inside (and later, so can other things).
    /// </summary>
    public sealed class Wreck
    {
        public string Name;
        public Vector3 Position;
        public float Yaw;
        public float Roll;
        public float Length;
        public float Beam;
        public float Height;
        public Matrix World;
        public BoundingBox Bounds;
        /// <summary>Spots on the inside floor (local space, y = floor top) where salvage can lie.</summary>
        public readonly List<Vector3> LootSpots = new List<Vector3>();

        public const float FloorTop = 0.3f;

        public Vector3 ToWorld(Vector3 local) => Vector3.Transform(local, World);

        /// <summary>Rough "is this point inside the hull" test (used to keep vents and props out).</summary>
        public bool Contains(Vector3 p, float margin)
        {
            Vector3 l = Vector3.Transform(p, Matrix.Invert(World));
            return l.X > -Length * 0.5f - margin && l.X < Length * 0.5f + Beam * 0.8f + margin
                && MathF.Abs(l.Z) < Beam * 0.5f + margin && l.Y < Height + 4f + margin && l.Y > -2f;
        }
    }

    /// <summary>Places and builds the wrecks of a dive site.</summary>
    public static class Wrecks
    {
        private static readonly string[] Names =
        {
            "MV Quarterly Target", "SS Synergy", "Esprit de Corps", "The Stakeholder", "MV Rightsized", "Pivot II",
        };

        /// <summary>
        /// Chooses wreck sites (position on the map, heading, size): a fishing boat in the
        /// kelp and three ships on the wreck plain. Happens before the seabed is generated,
        /// so the seabed can flatten a bed for each hull.
        /// </summary>
        public static List<Wreck> PlanSites(int seed)
        {
            var rng = new SeededRandom(seed ^ 0x3A7C);
            var list = new List<Wreck>();
            float[] xs = { 112f, 172f, 204f, 236f };
            for (int i = 0; i < xs.Length; i++)
            {
                bool small = i == 0;
                var w = new Wreck
                {
                    Name = Names[(i + rng.RangeInt(0, Names.Length)) % Names.Length],
                    Length = small ? rng.Range(11f, 13f) : rng.Range(20f, 28f),
                    Beam = small ? 4.4f : rng.Range(6.2f, 7.6f),
                    Height = small ? 2.7f : rng.Range(3.6f, 4.4f),
                    Yaw = rng.Angle(),
                    Roll = rng.Range(0.06f, 0.18f) * (rng.Chance(0.5f) ? 1f : -1f),
                };

                // Keep clear of the trench and the other wrecks.
                float x = xs[i] + rng.Range(-8f, 8f), z = 0f;
                for (int attempt = 0; attempt < 20; attempt++)
                {
                    z = rng.Range(-62f, 62f);
                    float trench = 28f * MathF.Sin(x * 0.021f + seed * 0.37f) - 10f;
                    if (!small && MathF.Abs(z - trench) < 24f) continue;
                    bool clash = false;
                    foreach (var o in list)
                        if (Vector2.Distance(new Vector2(o.Position.X, o.Position.Z), new Vector2(x, z)) < 34f) clash = true;
                    if (!clash) break;
                }
                w.Position = new Vector3(x, 0f, z);
                list.Add(w);
            }
            return list;
        }

        /// <summary>
        /// How much the seabed at (x, z) is levelled for this wreck (1 under the hull,
        /// fading out around it), so hulls rest in a shallow bed instead of being buried
        /// by a slope.
        /// </summary>
        public static float FlattenWeight(Wreck w, float x, float z)
        {
            float dx = x - w.Position.X, dz = z - w.Position.Z;
            float c = MathF.Cos(w.Yaw), s = MathF.Sin(w.Yaw);
            // Into wreck space (inverse of RotationY(yaw)).
            float lx = dx * c - dz * s;
            float lz = dx * s + dz * c;
            float halfLen = w.Length * 0.5f + w.Beam * 0.4f + 3f;
            float halfBeam = w.Beam * 0.5f + 3f;
            float ox = MathF.Max(0f, MathF.Abs(lx - w.Beam * 0.4f) - halfLen);
            float oz = MathF.Max(0f, MathF.Abs(lz) - halfBeam);
            float outside = MathF.Sqrt(ox * ox + oz * oz);
            return 1f - WorldLayout.SmoothStep(0f, 9f, outside);
        }

        /// <summary>Settles each hull onto the (already flattened) seabed and works out its bounds.</summary>
        public static void Settle(List<Wreck> wrecks, Seabed seabed)
        {
            foreach (var w in wrecks)
            {
                w.Position.Y = seabed.HeightAt(w.Position.X, w.Position.Z) - 0.45f;
                w.World = Matrix.CreateRotationX(w.Roll) * Matrix.CreateRotationY(w.Yaw) * Matrix.CreateTranslation(w.Position);
                Vector3 min = new Vector3(-w.Length * 0.5f - 1f, -1f, -w.Beam * 0.5f - 1f);
                Vector3 max = new Vector3(w.Length * 0.5f + w.Beam + 1f, w.Height + 3.5f, w.Beam * 0.5f + 1f);
                w.Bounds = TransformBounds(min, max, w.World);
            }
        }

        private static BoundingBox TransformBounds(Vector3 min, Vector3 max, Matrix m)
        {
            Vector3 lo = new Vector3(float.MaxValue), hi = new Vector3(float.MinValue);
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = new Vector3((i & 1) == 0 ? min.X : max.X, (i & 2) == 0 ? min.Y : max.Y, (i & 4) == 0 ? min.Z : max.Z);
                Vector3 t = Vector3.Transform(c, m);
                lo = Vector3.Min(lo, t);
                hi = Vector3.Max(hi, t);
            }
            return new BoundingBox(lo, hi);
        }

        /// <summary>Writes the wreck's mesh into the builder and its walls into the collider grid.</summary>
        public static void Build(MeshBuilder b, ColliderGrid colliders, Wreck w, ref SeededRandom rng)
        {
            float hl = w.Length * 0.5f, hb = w.Beam * 0.5f, h = w.Height;
            const float t = 0.25f; // plate thickness
            var ctx = new Ctx(b, colliders, w.World);

            // Floor.
            ctx.Box(new Vector3(-hl, 0f, -hb), new Vector3(hl, Wreck.FloorTop, hb), MeshBuilder.Shade(Palette.RustDark, 0.8f));

            // Starboard wall: whole. Port wall: a hole torn in the middle.
            ctx.Box(new Vector3(-hl, 0f, hb - t), new Vector3(hl, h, hb), HullColor(ref rng));
            float holeX = rng.Range(-hl * 0.4f, hl * 0.2f);
            float holeHalf = MathF.Min(1.6f, hl * 0.25f);
            float holeTop = MathF.Min(2.3f, h - 0.4f);
            ctx.Box(new Vector3(-hl, 0f, -hb), new Vector3(holeX - holeHalf, h, -hb + t), HullColor(ref rng));
            ctx.Box(new Vector3(holeX + holeHalf, 0f, -hb), new Vector3(hl, h, -hb + t), HullColor(ref rng));
            ctx.Box(new Vector3(holeX - holeHalf, holeTop, -hb), new Vector3(holeX + holeHalf, h, -hb + t), HullColor(ref rng));
            ctx.Box(new Vector3(holeX - holeHalf, 0f, -hb), new Vector3(holeX + holeHalf, 0.5f, -hb + t), HullColor(ref rng));

            // Stern.
            ctx.Box(new Vector3(-hl, 0f, -hb), new Vector3(-hl + t, h, hb), HullColor(ref rng));

            // Bow: two plates meeting at the stem.
            Vector3 stem = new Vector3(hl + w.Beam * 0.8f, 0f, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 from = new Vector3(hl, 0f, side * (hb - t * 0.5f));
                Vector3 d = stem - from;
                float len = new Vector2(d.X, d.Z).Length();
                float ang = MathF.Atan2(-d.Z, d.X);
                Vector3 centre = (from + stem) * 0.5f + new Vector3(0f, h * 0.5f + 0.15f, 0f);
                ctx.Rotated(centre, new Vector3(len * 0.5f + 0.1f, h * 0.5f + 0.15f, t * 0.5f), ang, HullColor(ref rng));
            }

            // Bulkhead across the middle with a doorway.
            float bx = rng.Range(hl * 0.1f, hl * 0.35f);
            float door = 0.85f;
            ctx.Box(new Vector3(bx, 0f, -hb), new Vector3(bx + t, h, -door), MeshBuilder.Shade(Palette.OldPaint, 0.8f));
            ctx.Box(new Vector3(bx, 0f, door), new Vector3(bx + t, h, hb), MeshBuilder.Shade(Palette.OldPaint, 0.8f));
            ctx.Box(new Vector3(bx, 2.1f, -door), new Vector3(bx + t, h, door), MeshBuilder.Shade(Palette.OldPaint, 0.8f));

            // Deck plates with gaps where it has rotted through.
            float plate = 3.5f;
            int gaps = 0;
            for (float x = -hl; x < hl - 0.5f; x += plate)
            {
                bool gap = rng.Chance(0.38f) || (gaps == 0 && x > 0f);
                if (gap) { gaps++; continue; }
                ctx.Box(new Vector3(x, h - t, -hb), new Vector3(MathF.Min(x + plate, hl), h, hb), MeshBuilder.Shade(Palette.OldPaint, rng.Range(0.7f, 0.95f)));
            }

            // Wheelhouse near the stern, open-fronted.
            float cx0 = -hl + 1f, cx1 = cx0 + MathF.Max(3f, w.Length * 0.2f);
            float ch = h + MathF.Min(2.6f, h * 0.7f);
            Color cabin = MeshBuilder.Shade(Palette.OldPaint, 0.9f);
            ctx.Box(new Vector3(cx0, h, -hb * 0.6f), new Vector3(cx1, ch, -hb * 0.6f + t), cabin);
            ctx.Box(new Vector3(cx0, h, hb * 0.6f - t), new Vector3(cx1, ch, hb * 0.6f), cabin);
            ctx.Box(new Vector3(cx0, h, -hb * 0.6f), new Vector3(cx0 + t, ch, hb * 0.6f), cabin);
            ctx.Box(new Vector3(cx0 - 0.2f, ch, -hb * 0.6f - 0.2f), new Vector3(cx1 + 0.2f, ch + t, hb * 0.6f + 0.2f), HullColor(ref rng));

            // Broken mast lying across the deck.
            b.Transform = w.World;
            Vector3 m0 = new Vector3(hl * 0.4f, h, 0f);
            Vector3 m1 = m0 + new Vector3(rng.Range(-2f, 2f), rng.Range(2f, 4f), rng.Range(-1f, 1f) * hb);
            Shapes.Prism(b, m0, m1, 0.16f, 0.12f, 5, Palette.RustDark, capTop: true);
            b.Transform = Matrix.Identity;

            // Somewhere for salvage to lie.
            for (int i = 0; i < 14; i++)
            {
                float x = rng.Range(-hl + 1.2f, hl - 0.8f);
                if (MathF.Abs(x - bx) < 0.8f) continue;
                if (x > cx0 - 0.5f && x < cx1 + 0.5f && rng.Chance(0.5f)) continue;
                w.LootSpots.Add(new Vector3(x, Wreck.FloorTop, rng.Range(-hb + 0.8f, hb - 0.8f)));
            }
        }

        private static Color HullColor(ref SeededRandom rng) =>
            MeshBuilder.Shade(rng.Chance(0.6f) ? Palette.Rust : Palette.RustDark, rng.Range(0.85f, 1.1f));

        private readonly struct Ctx
        {
            private readonly MeshBuilder _b;
            private readonly ColliderGrid _colliders;
            private readonly Matrix _world;

            public Ctx(MeshBuilder b, ColliderGrid colliders, Matrix world)
            {
                _b = b;
                _colliders = colliders;
                _world = world;
            }

            /// <summary>Axis-aligned (in wreck space) plate between two corners.</summary>
            public void Box(Vector3 min, Vector3 max, Color color)
            {
                Vector3 c = (min + max) * 0.5f, half = (max - min) * 0.5f;
                _b.Transform = _world;
                _b.AddBox(c, half * 2f, color);
                _b.Transform = Matrix.Identity;
                _colliders.Add(new BoxCollider(Matrix.CreateTranslation(c) * _world, half));
            }

            /// <summary>Plate turned about the vertical axis (bow plates).</summary>
            public void Rotated(Vector3 centre, Vector3 half, float yaw, Color color)
            {
                Matrix local = Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(centre);
                _b.Transform = local * _world;
                _b.AddBox(Vector3.Zero, half * 2f, color);
                _b.Transform = Matrix.Identity;
                _colliders.Add(new BoxCollider(local * _world, half));
            }
        }
    }
}
