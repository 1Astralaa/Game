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
        /// <summary>The little fishing boat in the kelp (no Hull Crawler, less salvage).</summary>
        public bool IsSmall;
        /// <summary>An abandoned Nereid Biogenics lab module rather than a ship.</summary>
        public bool IsLab;
        /// <summary>A lab's id (stable for the site) and which research log its terminal holds.</summary>
        public int LabId;
        public int LogIndex;
        /// <summary>A lab's data terminal screen, in local space.</summary>
        public Vector3 TerminalLocal;
        /// <summary>Seed for its plates, holes and loot spots.</summary>
        public int BuildSeed;
        public Matrix World;
        public Matrix Inverse;
        public BoundingBox Bounds;
        /// <summary>Resting on the seabed yet (needs the seabed height, so it happens on first use).</summary>
        public bool Settled;
        /// <summary>Spots on the inside floor (local space, y = floor top) where salvage can lie.</summary>
        public readonly List<Vector3> LootSpots = new List<Vector3>();

        public const float FloorTop = 0.3f;

        public Vector3 ToWorld(Vector3 local) => Vector3.Transform(local, World);

        /// <summary>Rough "is this point inside the hull" test (used to keep vents and props out).</summary>
        public bool Contains(Vector3 p, float margin)
        {
            // Cheap reject first: well outside the hull's footprint.
            float reach = Length + Beam + margin + 2f;
            if (MathF.Abs(p.X - Position.X) > reach || MathF.Abs(p.Z - Position.Z) > reach) return false;
            Vector3 l = Vector3.Transform(p, Inverse);
            return l.X > -Length * 0.5f - margin && l.X < Length * 0.5f + Beam * 0.8f + margin
                && MathF.Abs(l.Z) < Beam * 0.5f + margin && l.Y < Height + 4f + margin && l.Y > -2f;
        }
    }

    /// <summary>Places and builds the wrecks of a dive site.</summary>
    public static class Wrecks
    {
        private static readonly string[] Names =
        {
            "RV Nereid Explorer", "MV Thetis Tender", "RV Galatea", "MV Doris Supply", "SS Meridian", "Kymo Runner",
            "MV Amphitrite", "RV Speio", "Sea Harvest II", "MV Glauke Star", "Low Tide", "Northern Promise",
        };

        /// <summary>
        /// Chooses the wreck sites in one region (position, heading, size): ships on the
        /// wreck plain, now and then a fishing boat in the kelp or a lost ship in the abyss.
        /// Needs no seabed heights, so the seabed can use it to flatten a bed for each hull.
        /// Wrecks keep 20 m from the region's edges, so neighbouring regions never collide.
        /// </summary>
        public static List<Wreck> PlanRegion(int seed, int rx, int rz)
        {
            var list = new List<Wreck>(2);
            var rng = SeededRandom.For(seed ^ 0x3A7C, rx, rz, 5);
            float x0 = rx * WorldLayout.RegionSize, z0 = rz * WorldLayout.RegionSize;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float x = x0 + rng.Range(20f, WorldLayout.RegionSize - 20f);
                float z = z0 + rng.Range(20f, WorldLayout.RegionSize - 20f);
                float roll = rng.NextFloat();
                float px = WorldLayout.ProfileX(x, z);
                bool small;
                if (px > WorldLayout.WreckStartX + 8f && px < WorldLayout.CliffStartX - 10f) { small = false; if (roll > 0.55f) continue; }
                else if (px > WorldLayout.KelpStartX + 15f && px < WorldLayout.WreckStartX - 5f) { small = true; if (roll > 0.22f) continue; }
                else if (px > WorldLayout.AbyssStartX + 25f) { small = false; if (roll > 0.12f) continue; }
                else continue;
                if (x * x + z * z < 45f * 45f) continue; // not on top of the boat
                if (!small && WorldLayout.TrenchDistance(x, z, seed) < 24f) continue;
                bool clash = false;
                foreach (var o in list)
                    if (Vector2.Distance(new Vector2(o.Position.X, o.Position.Z), new Vector2(x, z)) < 40f) clash = true;
                if (clash) continue;

                list.Add(new Wreck
                {
                    Name = Names[rng.RangeInt(0, Names.Length)],
                    IsSmall = small,
                    Length = small ? rng.Range(11f, 13f) : rng.Range(20f, 28f),
                    Beam = small ? 4.4f : rng.Range(6.2f, 7.6f),
                    Height = small ? 2.7f : rng.Range(3.6f, 4.4f),
                    Yaw = rng.Angle(),
                    Roll = rng.Range(0.06f, 0.18f) * (rng.Chance(0.5f) ? 1f : -1f),
                    Position = new Vector3(x, 0f, z),
                    BuildSeed = Noise.HashInt(rx, rz, 0x77 + list.Count * 131, seed),
                });
            }

            // Now and then, one of Nereid's abandoned seafloor labs (its own random stream, so
            // the ships above stay where they were).
            var lrng = SeededRandom.For(seed ^ 0x1AB5, rx, rz, 7);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                float x = x0 + lrng.Range(22f, WorldLayout.RegionSize - 22f);
                float z = z0 + lrng.Range(22f, WorldLayout.RegionSize - 22f);
                float roll = lrng.NextFloat();
                Zone zone = WorldLayout.ZoneAt(x, z);
                float chance = zone switch { Zone.Reef => 0.2f, Zone.Kelp => 0.28f, Zone.Wreck => 0.32f, Zone.Cliff => 0.2f, _ => 0.36f };
                if (roll > chance) continue;
                if (x * x + z * z < 55f * 55f) continue;
                if (WorldLayout.TrenchDistance(x, z, seed) < 22f) continue;
                bool clash = false;
                foreach (var o in list)
                    if (Vector2.Distance(new Vector2(o.Position.X, o.Position.Z), new Vector2(x, z)) < 42f) clash = true;
                if (clash) continue;
                int id = Noise.HashInt(rx, rz, 0x1AB, seed) & 0x7fffffff;
                int log = (int)((uint)Noise.HashInt(rx, rz, 0x106, seed) % (uint)Company.LabLore.Count);
                list.Add(new Wreck
                {
                    Name = "Nereid " + Company.LabLore.Get(log).Station,
                    IsLab = true,
                    LabId = id,
                    LogIndex = log,
                    Length = lrng.Range(13f, 17f),
                    Beam = lrng.Range(7f, 8.2f),
                    Height = 3.5f,
                    Yaw = lrng.Angle(),
                    Roll = lrng.Range(-0.03f, 0.03f),
                    Position = new Vector3(x, 0f, z),
                    BuildSeed = Noise.HashInt(rx, rz, 0x1AB7, seed),
                });
                break;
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

        /// <summary>How far from its centre a wreck still changes the seabed.</summary>
        public static float FlattenReach(Wreck w) => w.Length + w.Beam + 14f;

        /// <summary>
        /// Settles a hull onto the (already flattened) seabed, works out its bounds and
        /// where salvage can lie inside. Safe to call more than once.
        /// </summary>
        public static void Settle(Wreck w, Seabed seabed)
        {
            if (w.Settled) return;
            w.Settled = true;
            w.Position.Y = seabed.HeightAt(w.Position.X, w.Position.Z) - 0.45f;
            w.World = Matrix.CreateRotationX(w.Roll) * Matrix.CreateRotationY(w.Yaw) * Matrix.CreateTranslation(w.Position);
            w.Inverse = Matrix.Invert(w.World);
            Vector3 min = new Vector3(-w.Length * 0.5f - 1f, -1f, -w.Beam * 0.5f - 1f);
            Vector3 max = new Vector3(w.Length * 0.5f + w.Beam + 1f, w.Height + 3.5f, w.Beam * 0.5f + 1f);
            w.Bounds = TransformBounds(min, max, w.World);
            // A dry run of the build fills in the loot spots without making any geometry.
            var rng = new SeededRandom(w.BuildSeed);
            Build(null, null, w, ref rng);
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
            if (w.IsLab) { BuildLab(b, colliders, w, ref rng); return; }
            float hl = w.Length * 0.5f, hb = w.Beam * 0.5f, h = w.Height;
            const float t = 0.25f; // plate thickness
            var ctx = new Ctx(b, colliders, w.World);
            bool dry = b == null;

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
            Vector3 m0 = new Vector3(hl * 0.4f, h, 0f);
            Vector3 m1 = m0 + new Vector3(rng.Range(-2f, 2f), rng.Range(2f, 4f), rng.Range(-1f, 1f) * hb);
            if (!dry)
            {
                b.Transform = w.World;
                Shapes.Prism(b, m0, m1, 0.16f, 0.12f, 5, Palette.RustDark, capTop: true);
                b.Transform = Matrix.Identity;
            }

            // Somewhere for salvage to lie (the same spots on every build of this wreck).
            w.LootSpots.Clear();
            for (int i = 0; i < 14; i++)
            {
                float x = rng.Range(-hl + 1.2f, hl - 0.8f);
                if (MathF.Abs(x - bx) < 0.8f) continue;
                if (x > cx0 - 0.5f && x < cx1 + 0.5f && rng.Chance(0.5f)) continue;
                w.LootSpots.Add(new Vector3(x, Wreck.FloorTop, rng.Range(-hb + 0.8f, hb - 0.8f)));
            }
        }

        /// <summary>
        /// An abandoned Nereid Biogenics lab module: a long, low habitat on a concrete pad,
        /// white with a teal band, the company mark by the hatch. Inside: specimen tanks (some
        /// still glowing, some smashed), benches, lockers and the data terminal that holds the
        /// station's research log. One end of the roof has fallen in.
        /// </summary>
        private static void BuildLab(MeshBuilder b, ColliderGrid colliders, Wreck w, ref SeededRandom rng)
        {
            float hl = w.Length * 0.5f, hb = w.Beam * 0.5f, h = w.Height;
            const float t = 0.22f;
            var ctx = new Ctx(b, colliders, w.World);
            Color wall = Palette.NereidWhite, band = Palette.NereidTeal, navy = Palette.NereidNavy;

            // Pad and floor.
            ctx.Box(new Vector3(-hl - 1.2f, -0.6f, -hb - 1.2f), new Vector3(hl + 1.2f, 0f, hb + 1.2f), Palette.Concrete);
            ctx.Box(new Vector3(-hl, 0f, -hb), new Vector3(hl, Wreck.FloorTop, hb), MeshBuilder.Shade(navy, 1.4f));

            // Back wall (+Z): three windows between a low sill and a lintel.
            float sill = 1.1f, lintel = 2.3f;
            ctx.Box(new Vector3(-hl, 0f, hb - t), new Vector3(hl, sill, hb), wall);
            ctx.Box(new Vector3(-hl, lintel, hb - t), new Vector3(hl, h, hb), wall);
            int panes = 3;
            float span = w.Length / panes;
            for (int i = 0; i <= panes; i++)
            {
                float x = -hl + i * span;
                ctx.Box(new Vector3(MathF.Max(-hl, x - 0.4f), sill, hb - t), new Vector3(MathF.Min(hl, x + 0.4f), lintel, hb), wall);
                if (i < panes)
                    ctx.Box(new Vector3(x + 0.4f, sill, hb - t * 0.6f), new Vector3(x + span - 0.4f, lintel, hb - t * 0.4f), Palette.LabGlass);
            }

            // Front wall (-Z): the hatch you swim in through, and one window.
            float doorX = rng.Range(-hl * 0.3f, hl * 0.3f);
            const float doorHalf = 1f, doorTop = 2.4f;
            ctx.Box(new Vector3(-hl, 0f, -hb), new Vector3(doorX - doorHalf, h, -hb + t), wall);
            ctx.Box(new Vector3(doorX + doorHalf, 0f, -hb), new Vector3(hl, h, -hb + t), wall);
            ctx.Box(new Vector3(doorX - doorHalf, doorTop, -hb), new Vector3(doorX + doorHalf, h, -hb + t), wall);
            // A hatch door hanging open off its hinge.
            ctx.Rotated(new Vector3(doorX - doorHalf - 0.55f, 1.2f, -hb - 0.5f), new Vector3(0.06f, 1.15f, 0.55f), 0.35f, MeshBuilder.Shade(wall, 0.85f));

            // End walls.
            ctx.Box(new Vector3(-hl, 0f, -hb), new Vector3(-hl + t, h, hb), wall);
            ctx.Box(new Vector3(hl - t, 0f, -hb), new Vector3(hl, h, hb), wall);

            // Teal band and navy skirting all the way round (trim, on the outside).
            ctx.Trim(new Vector3(-hl - 0.02f, h - 0.7f, -hb - 0.03f), new Vector3(hl + 0.02f, h - 0.35f, -hb + 0.01f), band);
            ctx.Trim(new Vector3(-hl - 0.02f, h - 0.7f, hb - 0.01f), new Vector3(hl + 0.02f, h - 0.35f, hb + 0.03f), band);
            ctx.Trim(new Vector3(-hl - 0.03f, h - 0.7f, -hb), new Vector3(-hl + 0.01f, h - 0.35f, hb), band);
            ctx.Trim(new Vector3(hl - 0.01f, h - 0.7f, -hb), new Vector3(hl + 0.03f, h - 0.35f, hb), band);
            ctx.Trim(new Vector3(-hl - 0.02f, 0f, -hb - 0.03f), new Vector3(hl + 0.02f, 0.35f, -hb + 0.01f), navy);
            ctx.Trim(new Vector3(-hl - 0.02f, 0f, hb - 0.01f), new Vector3(hl + 0.02f, 0.35f, hb + 0.03f), navy);

            // Roof, with one end fallen in.
            bool caveEnd = rng.Chance(0.5f);
            float gapFrom = caveEnd ? hl - rng.Range(2.5f, 4f) : -hl, gapTo = caveEnd ? hl : -hl + rng.Range(2.5f, 4f);
            for (float x = -hl; x < hl - 0.01f; x += 2f)
            {
                float x1 = MathF.Min(x + 2f, hl);
                if (x1 > gapFrom + 0.3f && x < gapTo - 0.3f) continue;
                ctx.Box(new Vector3(x, h - t, -hb - 0.15f), new Vector3(x1, h, hb + 0.15f), MeshBuilder.Shade(wall, rng.Range(0.78f, 0.9f)));
            }
            // The fallen roof panel, propped against the inside.
            float fx = caveEnd ? hl - 2f : -hl + 2f;
            ctx.Rotated(new Vector3(fx, 1.2f, 0f), new Vector3(1.1f, 0.1f, hb * 0.8f), caveEnd ? 0.5f : -0.5f, MeshBuilder.Shade(wall, 0.7f));

            // Inside: the terminal desk at the far corner, facing the room.
            float tx = caveEnd ? -hl + 1.4f : hl - 1.4f;
            ctx.Box(new Vector3(tx - 0.8f, Wreck.FloorTop, hb - 1.3f), new Vector3(tx + 0.8f, 1.0f, hb - t), MeshBuilder.Shade(navy, 1.6f));
            ctx.Trim(new Vector3(tx - 0.5f, 1.0f, hb - 0.62f), new Vector3(tx + 0.5f, 1.65f, hb - 0.52f), MeshBuilder.Shade(navy, 0.8f));
            ctx.Trim(new Vector3(tx - 0.44f, 1.05f, hb - 0.64f), new Vector3(tx + 0.44f, 1.6f, hb - 0.6f), MeshBuilder.Glowing(Palette.ScreenGlow));
            w.TerminalLocal = new Vector3(tx, 1.3f, hb - 0.7f);

            // Specimen tanks along the back wall: some lit and murky, some smashed.
            float tankFrom = caveEnd ? -hl + 3.2f : -hl + 1.2f, tankTo = caveEnd ? hl - 1.2f : hl - 3.2f;
            for (float x = tankFrom; x <= tankTo; x += 2.1f)
            {
                Vector3 baseP = new Vector3(x, Wreck.FloorTop, hb - 1f);
                ctx.Box(baseP + new Vector3(-0.55f, 0f, -0.55f), baseP + new Vector3(0.55f, 0.3f, 0.55f), MeshBuilder.Shade(navy, 1.3f));
                float roll = rng.NextFloat();
                if (roll < 0.55f)
                {
                    ctx.Tank(baseP + new Vector3(0f, 0.3f, 0f), 1.7f, 0.45f, roll < 0.3f ? MeshBuilder.Glowing(Palette.TankGlow) : Palette.TankMurk);
                    ctx.Trim(baseP + new Vector3(-0.5f, 2.0f, -0.5f), baseP + new Vector3(0.5f, 2.15f, 0.5f), MeshBuilder.Shade(navy, 1.3f));
                }
                else
                {
                    // Broken: a ring of jagged glass round the base.
                    if (b != null)
                    {
                        b.Transform = w.World;
                        for (int k = 0; k < 6; k++)
                        {
                            float a = k * MathF.Tau / 6f + rng.Range(-0.2f, 0.2f);
                            Vector3 c = baseP + new Vector3(MathF.Cos(a) * 0.42f, 0.3f, MathF.Sin(a) * 0.42f);
                            float tall = rng.Range(0.15f, 0.7f);
                            Vector3 tang = new Vector3(-MathF.Sin(a), 0f, MathF.Cos(a)) * 0.2f;
                            b.AddDoubleQuad(c - tang, c + tang, c + tang * 0.2f + new Vector3(0f, tall, 0f), c - tang * 0.6f + new Vector3(0f, tall * 0.8f, 0f), new Color(90, 140, 140));
                        }
                        b.Transform = Matrix.Identity;
                    }
                }
            }

            // A bench down the middle, lockers at one end.
            ctx.Box(new Vector3(-hl * 0.45f, Wreck.FloorTop, -0.35f), new Vector3(hl * 0.35f, 0.95f, 0.35f), MeshBuilder.Shade(wall, 0.75f));
            float lx = caveEnd ? hl - 0.6f : -hl + 0.6f;
            if (!caveEnd)
                ctx.Box(new Vector3(lx - 0.35f, Wreck.FloorTop, -hb + 1.6f), new Vector3(lx + 0.35f, 2.1f, -hb + 3.6f), MeshBuilder.Shade(band, 0.7f));

            // Ceiling lamps, most dead, one still burning.
            for (int i = 0; i < 3; i++)
            {
                float x = -hl + (i + 0.5f) * (w.Length / 3f);
                if (x > gapFrom && x < gapTo) continue;
                bool lit = i == 1 || rng.Chance(0.25f);
                ctx.Trim(new Vector3(x - 0.5f, h - t - 0.1f, -0.15f), new Vector3(x + 0.5f, h - t, 0.15f), lit ? MeshBuilder.Glowing(Palette.LampGlow) : new Color(70, 70, 66));
            }

            // Outside: the company mark by the hatch, and on the back wall.
            if (b != null)
            {
                NereidLogo.Build(b, Matrix.CreateScale(1.3f) * Matrix.CreateRotationY(MathF.PI) * Matrix.CreateTranslation(doorX + doorHalf + 1.1f, 1.7f, -hb - 0.03f) * w.World);
                NereidLogo.Build(b, Matrix.CreateScale(2.0f) * Matrix.CreateTranslation(0f, 1.65f, hb + 0.03f) * w.World, glow: false);
                // Gas bottles at one end, a mast with a red beacon on the roof.
                b.Transform = w.World;
                for (int i = 0; i < 3; i++)
                    Shapes.Prism(b, new Vector3(-hl - 0.6f, 0f, -1f + i * 0.7f), new Vector3(-hl - 0.6f, 1.4f, -1f + i * 0.7f), 0.25f, 0.25f, 8, i == 1 ? Palette.Biohazard : MeshBuilder.Shade(band, 0.9f), capTop: true);
                float mx = caveEnd ? -hl + 1.5f : hl - 1.5f;
                Shapes.Prism(b, new Vector3(mx, h, hb - 0.8f), new Vector3(mx, h + 3.2f, hb - 0.8f), 0.07f, 0.05f, 5, new Color(150, 150, 146));
                b.AddBox(new Vector3(mx, h + 3.3f, hb - 0.8f), new Vector3(0.2f, 0.2f, 0.2f), MeshBuilder.Glowing(Palette.BeaconRed));
                // A power cable trailing off over the seabed.
                Shapes.Prism(b, new Vector3(-hl, 0.2f, hb - 0.5f), new Vector3(-hl - 0.95f, -0.1f, hb + 0.9f), 0.08f, 0.08f, 5, new Color(30, 30, 30));
                b.Transform = Matrix.Identity;
            }

            // Somewhere for finds to lie: the floor, the bench top and the desk.
            w.LootSpots.Clear();
            for (int i = 0; i < 10; i++)
            {
                float x = rng.Range(-hl + 1f, hl - 1f);
                float z = rng.Range(-hb + 0.8f, hb - 1.8f);
                if (MathF.Abs(z) < 0.6f && x > -hl * 0.45f - 0.3f && x < hl * 0.35f + 0.3f)
                    w.LootSpots.Add(new Vector3(x, 0.95f, rng.Range(-0.2f, 0.2f)));
                else
                    w.LootSpots.Add(new Vector3(x, Wreck.FloorTop, z));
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
                if (_b == null) return;
                Vector3 c = (min + max) * 0.5f, half = (max - min) * 0.5f;
                _b.Transform = _world;
                _b.AddBox(c, half * 2f, color);
                _b.Transform = Matrix.Identity;
                _colliders.Add(new BoxCollider(Matrix.CreateTranslation(c) * _world, half));
            }

            /// <summary>Decoration with no collider (screens, lamps, stripes, the logo).</summary>
            public void Trim(Vector3 min, Vector3 max, Color color)
            {
                if (_b == null) return;
                _b.Transform = _world;
                _b.AddBox((min + max) * 0.5f, max - min, color);
                _b.Transform = Matrix.Identity;
            }

            /// <summary>An upright cylinder (specimen tank, gas bottle) with a box collider round it.</summary>
            public void Tank(Vector3 baseLocal, float height, float radius, Color color, bool cap = true)
            {
                if (_b == null) return;
                _b.Transform = _world;
                Shapes.Prism(_b, baseLocal, baseLocal + new Vector3(0f, height, 0f), radius, radius, 10, color, capTop: cap);
                _b.Transform = Matrix.Identity;
                Vector3 half = new Vector3(radius, height * 0.5f, radius);
                _colliders.Add(new BoxCollider(Matrix.CreateTranslation(baseLocal + new Vector3(0f, height * 0.5f, 0f)) * _world, half));
            }

            public MeshBuilder Builder => _b;
            public Matrix WorldMatrix => _world;

            /// <summary>Plate turned about the vertical axis (bow plates).</summary>
            public void Rotated(Vector3 centre, Vector3 half, float yaw, Color color)
            {
                if (_b == null) return;
                Matrix local = Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(centre);
                _b.Transform = local * _world;
                _b.AddBox(Vector3.Zero, half * 2f, color);
                _b.Transform = Matrix.Identity;
                _colliders.Add(new BoxCollider(local * _world, half));
            }
        }
    }
}
