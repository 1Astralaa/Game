using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Rendering;

namespace DeepContract.Game.World
{
    /// <summary>
    /// The Company dive-support vessel <i>Quarterly Outlook</i>: the crew's home between
    /// dives. 28 m long and 8.6 m wide, built from code in its own local space (bow towards
    /// +X, waterline at y = 0), then bobbed on the waves each frame.
    ///
    /// Divers start each shift standing on the long open work deck at the back. Steps lead
    /// down to the dive platform at the stern; walk off its back edge to go diving, and swim
    /// into it from behind to climb back aboard. The salvage hatch is on the platform, the
    /// Company terminal is on the deck against the deckhouse, and the A-frame over the stern
    /// lowers the winch basket.
    /// </summary>
    public sealed class Boat : IDisposable
    {
        // ---------- Key dimensions (boat space, metres) ----------

        /// <summary>The transom: the back of the hull.</summary>
        public const float SternX = -17.0f;
        /// <summary>The back edge of the dive platform.</summary>
        public const float PlatformAftX = -19.0f;
        public const float PlatformHalfWidth = 3.6f;
        public const float PlatformTop = 0.18f;
        /// <summary>Height of the flat work deck.</summary>
        public const float MainDeck = 1.6f;
        /// <summary>The deckhouse block (the bridge sits on top of it).</summary>
        private const float HouseAft = -3.5f, HouseFore = 4.4f, HouseHalf = 3.0f;
        /// <summary>Steps from the platform up to the deck, on the centreline.</summary>
        private const int StepCount = 4;
        private const float StepDepth = 0.3f, StepHalfWidth = 0.85f;
        private static float StepRise => (MainDeck - PlatformTop) / StepCount;

        // ---------- Where things are (boat space) ----------

        /// <summary>The terminal screen: a kiosk on the deck against the deckhouse, port side, facing aft.</summary>
        public static readonly Vector3 TerminalLocal = new Vector3(-4.32f, 2.5f, -1.9f);
        /// <summary>The salvage hatch on the dive platform, starboard of the steps.</summary>
        public static readonly Vector3 HatchLocal = new Vector3(-18.0f, 0.4f, 2.2f);
        /// <summary>Where the winch basket hangs when it's home, and the A-frame sheave above it.</summary>
        public static readonly Vector3 BasketHomeLocal = new Vector3(-20.3f, -1.3f, 1.7f);
        public static readonly Vector3 WinchTipLocal = new Vector3(-20.3f, 6.4f, 1.7f);

        /// <summary>Where each crew slot starts a shift: on the work deck, spread across it.</summary>
        public static Vector3 DeckSpawn(int slot)
        {
            slot = Math.Clamp(slot, 0, 3);
            return new Vector3(-12.2f + (slot % 2) * 1.4f, MainDeck, -2.1f + slot * 1.4f);
        }

        /// <summary>Local-space boxes a swimmer can't pass through (the hull below the deck).</summary>
        public static readonly BoundingBox[] LocalHull =
        {
            new BoundingBox(new Vector3(SternX - 0.05f, -2.8f, -4.35f), new Vector3(6.2f, MainDeck, 4.35f)),
            new BoundingBox(new Vector3(6.2f, -2.6f, -3.1f), new Vector3(9.0f, 2.6f, 3.1f)),
            new BoundingBox(new Vector3(9.0f, -2.0f, -1.3f), new Vector3(11.2f, 3.2f, 1.3f)),
        };

        /// <summary>Things standing on the deck and platform that a walking diver bumps into.</summary>
        public static readonly BoundingBox[] DeckObstacles =
        {
            new BoundingBox(new Vector3(HouseAft, MainDeck, -HouseHalf), new Vector3(HouseFore, 6.5f, HouseHalf)),   // deckhouse
            new BoundingBox(new Vector3(-4.3f, MainDeck, -2.5f), new Vector3(HouseAft, 3.4f, -1.3f)),              // terminal kiosk
            new BoundingBox(new Vector3(-4.3f, MainDeck, 1.4f), new Vector3(HouseAft, 2.9f, 2.4f)),                // crates
            new BoundingBox(new Vector3(-9.6f, MainDeck, 1.0f), new Vector3(-6.0f, 4.0f, 3.4f)),                   // container
            new BoundingBox(new Vector3(-10.6f, MainDeck, -3.95f), new Vector3(-6.0f, 3.0f, -3.2f)),               // tank rack + reel
            new BoundingBox(new Vector3(-16.0f, MainDeck, 0.9f), new Vector3(-14.9f, 2.5f, 2.6f)),                 // winch drum
            new BoundingBox(new Vector3(-16.75f, MainDeck, 3.0f), new Vector3(-15.95f, 2.6f, 4.4f)),               // A-frame feet
            new BoundingBox(new Vector3(-16.75f, MainDeck, -4.4f), new Vector3(-15.95f, 2.6f, -3.0f)),
            new BoundingBox(new Vector3(8.2f, 2.0f, -0.8f), new Vector3(9.0f, 3.6f, 0.8f)),                        // windlass
            new BoundingBox(new Vector3(HatchLocal.X - 0.4f, PlatformTop, HatchLocal.Z - 0.45f),
                            new Vector3(HatchLocal.X + 0.4f, 1.1f, HatchLocal.Z + 0.45f)),                         // hatch chute
            // The hull itself (below the deck), with a gap where the steps come up.
            new BoundingBox(new Vector3(SternX, -3f, -4.5f), new Vector3(11.5f, MainDeck - 0.02f, -StepHalfWidth)),
            new BoundingBox(new Vector3(SternX, -3f, StepHalfWidth), new Vector3(11.5f, MainDeck - 0.02f, 4.5f)),
            new BoundingBox(new Vector3(SternX + 0.4f, -3f, -4.5f), new Vector3(11.5f, MainDeck - 0.4f, 4.5f)),
            new BoundingBox(new Vector3(SternX - 0.05f, MainDeck, 1.0f), new Vector3(SternX + 0.2f, MainDeck + 1.1f, 4.5f)),   // stern rails
            new BoundingBox(new Vector3(SternX - 0.05f, MainDeck, -4.5f), new Vector3(SternX + 0.2f, MainDeck + 1.1f, -1.0f)),
        };

        public Mesh Mesh { get; private set; }
        public Matrix World { get; private set; } = Matrix.Identity;
        public Matrix Inverse => _inverse;
        public Vector3 Position = WorldLayout.BoatPosition;

        private Matrix _inverse = Matrix.Identity;

        public void Build(GraphicsDevice device, MeshBuilder b, Seabed seabed)
        {
            b.Clear();
            BuildHull(b);
            BuildUnderwater(b);
            BuildDeck(b);
            BuildSuperstructure(b);
            BuildAftDeck(b);
            BuildStern(b);
            BuildAnchorLine(b, seabed);
            Mesh = b.Build(device);
            b.Clear();
        }

        /// <summary>Gentle bob and roll on the swell (gentle enough to stand on). With reduced motion it sits still.</summary>
        public void Update(float time, bool still = false)
        {
            if (still)
            {
                World = Matrix.CreateTranslation(Position);
                _inverse = Matrix.Invert(World);
                return;
            }
            float heave = WaterSurface.HeightAt(Position.X, Position.Z, time) * 0.3f;
            World = Matrix.CreateRotationZ(MathF.Sin(time * 0.37f) * 0.008f)
                  * Matrix.CreateRotationX(MathF.Sin(time * 0.53f + 1f) * 0.016f)
                  * Matrix.CreateTranslation(Position + new Vector3(0f, heave, 0f));
            _inverse = Matrix.Invert(World);
        }

        // ---------- Walking on board ----------

        /// <summary>
        /// The surface a walking diver stands on at (x, z) in boat space: the highest deck,
        /// step or platform no more than <paramref name="maxTop"/> high. False when there's
        /// nothing there (over the side, or off the back of the platform).
        /// </summary>
        public static bool FloorAt(float x, float z, float maxTop, out float floor)
        {
            floor = float.MinValue;
            if (x >= SternX && x <= 10.7f && MathF.Abs(z) < HalfWidthAt(x) - 0.1f)
            {
                float deck = SheerAt(x);
                if (deck <= maxTop) floor = deck;
            }
            if (x >= PlatformAftX && x < SternX && MathF.Abs(z) <= PlatformHalfWidth && PlatformTop <= maxTop)
                floor = MathF.Max(floor, PlatformTop);
            if (x < SternX && x >= SternX - StepCount * StepDepth && MathF.Abs(z) < StepHalfWidth)
            {
                int k = Math.Clamp((int)((x - (SternX - StepCount * StepDepth)) / StepDepth), 0, StepCount - 1);
                float top = PlatformTop + (k + 1) * StepRise;
                if (top <= maxTop) floor = MathF.Max(floor, top);
            }
            return floor > float.MinValue;
        }

        /// <summary>How far in from the side a walking diver can go: the rails along the deck edge.</summary>
        public static float DeckHalfWidthAt(float x) => HalfWidthAt(x) - 0.45f;

        /// <summary>Boarding ladders on both sides of the work deck (x in boat space), each with a gate in the rail.</summary>
        public static readonly float[] SideLadderX = { -11.65f, -4.15f };
        private const float GateHalfWidth = 0.5f;

        /// <summary>True if x (boat space) is in one of the rail gates over a side ladder.</summary>
        public static bool AtGate(float x)
        {
            foreach (float lx in SideLadderX) if (MathF.Abs(x - lx) < GateHalfWidth - 0.15f) return true;
            return false;
        }

        /// <summary>
        /// Can a surfaced swimmer here (boat space), pushing in <paramref name="wish"/> (boat space),
        /// climb aboard? At the back of the dive platform, or at one of the side ladders.
        /// Gives where they end up (eye position on deck) and the point their eyes pass over
        /// the edge on the way.
        /// </summary>
        public static bool TryBoard(Vector3 local, Vector3 wish, bool upHeld, float eyeHeight, out Vector3 to, out Vector3 edge)
        {
            if (AtBoardingEdge(local) && (wish.X > 0.25f || upHeld))
            {
                float z = MathHelper.Clamp(local.Z, -PlatformHalfWidth + 0.4f, PlatformHalfWidth - 0.4f);
                to = new Vector3(PlatformAftX + 0.45f, PlatformTop + eyeHeight, z);
                edge = new Vector3(PlatformAftX - 0.05f, to.Y + 0.25f, z);
                return true;
            }
            foreach (float lx in SideLadderX)
            {
                if (MathF.Abs(local.X - lx) > 0.9f) continue;
                float side = local.Z >= 0f ? 1f : -1f, hw = HalfWidthAt(lx);
                if (MathF.Abs(local.Z) > hw + 1.4f) continue;
                if (wish.Z * side > -0.25f && !upHeld) continue;
                to = new Vector3(lx, MainDeck + eyeHeight, side * (DeckHalfWidthAt(lx) - 0.3f));
                edge = new Vector3(lx, to.Y + 0.3f, side * (hw + 0.05f));
                return true;
            }
            to = edge = default;
            return false;
        }

        /// <summary>True if a swimmer here (boat space) is at the back of the dive platform, where you climb out.</summary>
        public static bool AtBoardingEdge(Vector3 local) =>
            local.X > PlatformAftX - 1.4f && local.X < PlatformAftX + 0.3f && MathF.Abs(local.Z) < PlatformHalfWidth - 0.2f;

        // ---------- Collision for swimmers ----------

        /// <summary>Distance across the water from a point to the hull (0 if touching it).</summary>
        public float DistanceTo(Vector3 p)
        {
            Vector3 l = Vector3.Transform(p, _inverse);
            float best = float.MaxValue;
            foreach (var box in LocalHull)
            {
                float dx = MathF.Max(0f, MathF.Max(box.Min.X - l.X, l.X - box.Max.X));
                float dz = MathF.Max(0f, MathF.Max(box.Min.Z - l.Z, l.Z - box.Max.Z));
                best = MathF.Min(best, MathF.Sqrt(dx * dx + dz * dz));
            }
            // The platform counts as the boat too.
            {
                float dx = MathF.Max(0f, MathF.Max(PlatformAftX - l.X, l.X - SternX));
                float dz = MathF.Max(0f, MathF.Abs(l.Z) - PlatformHalfWidth);
                best = MathF.Min(best, MathF.Sqrt(dx * dx + dz * dz));
            }
            return best;
        }

        /// <summary>Pushes a sphere out of the hull (in the boat's frame).</summary>
        public bool Resolve(ref Vector3 position, float radius, ref Vector3 velocity)
        {
            bool hit = false;
            for (int i = 0; i < LocalHull.Length; i++)
                hit |= ResolveBox(LocalHull[i], ref position, radius, ref velocity);
            return hit;
        }

        private bool ResolveBox(BoundingBox box, ref Vector3 position, float radius, ref Vector3 velocity)
        {
            Vector3 local = Vector3.Transform(position, _inverse);
            Vector3 closest = Vector3.Clamp(local, box.Min, box.Max);
            Vector3 d = local - closest;
            float distSq = d.LengthSquared();
            if (distSq > radius * radius) return false;

            Vector3 pushLocal;
            if (distSq > 1e-8f)
            {
                float dist = MathF.Sqrt(distSq);
                pushLocal = d / dist * (radius - dist);
            }
            else
            {
                // Centre is inside the box: leave through the nearest face.
                float px = MathF.Min(local.X - box.Min.X, box.Max.X - local.X);
                float py = MathF.Min(local.Y - box.Min.Y, box.Max.Y - local.Y);
                float pz = MathF.Min(local.Z - box.Min.Z, box.Max.Z - local.Z);
                if (py <= px && py <= pz)
                    pushLocal = new Vector3(0f, local.Y - box.Min.Y < box.Max.Y - local.Y ? -(py + radius) : py + radius, 0f);
                else if (px <= pz)
                    pushLocal = new Vector3(local.X - box.Min.X < box.Max.X - local.X ? -(px + radius) : px + radius, 0f, 0f);
                else
                    pushLocal = new Vector3(0f, 0f, local.Z - box.Min.Z < box.Max.Z - local.Z ? -(pz + radius) : pz + radius);
            }
            Vector3 push = Vector3.TransformNormal(pushLocal, World);
            position += push;
            float len = push.Length();
            if (len > 1e-6f)
            {
                Vector3 n = push / len;
                float into = Vector3.Dot(velocity, n);
                if (into < 0f) velocity -= n * into;
            }
            return true;
        }

        // ---------- Hull ----------

        /// <summary>Hull stations, stern (-X) to bow (+X).</summary>
        private struct Station
        {
            public float X, HalfWidth, Keel, Sheer;
            public Station(float x, float w, float keel, float sheer) { X = x; HalfWidth = w; Keel = keel; Sheer = sheer; }
        }

        private static readonly Station[] Stations =
        {
            new Station(SternX, 3.95f, -1.7f, MainDeck),
            new Station(-13.5f, 4.25f, -2.4f, MainDeck),
            new Station(-2.0f, 4.3f, -2.7f, MainDeck),
            new Station(3.0f, 4.15f, -2.7f, 1.75f),
            new Station(6.0f, 3.45f, -2.5f, 2.1f),
            new Station(8.2f, 2.4f, -2.1f, 2.6f),
            new Station(9.8f, 1.15f, -1.5f, 3.0f),
            new Station(10.9f, 0.0f, -0.4f, 3.2f),
        };

        private const float WaterlineY = 0.0f;

        /// <summary>A point on the hull side for a station. t: 0 keel, 0.35 bilge, 0.55 waterline, 1 sheer.</summary>
        private static Vector3 Side(in Station s, float t, int side)
        {
            float y, w;
            float bilgeY = s.Keel * 0.45f;
            if (t < 0.35f) { float k = t / 0.35f; y = MathHelper.Lerp(s.Keel, bilgeY, k); w = s.HalfWidth * 0.8f * MathF.Sqrt(k); }
            else if (t < 0.55f) { float k = (t - 0.35f) / 0.2f; y = MathHelper.Lerp(bilgeY, WaterlineY, k); w = s.HalfWidth * MathHelper.Lerp(0.8f, 0.94f, k); }
            else { float k = (t - 0.55f) / 0.45f; y = MathHelper.Lerp(WaterlineY, s.Sheer, k); w = s.HalfWidth * MathHelper.Lerp(0.94f, 1f, k); }
            return new Vector3(s.X, y, side * w);
        }

        private static readonly float[] BandT = { 0f, 0.35f, 0.55f, 0.6f, 0.83f, 0.92f, 1f };

        private static Color BandColor(float t) =>
            t < 0.55f ? Palette.HullRed : t < 0.6f ? Palette.BootTop : t < 0.83f ? Palette.HullNavy : t < 0.92f ? Palette.CompanyYellow : Palette.HullWhite;

        private static void BuildHull(MeshBuilder b)
        {
            // Bands of the hull side: antifouling red below the waterline, a black boot
            // stripe, navy topsides, a Company-yellow band and a white sheer stripe.
            for (int i = 0; i < Stations.Length - 1; i++)
            {
                Station a = Stations[i], c = Stations[i + 1];
                for (int side = -1; side <= 1; side += 2)
                    for (int k = 0; k < BandT.Length - 1; k++)
                        Face(b, Side(a, BandT[k], side), Side(c, BandT[k], side), Side(c, BandT[k + 1], side), Side(a, BandT[k + 1], side),
                             new Vector3(0f, 0f, side), BandColor(BandT[k]));
            }

            // Transom: a fan from the centreline, same bands.
            Station st = Stations[0];
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < BandT.Length - 1; i++)
                {
                    Vector3 p0 = Side(st, BandT[i], side), p1 = Side(st, BandT[i + 1], side);
                    Face(b, new Vector3(st.X, p0.Y, 0f), p0, p1, new Vector3(st.X, p1.Y, 0f), -Vector3.UnitX, BandColor(BandT[i]));
                }

            // Bulwarks: solid walls round the foredeck.
            for (int i = 2; i < Stations.Length - 1; i++)
            {
                Station a = Stations[i], c = Stations[i + 1];
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 a0 = new Vector3(a.X, a.Sheer, side * a.HalfWidth), c0 = new Vector3(c.X, c.Sheer, side * c.HalfWidth);
                    Vector3 a1 = a0 + new Vector3(0f, 1.0f, 0f), c1 = c0 + new Vector3(0f, 1.0f, 0f);
                    b.AddDoubleQuad(a0, c0, c1, a1, i < 3 ? Palette.HullWhite : Palette.HullNavy);
                    Shapes.Prism(b, a1, c1, 0.07f, 0.07f, 4, Palette.HullWhite);
                }
            }

            // The stem: a solid bar where the two sides meet, keel to the top of the bulwark.
            {
                Station st2 = Stations[^1];
                Shapes.Prism(b, new Vector3(st2.X, st2.Keel - 0.1f, 0f), new Vector3(st2.X, st2.Sheer + 1.0f, 0f), 0.12f, 0.12f, 4, Palette.HullNavy, capTop: true);
            }

            // Rub rails along the sheer.
            for (int i = 0; i < Stations.Length - 2; i++)
            {
                Station a = Stations[i], c = Stations[i + 1];
                for (int side = -1; side <= 1; side += 2)
                    Shapes.Prism(b, Side(a, 0.9f, side) + new Vector3(0f, 0f, side * 0.06f), Side(c, 0.9f, side) + new Vector3(0f, 0f, side * 0.06f), 0.1f, 0.1f, 4, Palette.DarkMetal);
            }

            // Portholes on the topsides, and the Company diamond on each bow.
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = -15.5f; x <= 4.5f; x += 1.6f)
                {
                    float w = HalfWidthAt(x) * 0.985f + 0.02f;
                    b.AddBoxFromTo(new Vector3(x - 0.2f, 0.95f, side * w - 0.05f), new Vector3(x + 0.2f, 1.25f, side * w + 0.05f), Palette.Glass);
                }
                // A flat diamond lying on the plating, turned to follow the hull as it narrows to the bow.
                const float lx = 6.6f;
                Vector3 logo = new Vector3(lx, 1.45f, side * (HalfWidthAt(lx) * 0.975f + 0.03f));
                float slope = (HalfWidthAt(lx + 0.5f) - HalfWidthAt(lx - 0.5f)) / 1f;
                b.Transform = Matrix.CreateRotationZ(MathHelper.PiOver4) * Matrix.CreateRotationY(-side * MathF.Atan(slope)) * Matrix.CreateTranslation(logo);
                b.AddBox(Vector3.Zero, new Vector3(0.8f, 0.8f, 0.06f), Palette.CompanyYellow);
                b.AddBox(new Vector3(0f, 0f, side * 0.02f), new Vector3(0.42f, 0.42f, 0.06f), Palette.HullNavy);
                b.Transform = Matrix.Identity;
            }
        }

        /// <summary>What divers see from below: keel, propellers, rudders, a bulbous bow.</summary>
        private static void BuildUnderwater(MeshBuilder b)
        {
            b.AddBoxFromTo(new Vector3(-14.5f, -2.95f, -0.15f), new Vector3(5.5f, -2.5f, 0.15f), Palette.HullRed);
            // Twin shafts, propellers and rudders.
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * 1.7f;
                Shapes.Prism(b, new Vector3(-12.5f, -1.8f, z), new Vector3(-15.6f, -1.8f, z), 0.14f, 0.14f, 6, Palette.DarkMetal);
                Shapes.Prism(b, new Vector3(-15.6f, -1.8f, z), new Vector3(-16.0f, -1.8f, z), 0.3f, 0.12f, 6, Palette.Rope, capTop: true);
                for (int i = 0; i < 4; i++)
                {
                    b.Transform = Matrix.CreateRotationY(0.35f * side) * Matrix.CreateTranslation(0f, 0.6f, 0f)
                                * Matrix.CreateRotationX(i * MathHelper.PiOver2 + 0.3f) * Matrix.CreateTranslation(-15.75f, -1.8f, z);
                    b.AddBox(Vector3.Zero, new Vector3(0.06f, 1.0f, 0.55f), Palette.Rope);
                }
                b.Transform = Matrix.Identity;
                b.AddBoxFromTo(new Vector3(-16.95f, -2.5f, z - 0.09f), new Vector3(-16.35f, -0.6f, z + 0.09f), Palette.HullRed);
            }
            // Bulbous bow.
            Shapes.Prism(b, new Vector3(9.3f, -1.4f, 0f), new Vector3(11.4f, -1.25f, 0f), 0.65f, 0.38f, 8, Palette.HullRed, capTop: true);
            // The forefoot: plating that joins the bulb up to the stem, so it isn't hanging loose.
            b.AddBoxFromTo(new Vector3(9.0f, -1.6f, -0.22f), new Vector3(11.0f, -0.35f, 0.22f), Palette.HullRed);
            // Sacrificial anodes: the zinc blocks that dot every working hull.
            // They sit on the hull plating just above the turn of the bilge, half sunk into it.
            for (float x = -12f; x <= 4f; x += 3.2f)
                for (int side = -1; side <= 1; side += 2)
                {
                    const float y = -0.95f;
                    float w = HullHalfWidth(x, y);
                    b.AddBoxFromTo(new Vector3(x - 0.25f, y - 0.1f, side * w - 0.1f), new Vector3(x + 0.25f, y + 0.1f, side * w + 0.1f), Palette.Grating);
                }
        }

        // ---------- Deck and superstructure ----------

        private static float SheerAt(float x) => Interp(x, s => s.Sheer);

        /// <summary>
        /// Half-width of the hull plating at a height below the waterline, matching the flat
        /// faces <see cref="BuildHull"/> draws between the keel, the bilge and the waterline.
        /// </summary>
        private static float HullHalfWidth(float x, float y)
        {
            float w = HalfWidthAt(x), keel = Interp(x, s => s.Keel), bilge = keel * 0.45f;
            if (y <= keel) return 0f;
            if (y < bilge) return w * 0.8f * (y - keel) / (bilge - keel);
            return w * MathHelper.Lerp(0.8f, 0.94f, Math.Clamp((y - bilge) / (WaterlineY - bilge), 0f, 1f));
        }
        private static float HalfWidthAt(float x) => Interp(x, s => s.HalfWidth);

        private static float Interp(float x, Func<Station, float> get)
        {
            for (int i = 0; i < Stations.Length - 1; i++)
            {
                if (x <= Stations[i + 1].X)
                {
                    float t = Math.Clamp((x - Stations[i].X) / (Stations[i + 1].X - Stations[i].X), 0f, 1f);
                    return MathHelper.Lerp(get(Stations[i]), get(Stations[i + 1]), t);
                }
            }
            return get(Stations[^1]);
        }

        private static void BuildDeck(MeshBuilder b)
        {
            // Deck surface following the sheer (it rises to the foredeck).
            for (int i = 0; i < Stations.Length - 1; i++)
            {
                Station a = Stations[i], c = Stations[i + 1];
                Vector3 aL = new Vector3(a.X, a.Sheer, -a.HalfWidth), aR = new Vector3(a.X, a.Sheer, a.HalfWidth);
                Vector3 cL = new Vector3(c.X, c.Sheer, -c.HalfWidth), cR = new Vector3(c.X, c.Sheer, c.HalfWidth);
                Color deck = a.X < HouseAft ? Palette.Grating : Palette.Deck;
                b.AddWorldTriangleUp(aL, cL, cR, deck);
                b.AddWorldTriangleUp(aL, cR, aR, deck);
            }
            // Deck planking lines and yellow walkway markings on the work deck.
            for (float z = -3.2f; z <= 3.21f; z += 0.8f)
                b.AddBoxFromTo(new Vector3(SternX + 0.1f, MainDeck, z - 0.015f), new Vector3(HouseAft - 0.05f, MainDeck + 0.01f, z + 0.015f), MeshBuilder.Shade(Palette.Grating, 0.8f));
            for (int side = -1; side <= 1; side += 2)
                b.AddBoxFromTo(new Vector3(SternX + 0.1f, MainDeck, side * 3.55f - 0.07f), new Vector3(HouseAft, MainDeck + 0.02f, side * 3.55f + 0.07f), Palette.CompanyYellow);
            // Hatched "keep clear" box round the steps down to the platform.
            b.AddBoxFromTo(new Vector3(SternX + 0.05f, MainDeck, -1.1f), new Vector3(SternX + 1.3f, MainDeck + 0.015f, -1.0f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(SternX + 0.05f, MainDeck, 1.0f), new Vector3(SternX + 1.3f, MainDeck + 0.015f, 1.1f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(SternX + 1.2f, MainDeck, -1.1f), new Vector3(SternX + 1.3f, MainDeck + 0.015f, 1.1f), Palette.CompanyYellow);

            // Railings round the work deck and the side decks (two bars on posts).
            for (int side = -1; side <= 1; side += 2)
            {
                float railX0 = SternX + 0.1f, railX1 = -1.9f;
                for (float x = railX0; x <= railX1 + 0.01f; x += 1.5f)
                {
                    float w = HalfWidthAt(x) - 0.1f, y = SheerAt(x);
                    b.AddBoxFromTo(new Vector3(x - 0.05f, y, side * w - 0.05f), new Vector3(x + 0.05f, y + 1.1f, side * w + 0.05f), Palette.HullWhite);
                }
                // The rail bars, broken by a gate over each side ladder.
                var breaks = new System.Collections.Generic.List<(float x, bool gap)> { (railX0, false), (-13.5f, false) };
                foreach (float lx in SideLadderX) { breaks.Add((lx - GateHalfWidth, true)); breaks.Add((lx + GateHalfWidth, false)); }
                breaks.Add((railX1, false));
                for (int k = 0; k < breaks.Count - 1; k++)
                {
                    if (breaks[k].gap) continue;
                    float xa = breaks[k].x, xb = breaks[k + 1].x;
                    Vector3 ra = new Vector3(xa, SheerAt(xa), side * (HalfWidthAt(xa) - 0.1f));
                    Vector3 rb = new Vector3(xb, SheerAt(xb), side * (HalfWidthAt(xb) - 0.1f));
                    foreach (float h in new[] { 1.1f, 0.55f })
                        Shapes.Prism(b, ra + new Vector3(0f, h, 0f), rb + new Vector3(0f, h, 0f), 0.045f, 0.045f, 4, Palette.HullWhite);
                }
                // Gate posts and the side ladders down the hull into the water.
                foreach (float lx in SideLadderX)
                {
                    float hw = HalfWidthAt(lx);
                    foreach (float gx in new[] { lx - GateHalfWidth, lx + GateHalfWidth })
                        b.AddBoxFromTo(new Vector3(gx - 0.05f, MainDeck, side * (hw - 0.1f) - 0.05f), new Vector3(gx + 0.05f, MainDeck + 1.25f, side * (hw - 0.1f) + 0.05f), Palette.CompanyYellow);
                    float zo = side * (hw + 0.12f);
                    for (int r = -1; r <= 1; r += 2)
                    {
                        b.AddBoxFromTo(new Vector3(lx + r * 0.3f - 0.035f, -1.6f, zo - 0.04f), new Vector3(lx + r * 0.3f + 0.035f, MainDeck + 0.9f, zo + 0.04f), Palette.CompanyYellow);
                        // Stand-offs to the hull plating.
                        foreach (float y in new[] { -0.8f, 1.2f })
                            b.AddBoxFromTo(new Vector3(lx + r * 0.3f - 0.03f, y, MathF.Min(zo, side * (hw - 0.1f)) - 0.01f), new Vector3(lx + r * 0.3f + 0.03f, y + 0.06f, MathF.Max(zo, side * (hw - 0.1f)) + 0.01f), Palette.DarkMetal);
                    }
                    for (float y = -1.45f; y < MainDeck; y += 0.4f)
                        b.AddBoxFromTo(new Vector3(lx - 0.3f, y, zo - 0.04f), new Vector3(lx + 0.3f, y + 0.06f, zo + 0.04f), Palette.CompanyYellow);
                }
                // A stern rail either side of the steps.
                float sz = side * (HalfWidthAt(SternX) - 0.1f);
                for (float z = 1.0f; z <= MathF.Abs(sz) + 0.01f; z += 1.45f)
                    b.AddBoxFromTo(new Vector3(SternX + 0.05f, MainDeck, side * z - 0.05f), new Vector3(SternX + 0.15f, MainDeck + 1.1f, side * z + 0.05f), Palette.HullWhite);
                foreach (float h in new[] { 1.1f, 0.55f })
                    Shapes.Prism(b, new Vector3(SternX + 0.1f, MainDeck + h, side * 1.0f), new Vector3(SternX + 0.1f, MainDeck + h, sz), 0.045f, 0.045f, 4, Palette.HullWhite);
            }

            // Bollards and a windlass.
            foreach (float x in new[] { -15.5f, -10.8f, 6.8f })
                for (int side = -1; side <= 1; side += 2)
                {
                    float y = SheerAt(x), z = side * (HalfWidthAt(x) - 0.6f);
                    Shapes.Prism(b, new Vector3(x, y, z), new Vector3(x, y + 0.45f, z), 0.16f, 0.16f, 6, Palette.DarkMetal, capTop: true);
                    Shapes.Prism(b, new Vector3(x + 0.4f, y, z), new Vector3(x + 0.4f, y + 0.45f, z), 0.16f, 0.16f, 6, Palette.DarkMetal, capTop: true);
                }
            float wy = SheerAt(8.6f);
            b.AddBoxFromTo(new Vector3(8.2f, wy, -0.6f), new Vector3(9.0f, wy + 0.5f, 0.6f), Palette.DarkMetal);
            Shapes.Prism(b, new Vector3(8.6f, wy + 0.35f, -0.75f), new Vector3(8.6f, wy + 0.35f, 0.75f), 0.3f, 0.3f, 8, Palette.HullRed, capTop: true);
        }

        private static void BuildSuperstructure(MeshBuilder b)
        {
            float d = MainDeck;
            // Main deckhouse.
            b.AddBoxFromTo(new Vector3(HouseAft, d, -HouseHalf), new Vector3(HouseFore, 4.3f, HouseHalf), Palette.HullWhite);
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = -2.8f; x < 3.8f; x += 1.3f)
                    b.AddBoxFromTo(new Vector3(x, 2.9f, side * HouseHalf - 0.04f), new Vector3(x + 0.8f, 3.6f, side * HouseHalf + 0.04f), Palette.Glass);
                b.AddBoxFromTo(new Vector3(-3.3f, d, side * HouseHalf - 0.05f), new Vector3(-2.6f, 3.6f, side * HouseHalf + 0.05f), Palette.Grating);
                Ring(b, new Vector3(-1.6f, 2.5f, side * (HouseHalf + 0.06f)), 0.38f, Palette.SafetyOrange);
            }
            // Aft wall: a door, a porthole either side, and a Company notice board.
            b.AddBoxFromTo(new Vector3(HouseAft - 0.05f, d, -0.5f), new Vector3(HouseAft + 0.05f, 3.7f, 0.5f), Palette.Grating);
            b.AddBoxFromTo(new Vector3(HouseAft - 0.06f, 3.3f, -0.12f), new Vector3(HouseAft, 3.5f, 0.12f), Palette.Glass);
            b.AddBoxFromTo(new Vector3(HouseAft - 0.05f, 2.4f, 0.8f), new Vector3(HouseAft + 0.02f, 3.4f, 1.3f), Palette.CompanyYellow);

            // Bridge on top: wraparound windows and wings out to the ship's side.
            b.AddBoxFromTo(new Vector3(0.4f, 4.3f, -3.2f), new Vector3(4.6f, 6.5f, 3.2f), Palette.HullWhite);
            b.AddBoxFromTo(new Vector3(4.56f, 5.1f, -2.9f), new Vector3(4.66f, 6.15f, 2.9f), Palette.Glass);
            for (int side = -1; side <= 1; side += 2)
            {
                b.AddBoxFromTo(new Vector3(0.9f, 5.1f, side * 3.2f - 0.05f), new Vector3(4.3f, 6.15f, side * 3.2f + 0.05f), Palette.Glass);
                b.AddBoxFromTo(new Vector3(2.8f, 4.3f, side > 0 ? 3.2f : -4.2f), new Vector3(4.4f, 4.45f, side > 0 ? 4.2f : -3.2f), Palette.HullWhite);
                b.AddBoxFromTo(new Vector3(2.8f, 4.45f, side * 4.15f - 0.04f), new Vector3(4.4f, 5.4f, side * 4.15f + 0.04f), Palette.HullWhite);
            }
            b.AddBoxFromTo(new Vector3(0.2f, 6.5f, -3.4f), new Vector3(4.9f, 6.7f, 3.4f), Palette.DarkMetal);

            // Mast: radar, lights, antennas.
            Shapes.Prism(b, new Vector3(2.0f, 6.7f, 0f), new Vector3(2.0f, 10.8f, 0f), 0.17f, 0.1f, 6, Palette.HullWhite, capTop: true);
            b.AddBoxFromTo(new Vector3(1.9f, 8.5f, -1.2f), new Vector3(2.1f, 8.62f, 1.2f), Palette.HullWhite);
            b.AddBoxFromTo(new Vector3(1.2f, 9.4f, -0.12f), new Vector3(2.8f, 9.55f, 0.12f), Palette.DarkMetal);
            b.AddBoxFromTo(new Vector3(1.85f, 10.75f, -0.1f), new Vector3(2.15f, 11.0f, 0.1f), Palette.Lamp);
            for (int side = -1; side <= 1; side += 2)
            {
                b.AddBoxFromTo(new Vector3(1.9f, 8.62f, side * 1.1f - 0.08f), new Vector3(2.1f, 8.8f, side * 1.1f + 0.08f), side < 0 ? Palette.HullRed : Palette.ScreenGreen);
                Shapes.Prism(b, new Vector3(0.6f, 6.7f, side * 2.7f), new Vector3(0.6f, 9.8f, side * 2.7f), 0.03f, 0.015f, 3, Palette.DarkMetal);
            }
            Shapes.Prism(b, new Vector3(4.2f, 6.9f, 0f), new Vector3(4.6f, 6.9f, 0f), 0.22f, 0.22f, 8, Palette.DarkMetal, capTop: true);
            b.AddBoxFromTo(new Vector3(4.58f, 6.75f, -0.15f), new Vector3(4.64f, 7.05f, 0.15f), Palette.Lamp);

            // Funnel with the Company band.
            b.AddBoxFromTo(new Vector3(-2.8f, 4.3f, -0.9f), new Vector3(-0.8f, 6.9f, 0.9f), Palette.HullNavy);
            b.AddBoxFromTo(new Vector3(-2.85f, 6.1f, -0.95f), new Vector3(-0.75f, 6.5f, 0.95f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(-2.85f, 6.9f, -0.95f), new Vector3(-0.75f, 7.1f, 0.95f), Palette.BootTop);

            // Life raft canisters in cradles on the deckhouse roof.
            for (int side = -1; side <= 1; side += 2)
                for (float x = -3.1f; x < -0.4f; x += 1.3f)
                {
                    float z = side * 2.45f;
                    b.AddBoxFromTo(new Vector3(x + 0.1f, 4.3f, z - 0.35f), new Vector3(x + 0.9f, 4.45f, z + 0.35f), Palette.DarkMetal);
                    Shapes.Prism(b, new Vector3(x, 4.75f, z), new Vector3(x + 1.0f, 4.75f, z), 0.32f, 0.32f, 8, Palette.HullWhite, capTop: true);
                    b.AddBoxFromTo(new Vector3(x + 0.45f, 4.42f, z - 0.34f), new Vector3(x + 0.55f, 5.08f, z + 0.34f), Palette.SafetyOrange);
                }
            // Floodlights on the aft wall, looking over the work deck.
            for (int side = -1; side <= 1; side += 2)
                b.AddBoxFromTo(new Vector3(HouseAft - 0.12f, 4.0f, side * 2.0f - 0.22f), new Vector3(HouseAft, 4.22f, side * 2.0f + 0.22f), Palette.Lamp);
        }

        /// <summary>The work deck: the terminal, a Company container, a rack of tanks, crates, a winch.</summary>
        private static void BuildAftDeck(MeshBuilder b)
        {
            float d = MainDeck;

            // The Company terminal: a yellow kiosk against the deckhouse, its green screen facing aft.
            Vector3 t = TerminalLocal;
            b.AddBoxFromTo(new Vector3(-4.25f, d, -2.45f), new Vector3(HouseAft, d + 1.75f, -1.35f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(t.X, t.Y - 0.32f, t.Z - 0.4f), new Vector3(t.X + 0.08f, t.Y + 0.3f, t.Z + 0.4f), Palette.ScreenGreen);
            b.AddBoxFromTo(new Vector3(-4.45f, d + 0.75f, -2.4f), new Vector3(-4.25f, d + 0.85f, -1.4f), Palette.DarkMetal);   // keyboard shelf
            b.AddBoxFromTo(new Vector3(-4.35f, d + 1.75f, -2.6f), new Vector3(HouseAft, d + 1.85f, -1.2f), Palette.DarkMetal);  // hood
            b.AddBoxFromTo(new Vector3(-4.0f, d + 1.85f, -1.98f), new Vector3(-3.8f, d + 2.1f, -1.82f), Palette.SafetyOrange); // beacon

            // Crates by the deckhouse door.
            b.AddBoxFromTo(new Vector3(-4.3f, d, 1.45f), new Vector3(-3.55f, d + 0.75f, 2.35f), Palette.Deck);
            b.AddBoxFromTo(new Vector3(-4.2f, d + 0.75f, 1.55f), new Vector3(-3.6f, d + 1.25f, 2.2f), MeshBuilder.Shade(Palette.Deck, 0.85f));

            // Container with ribbed sides.
            Color rib = MeshBuilder.Shade(Palette.CompanyYellow, 0.8f);
            b.AddBoxFromTo(new Vector3(-9.6f, d, 1.0f), new Vector3(-6.0f, d + 2.4f, 3.4f), Palette.CompanyYellow);
            for (float x = -9.4f; x < -6.1f; x += 0.45f)
            {
                b.AddBoxFromTo(new Vector3(x, d + 0.1f, 0.97f), new Vector3(x + 0.12f, d + 2.3f, 1.03f), rib);
                b.AddBoxFromTo(new Vector3(x, d + 0.1f, 3.37f), new Vector3(x + 0.12f, d + 2.3f, 3.43f), rib);
            }
            b.AddBoxFromTo(new Vector3(-9.62f, d + 0.2f, 1.2f), new Vector3(-9.58f, d + 2.2f, 3.2f), Palette.Grating);

            // Rack of dive tanks along the port rail, and a hose reel at its end.
            b.AddBoxFromTo(new Vector3(-9.6f, d, -3.9f), new Vector3(-6.0f, d + 0.12f, -3.25f), Palette.DarkMetal);
            b.AddBoxFromTo(new Vector3(-9.6f, d + 1.05f, -3.9f), new Vector3(-6.0f, d + 1.15f, -3.8f), Palette.DarkMetal);
            for (float x = -9.3f; x < -6.1f; x += 0.42f)
            {
                Shapes.Prism(b, new Vector3(x, d + 0.12f, -3.57f), new Vector3(x, d + 1.15f, -3.57f), 0.17f, 0.17f, 6, Palette.CompanyYellow);
                Shapes.Prism(b, new Vector3(x, d + 1.15f, -3.57f), new Vector3(x, d + 1.35f, -3.57f), 0.1f, 0.05f, 5, Palette.DarkMetal, capTop: true);
            }
            Shapes.Prism(b, new Vector3(-10.1f, d + 0.6f, -3.9f), new Vector3(-10.1f, d + 0.6f, -3.2f), 0.5f, 0.5f, 8, Palette.SafetyOrange, capTop: true);

            // Winch drum feeding the A-frame.
            Shapes.Prism(b, new Vector3(-15.45f, d + 0.45f, 0.9f), new Vector3(-15.45f, d + 0.45f, 2.6f), 0.42f, 0.42f, 8, Palette.DarkMetal, capTop: true);
            b.AddBoxFromTo(new Vector3(-15.9f, d, 0.8f), new Vector3(-15.0f, d + 0.3f, 2.7f), Palette.CompanyYellow);
        }

        // ---------- The stern: where divers go in and come out ----------

        private static void BuildStern(MeshBuilder b)
        {
            float hw = PlatformHalfWidth;
            // Dive platform: a grating just above the water across the whole transom.
            b.AddBoxFromTo(new Vector3(PlatformAftX, -0.05f, -hw), new Vector3(SternX, PlatformTop, hw), Palette.Grating);
            b.AddBoxFromTo(new Vector3(PlatformAftX - 0.05f, -0.06f, -hw - 0.05f), new Vector3(PlatformAftX + 0.12f, PlatformTop + 0.04f, hw + 0.05f), Palette.CompanyYellow);
            for (int side = -1; side <= 1; side += 2)
                b.AddBoxFromTo(new Vector3(PlatformAftX + 0.3f, -0.9f, side * 2.4f - 0.1f), new Vector3(SternX, -0.05f, side * 2.4f + 0.1f), Palette.DarkMetal);
            // Two ladders into the water, with grab handles above the platform.
            foreach (float z in new[] { -2.3f, -0.05f })
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    b.AddBoxFromTo(new Vector3(PlatformAftX - 0.06f, -2.4f, z + side * 0.32f - 0.035f), new Vector3(PlatformAftX + 0.04f, PlatformTop, z + side * 0.32f + 0.035f), Palette.CompanyYellow);
                    b.AddBoxFromTo(new Vector3(PlatformAftX + 0.02f, PlatformTop, z + side * 0.32f - 0.035f), new Vector3(PlatformAftX + 0.1f, PlatformTop + 0.95f, z + side * 0.32f + 0.035f), Palette.CompanyYellow);
                }
                for (float y = -2.2f; y < -0.1f; y += 0.42f)
                    b.AddBoxFromTo(new Vector3(PlatformAftX - 0.06f, y, z - 0.32f), new Vector3(PlatformAftX + 0.04f, y + 0.06f, z + 0.32f), Palette.CompanyYellow);
            }
            // Steps up to the deck.
            for (int k = 0; k < StepCount; k++)
            {
                float x0 = SternX - StepCount * StepDepth + k * StepDepth;
                b.AddBoxFromTo(new Vector3(x0, PlatformTop, -StepHalfWidth), new Vector3(SternX, PlatformTop + (k + 1) * StepRise, StepHalfWidth), k % 2 == 0 ? Palette.Grating : MeshBuilder.Shade(Palette.Grating, 0.85f));
                b.AddBoxFromTo(new Vector3(x0 - 0.01f, PlatformTop + (k + 1) * StepRise - 0.04f, -StepHalfWidth), new Vector3(x0 + 0.06f, PlatformTop + (k + 1) * StepRise + 0.005f, StepHalfWidth), Palette.CompanyYellow);
            }
            for (int side = -1; side <= 1; side += 2)
                Shapes.Prism(b, new Vector3(SternX - StepCount * StepDepth, PlatformTop + 0.95f, side * (StepHalfWidth + 0.05f)),
                                new Vector3(SternX, MainDeck + 0.95f, side * (StepHalfWidth + 0.05f)), 0.04f, 0.04f, 4, Palette.HullWhite);

            // The salvage hatch: a yellow-and-black frame with a chute and a big sign.
            Vector3 h = HatchLocal;
            b.AddBoxFromTo(new Vector3(h.X - 0.55f, PlatformTop, h.Z - 0.75f), new Vector3(h.X + 0.55f, PlatformTop + 0.14f, h.Z + 0.75f), Palette.BootTop);
            for (int i = 0; i < 5; i++)
                b.AddBoxFromTo(new Vector3(h.X - 0.55f, PlatformTop + 0.14f, h.Z - 0.75f + i * 0.32f), new Vector3(h.X + 0.55f, PlatformTop + 0.16f, h.Z - 0.6f + i * 0.32f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(h.X - 0.35f, PlatformTop + 0.16f, h.Z - 0.4f), new Vector3(h.X + 0.35f, 1.0f, h.Z + 0.4f), Palette.HullNavy);
            b.AddBoxFromTo(new Vector3(h.X - 0.4f, 1.0f, h.Z - 0.45f), new Vector3(h.X + 0.4f, 1.1f, h.Z + 0.45f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(h.X - 0.42f, 0.5f, h.Z - 0.3f), new Vector3(h.X - 0.36f, 0.85f, h.Z + 0.3f), Palette.CompanyYellow);

            // The A-frame: two legs leaning out over the stern, a crossbeam, the sheave block.
            float topX = WinchTipLocal.X, topY = WinchTipLocal.Y + 0.25f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 foot = new Vector3(-16.35f, MainDeck, side * 3.7f), top = new Vector3(topX, topY, side * 3.7f);
                Shapes.Prism(b, foot, top, 0.22f, 0.17f, 4, Palette.CompanyYellow, capTop: true, twist: MathHelper.PiOver4);
                b.AddBoxFromTo(foot + new Vector3(-0.35f, 0f, -0.35f), foot + new Vector3(0.35f, 0.25f, 0.35f), Palette.DarkMetal);
                Shapes.Prism(b, new Vector3(-14.6f, MainDeck, side * 3.7f), Vector3.Lerp(foot, top, 0.45f), 0.09f, 0.07f, 5, Palette.Grating);
            }
            Shapes.Prism(b, new Vector3(topX, topY, -3.85f), new Vector3(topX, topY, 3.85f), 0.18f, 0.18f, 4, Palette.CompanyYellow, capTop: true, twist: MathHelper.PiOver4);
            b.AddBoxFromTo(new Vector3(topX - 0.18f, WinchTipLocal.Y - 0.1f, WinchTipLocal.Z - 0.12f), new Vector3(topX + 0.18f, topY, WinchTipLocal.Z + 0.12f), Palette.DarkMetal);
            b.AddBoxFromTo(new Vector3(topX - 0.1f, topY + 0.18f, -0.2f), new Vector3(topX + 0.1f, topY + 0.38f, 0.2f), Palette.Lamp);

            // Name board across the transom.
            b.AddBoxFromTo(new Vector3(SternX - 0.04f, 0.6f, -3.2f), new Vector3(SternX, 1.1f, -1.0f), Palette.HullWhite);
            b.AddBoxFromTo(new Vector3(SternX - 0.04f, 0.6f, 1.0f), new Vector3(SternX, 1.1f, 3.2f), Palette.HullWhite);
            for (int i = 0; i < 6; i++)
            {
                b.AddBoxFromTo(new Vector3(SternX - 0.06f, 0.7f, -3.0f + i * 0.33f), new Vector3(SternX - 0.03f, 1.0f, -2.8f + i * 0.33f), Palette.HullNavy);
                b.AddBoxFromTo(new Vector3(SternX - 0.06f, 0.7f, 1.2f + i * 0.33f), new Vector3(SternX - 0.03f, 1.0f, 1.4f + i * 0.33f), Palette.HullNavy);
            }
        }

        /// <summary>A life ring: eight short segments round a circle on a wall facing ±Z.</summary>
        private static void Ring(MeshBuilder b, Vector3 centre, float radius, Color color)
        {
            for (int i = 0; i < 8; i++)
            {
                float a0 = i * MathHelper.TwoPi / 8f, a1 = (i + 1) * MathHelper.TwoPi / 8f;
                Vector3 p0 = centre + new Vector3(MathF.Cos(a0) * radius, MathF.Sin(a0) * radius, 0f);
                Vector3 p1 = centre + new Vector3(MathF.Cos(a1) * radius, MathF.Sin(a1) * radius, 0f);
                Shapes.Prism(b, p0, p1, 0.09f, 0.09f, 4, i % 2 == 0 ? color : Palette.HullWhite);
            }
        }

        /// <summary>A quad turned to face the given outward direction.</summary>
        private static void Face(MeshBuilder b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 outward, Color c)
        {
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (n.LengthSquared() < 1e-10f) n = Vector3.Cross(p2 - p0, p3 - p0);
            if (Vector3.Dot(n, outward) < 0f) b.AddQuad(p0, p3, p2, p1, c);
            else b.AddQuad(p0, p1, p2, p3, c);
        }

        /// <summary>Yellow anchor line from the bow down to the seabed: a handy "way home" marker.</summary>
        private void BuildAnchorLine(MeshBuilder b, Seabed seabed)
        {
            // Out over the stem head, where the windlass leads it.
            Vector3 bow = new Vector3(10.95f, 3.3f, 0f);
            Vector3 anchorWorld = Position + new Vector3(34f, 0f, 4f);
            anchorWorld.Y = seabed.HeightAt(anchorWorld.X, anchorWorld.Z);
            Vector3 anchor = anchorWorld - Position;
            Vector3 prev = bow;
            const int segments = 12;
            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 p = Vector3.Lerp(bow, anchor, t);
                p.Y -= MathF.Sin(t * MathF.PI) * 3f;
                Shapes.Prism(b, prev, p, 0.07f, 0.07f, 3, Palette.Rope);
                prev = p;
            }
            b.AddBoxFromTo(anchor + new Vector3(-0.2f, 0f, -0.2f), anchor + new Vector3(0.2f, 1.6f, 0.2f), Palette.Rust);
            b.AddBoxFromTo(anchor + new Vector3(-0.2f, 0f, -1.0f), anchor + new Vector3(0.2f, 0.35f, 1.0f), Palette.Rust);
            b.AddBoxFromTo(anchor + new Vector3(-0.15f, 1.45f, -0.5f), anchor + new Vector3(0.15f, 1.6f, 0.5f), Palette.Rust);
        }

        public void Dispose() => Mesh?.Dispose();
    }
}
