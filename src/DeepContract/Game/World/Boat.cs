using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Rendering;

namespace DeepContract.Game.World
{
    /// <summary>
    /// The Nereid dive-support vessel <i>Quarterly Outlook</i>: the crew's hub between
    /// dives (see <see cref="HubStations"/> for the things aboard you can use). 28 m long and 8.6 m wide, built from code in its own local space (bow towards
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
        /// <summary>The ship's wheel at the front of the cabin, where the course is set (its hub).</summary>
        public static Vector3 HelmLocal => new Vector3(3.5f, SheerAt(3.6f) + 1.3f, 0.08f);
        /// <summary>The salvage hatch on the dive platform, starboard of the steps.</summary>
        public static readonly Vector3 HatchLocal = new Vector3(-18.0f, 0.4f, 2.2f);
        /// <summary>Where the winch basket hangs when it's home, and the A-frame sheave above it.</summary>
        public static readonly Vector3 BasketHomeLocal = new Vector3(-20.3f, -1.3f, 1.7f);
        public static readonly Vector3 WinchTipLocal = new Vector3(-20.3f, 6.4f, 1.7f);

        // ---------- The hub: stations round the boat that you can use between dives ----------

        /// <summary>Something aboard you can walk up to and use (boat space).</summary>
        public sealed class HubStation
        {
            public readonly string Id, Name, Prompt, TouchVerb;
            public readonly Vector3 Local;
            public readonly float Reach;
            public HubStation(string id, string name, string prompt, string verb, Vector3 local, float reach = 2.8f)
            { Id = id; Name = name; Prompt = prompt; TouchVerb = verb; Local = local; Reach = reach; }
        }

        /// <summary>The hub stations, deck first, then the cabin, then the crew room below.</summary>
        public static HubStation[] HubStations => _hubStations ??= new[]
        {
            new HubStation("guide", "SPECIMEN LAB", "Open the field guide · the specimen lab", "GUIDE", new Vector3(-7.8f, MainDeck + 1.3f, 0.95f), 3.0f),
            new HubStation("log", "CREW LOCKERS", "Check your locker · survey log", "LOG", new Vector3(-1.8f, 2.6f, -2.4f), 3.0f),
            new HubStation("archive", "ARCHIVE BOARD", "Read the archive board · recovered lab logs", "READ", new Vector3(-1.6f, 2.85f, 2.82f), 2.6f),
            new HubStation("map", "CHART TABLE", "Study the chart", "MAP", new Vector3(3.85f, SheerAt(3.8f) + 1.1f, 1.05f)),
            new HubStation("coffee", "GALLEY", "Pour a coffee", "SIP", new Vector3(4.0f, SheerAt(3.9f) + 1.2f, -2.2f), 2.0f),
            new HubStation("gear", "WORKBENCH", "Kit out at the workbench · gear", "GEAR", new Vector3(1.5f, BelowFloor + 1.15f, -2.4f)),
            new HubStation("bunk", "BUNKS", "Turn in for the night · end the expedition", "SLEEP", new Vector3(-1.75f, BelowFloor + 0.75f, -2.35f)),
            new HubStation("radio", "RADIO", "Listen to the radio", "TUNE", new Vector3(-0.3f, BelowFloor + 0.92f, -0.22f), 2.0f),
        };
        private static HubStation[] _hubStations;

        // ---------- Inside: the cabin in the deckhouse, and the crew room below it ----------

        /// <summary>Thickness of the deckhouse walls (you can walk in through the aft door).</summary>
        private const float Wall = 0.12f;
        private const float HouseRoof = 4.3f;
        /// <summary>Half-width of the aft doorway.</summary>
        private const float DoorHalf = 0.58f;
        /// <summary>The crew room under the cabin: floor (above the waves, so no sea gets in), ceiling, footprint.</summary>
        public const float BelowFloor = -0.7f, BelowCeiling = 1.45f;
        public const float BelowAft = -3.0f, BelowFore = 3.6f;
        public static readonly float BelowHalf = HouseHalf - Wall;
        /// <summary>The stairs down, along the starboard wall of the cabin: the top at StairTopX, going forward.</summary>
        public const float StairTopX = 0.5f, StairZ0 = 1.75f;
        public static readonly float StairZ1 = HouseHalf - Wall;
        private const int StairCount = 8;
        private const float StairDepth = 0.3f;
        public const float StairBottomX = StairTopX + StairCount * StairDepth;
        private static float StairRise => (SheerAt(StairTopX) - BelowFloor) / StairCount;

        /// <summary>In the stairwell's footprint (boat space).</summary>
        public static bool InStairwell(float x, float z) => x >= StairTopX && x < StairBottomX && z > StairZ0 && z < StairZ1;

        /// <summary>In the crew room's footprint (boat space), stairwell included.</summary>
        public static bool InBelowDeck(float x, float z) => x > BelowAft && x < BelowFore && MathF.Abs(z) < BelowHalf;

        /// <summary>
        /// The top of the solid boat under (x, z) at the level of someone whose eyes are at
        /// <paramref name="eyeY"/> (boat space), or MinValue over the water. Below deck the
        /// deck is a ceiling, not a wall.
        /// </summary>
        public static float SolidTopAt(float x, float z, float eyeY)
        {
            if (InStairwell(x, z)) return StairTopAt(x);
            if (InBelowDeck(x, z) && eyeY < BelowCeiling + 0.05f) return BelowFloor;
            return FloorAt(x, z, 99f, out float top) ? top : float.MinValue;
        }

        /// <summary>The ceiling over someone standing here with their eyes at eyeY (boat space): the cabin roof, the deck over the crew room, or none.</summary>
        public static float CeilingAt(float x, float z, float eyeY)
        {
            if (InBelowDeck(x, z) && !InStairwell(x, z) && eyeY < BelowCeiling + 0.3f) return BelowCeiling;
            if (x > HouseAft && x < HouseFore && MathF.Abs(z) < HouseHalf && eyeY < HouseRoof) return HouseRoof - Wall;
            return float.MaxValue;
        }

        /// <summary>The lowest a walking diver can be here and still be inside the boat.</summary>
        public static float LowestFloorAt(float x, float z) => InBelowDeck(x, z) ? BelowFloor : PlatformTop;

        private static float StairTopAt(float x)
        {
            int k = Math.Clamp((int)((x - StairTopX) / StairDepth), 0, StairCount - 1);
            return SheerAt(StairTopX) - (k + 1) * StairRise;
        }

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
            // The deckhouse walls, with the door in the middle of the aft wall.
            new BoundingBox(new Vector3(HouseAft, MainDeck, -HouseHalf), new Vector3(HouseAft + Wall, HouseRoof, -DoorHalf)),
            new BoundingBox(new Vector3(HouseAft, MainDeck, DoorHalf), new Vector3(HouseAft + Wall, HouseRoof, HouseHalf)),
            new BoundingBox(new Vector3(HouseFore - Wall, MainDeck, -HouseHalf), new Vector3(HouseFore, HouseRoof, HouseHalf)),
            new BoundingBox(new Vector3(HouseAft, MainDeck, -HouseHalf), new Vector3(HouseFore, HouseRoof, -HouseHalf + Wall)),
            new BoundingBox(new Vector3(HouseAft, MainDeck, HouseHalf - Wall), new Vector3(HouseFore, HouseRoof, HouseHalf)),
            // In the cabin: lockers, the mess table and benches, the galley counter, the chart table,
            // and rails round the stairwell.
            new BoundingBox(new Vector3(-3.3f, MainDeck, -2.88f), new Vector3(-0.3f, 3.7f, -2.4f)),
            new BoundingBox(new Vector3(-1.9f, MainDeck, -0.9f), new Vector3(-0.2f, 2.45f, 0.9f)),
            new BoundingBox(new Vector3(3.6f, MainDeck, -2.88f), new Vector3(4.28f, 2.9f, -0.4f)),
            new BoundingBox(new Vector3(3.3f, MainDeck, 0.6f), new Vector3(4.28f, 2.9f, 1.5f)),
            new BoundingBox(new Vector3(StairTopX + 0.35f, MainDeck, StairZ0 - 0.05f), new Vector3(StairBottomX, 2.75f, StairZ0 + 0.05f)),
            new BoundingBox(new Vector3(StairBottomX - 0.05f, MainDeck, StairZ0), new Vector3(StairBottomX + 0.05f, 2.75f, HouseHalf)),
            // In the crew room below: bunks, the workbench, crates.
            new BoundingBox(new Vector3(-2.9f, BelowFloor, -2.88f), new Vector3(-0.6f, BelowCeiling, -1.95f)),
            new BoundingBox(new Vector3(0.4f, BelowFloor, -2.88f), new Vector3(2.7f, BelowFloor + 0.95f, -2.1f)),
            new BoundingBox(new Vector3(-2.9f, BelowFloor, 1.3f), new Vector3(-1.7f, BelowFloor + 0.9f, 2.88f)),
            new BoundingBox(new Vector3(-0.6f, BelowFloor, -0.5f), new Vector3(0.6f, BelowFloor + 0.8f, 0.5f)),
            new BoundingBox(new Vector3(-4.3f, MainDeck, -2.5f), new Vector3(HouseAft, 3.4f, -1.3f)),              // terminal kiosk
            new BoundingBox(new Vector3(-4.3f, MainDeck, 1.4f), new Vector3(HouseAft, 2.9f, 2.4f)),                // crates
            new BoundingBox(new Vector3(-9.6f, MainDeck, 0.9f), new Vector3(-6.0f, 4.0f, 3.4f)),                   // container (the specimen lab)
            new BoundingBox(new Vector3(-14.2f, MainDeck, 2.45f), new Vector3(-12.05f, 2.5f, 3.1f)),               // deck chairs and cool box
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
        /// <summary>The cabin and the crew room (only worth drawing from close by).</summary>
        public Mesh InteriorMesh { get; private set; }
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
            BuildCabin(b);
            BuildBelowDeck(b);
            InteriorMesh = b.Build(device);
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
            if (InStairwell(x, z))
            {
                float step = StairTopAt(x);
                if (step <= maxTop) floor = step;
            }
            else if (InBelowDeck(x, z) && BelowFloor <= maxTop)
                floor = BelowFloor;
            if (x >= SternX && x <= 10.7f && MathF.Abs(z) < HalfWidthAt(x) - 0.1f && !InStairwell(x, z))
            {
                float deck = SheerAt(x);
                if (deck <= maxTop) floor = MathF.Max(floor, deck);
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
                Color deck = a.X < HouseAft ? Palette.Grating : Palette.Deck;
                // Leave the opening for the stairs down to the crew room.
                float h0 = MathF.Max(a.X, StairTopX), h1 = MathF.Min(c.X, StairBottomX);
                if (h1 <= h0) { DeckPiece(b, a.X, c.X, -9f, 9f, deck); continue; }
                DeckPiece(b, a.X, h0, -9f, 9f, deck);
                DeckPiece(b, h0, h1, -9f, StairZ0, deck);
                DeckPiece(b, h0, h1, StairZ1, 9f, deck);
                DeckPiece(b, h1, c.X, -9f, 9f, deck);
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

        /// <summary>A flat piece of deck between x0 and x1, z clipped to [z0, z1] and to the hull's width.</summary>
        private static void DeckPiece(MeshBuilder b, float x0, float x1, float z0, float z1, Color color)
        {
            float w0 = HalfWidthAt(x0), w1 = HalfWidthAt(x1), y0 = SheerAt(x0), y1 = SheerAt(x1);
            float a0 = MathF.Max(z0, -w0), b0 = MathF.Min(z1, w0), a1 = MathF.Max(z0, -w1), b1 = MathF.Min(z1, w1);
            if (b0 <= a0 && b1 <= a1) return;
            Vector3 p0 = new Vector3(x0, y0, a0), p1 = new Vector3(x1, y1, a1), p2 = new Vector3(x1, y1, MathF.Max(a1, b1)), p3 = new Vector3(x0, y0, MathF.Max(a0, b0));
            b.AddWorldTriangleUp(p0, p1, p2, color);
            b.AddWorldTriangleUp(p0, p2, p3, color);
        }

        private static void BuildSuperstructure(MeshBuilder b)
        {
            float d = MainDeck;
            // Main deckhouse: walls round a cabin you can walk into from the work deck.
            b.AddBoxFromTo(new Vector3(HouseAft, d, -HouseHalf), new Vector3(HouseAft + Wall, HouseRoof, -DoorHalf), Palette.HullWhite);
            b.AddBoxFromTo(new Vector3(HouseAft, d, DoorHalf), new Vector3(HouseAft + Wall, HouseRoof, HouseHalf), Palette.HullWhite);
            b.AddBoxFromTo(new Vector3(HouseAft, 3.75f, -DoorHalf), new Vector3(HouseAft + Wall, HouseRoof, DoorHalf), Palette.HullWhite);
            b.AddBoxFromTo(new Vector3(HouseFore - Wall, d, -HouseHalf), new Vector3(HouseFore, HouseRoof, HouseHalf), Palette.HullWhite);
            for (int side = -1; side <= 1; side += 2)
                b.AddBoxFromTo(new Vector3(HouseAft, d, side > 0 ? HouseHalf - Wall : -HouseHalf), new Vector3(HouseFore, HouseRoof, side > 0 ? HouseHalf : -HouseHalf + Wall), Palette.HullWhite);
            b.AddBoxFromTo(new Vector3(HouseAft, HouseRoof - Wall, -HouseHalf), new Vector3(HouseFore, HouseRoof, HouseHalf), Palette.HullWhite);
            for (int side = -1; side <= 1; side += 2)
            {
                // Windows and the side doors go right through the wall, so they show inside too.
                for (float x = -2.8f; x < 3.8f; x += 1.3f)
                    b.AddBoxFromTo(new Vector3(x, 2.9f, side * (HouseHalf - Wall * 0.5f) - 0.1f), new Vector3(x + 0.8f, 3.6f, side * (HouseHalf - Wall * 0.5f) + 0.1f), Palette.Glass);
                b.AddBoxFromTo(new Vector3(-3.3f, d, side * (HouseHalf - Wall * 0.5f) - 0.11f), new Vector3(-2.6f, 3.6f, side * (HouseHalf - Wall * 0.5f) + 0.11f), Palette.Grating);
                Ring(b, new Vector3(-1.6f, 2.5f, side * (HouseHalf + 0.06f)), 0.38f, Palette.SafetyOrange);
            }
            // Aft wall: an open doorway with a yellow-and-black frame, a porthole above, and a Company notice board.
            for (int side = -1; side <= 1; side += 2)
                b.AddBoxFromTo(new Vector3(HouseAft - 0.04f, d, side * DoorHalf - 0.06f), new Vector3(HouseAft + Wall + 0.04f, 3.75f, side * DoorHalf + 0.06f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(HouseAft - 0.04f, 3.69f, -DoorHalf - 0.06f), new Vector3(HouseAft + Wall + 0.04f, 3.8f, DoorHalf + 0.06f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(HouseAft - 0.02f, d, -DoorHalf), new Vector3(HouseAft + Wall + 0.02f, d + 0.06f, DoorHalf), Palette.BootTop);
            b.AddBoxFromTo(new Vector3(HouseAft - 0.06f, 3.95f, -0.12f), new Vector3(HouseAft, 4.15f, 0.12f), Palette.Glass);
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
            // It's the specimen lab now: three lit tank windows in its inboard side, a door, and a sign.
            Color tank = new Color(36, 132, 140, 250);
            Color tankDeep = new Color(16, 70, 96, 250);
            for (int i = 0; i < 3; i++)
            {
                float x0 = -9.35f + i * 1.05f;
                b.AddBoxFromTo(new Vector3(x0 - 0.06f, d + 0.55f, 0.93f), new Vector3(x0 + 0.86f, d + 1.95f, 0.98f), Palette.DarkMetal);
                b.AddBoxFromTo(new Vector3(x0, d + 0.6f, 0.92f), new Vector3(x0 + 0.8f, d + 1.3f, 0.95f), tankDeep);
                b.AddBoxFromTo(new Vector3(x0, d + 1.3f, 0.92f), new Vector3(x0 + 0.8f, d + 1.9f, 0.95f), tank);
                // A specimen in each: a dark body with a tail, and kelp at the bottom.
                float sx = x0 + 0.28f + i * 0.06f, sy = d + 1.15f + (i % 2) * 0.22f;
                Color body = i == 1 ? new Color(220, 110, 60, 250) : new Color(200, 236, 230, 250);
                b.AddBoxFromTo(new Vector3(sx, sy, 0.905f), new Vector3(sx + 0.26f, sy + 0.1f, 0.915f), body);
                b.AddBoxFromTo(new Vector3(sx + 0.26f, sy - 0.03f, 0.905f), new Vector3(sx + 0.34f, sy + 0.13f, 0.915f), body);
                for (int k = 0; k < 3; k++)
                    b.AddBoxFromTo(new Vector3(x0 + 0.08f + k * 0.12f, d + 0.6f, 0.91f), new Vector3(x0 + 0.11f + k * 0.12f, d + 0.8f + k * 0.07f, 0.915f), new Color(60, 150, 80, 250));
                for (int k = 0; k < 4; k++)
                    b.AddBoxFromTo(new Vector3(x0 + 0.63f + (k % 2) * 0.03f, d + 0.7f + k * 0.28f, 0.905f), new Vector3(x0 + 0.655f + (k % 2) * 0.03f, d + 0.725f + k * 0.28f, 0.912f), new Color(190, 240, 240, 250));
            }
            b.AddBoxFromTo(new Vector3(-6.2f, d + 2.0f, 0.9f), new Vector3(-6.1f, d + 2.15f, 1.0f), new Color(80, 255, 160, 250)); // status lamp
            b.AddBoxFromTo(new Vector3(-9.4f, d + 2.05f, 0.94f), new Vector3(-6.9f, d + 2.3f, 0.97f), Palette.HullNavy);   // sign
            b.AddBoxFromTo(new Vector3(-9.3f, d + 2.12f, 0.93f), new Vector3(-7.0f, d + 2.23f, 0.94f), Palette.CompanyYellow);

            // A pair of folding chairs and a cool box by the tanks: the crew's spot in the sun.
            const float cz = 2.75f;
            foreach (float cx in new[] { -13.9f, -13.0f })
            {
                b.AddBoxFromTo(new Vector3(cx - 0.3f, d + 0.4f, cz - 0.3f), new Vector3(cx + 0.3f, d + 0.45f, cz + 0.3f), Palette.SafetyOrange);
                b.AddBoxFromTo(new Vector3(cx - 0.3f, d + 0.45f, cz + 0.25f), new Vector3(cx + 0.3f, d + 1.05f, cz + 0.3f), Palette.SafetyOrange);
                foreach (float lx in new[] { -0.27f, 0.27f })
                    b.AddBoxFromTo(new Vector3(cx + lx - 0.02f, d, cz - 0.28f), new Vector3(cx + lx + 0.02f, d + 0.42f, cz + 0.28f), Palette.DarkMetal);
            }
            b.AddBoxFromTo(new Vector3(-12.5f, d, 2.55f), new Vector3(-12.1f, d + 0.4f, 2.95f), Palette.HullWhite);
            b.AddBoxFromTo(new Vector3(-12.52f, d + 0.4f, 2.53f), new Vector3(-12.08f, d + 0.46f, 2.97f), Palette.HullRed);

            // String lights from the deckhouse to the A-frame, glowing warm.
            Color bulb = new Color(255, 214, 140, 250);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 a = new Vector3(HouseAft - 0.1f, HouseRoof - 0.1f, side * 2.7f);
                Vector3 c = new Vector3(-16.3f, d + 3.6f, side * 3.4f);
                Vector3 prev = a;
                for (int i = 1; i <= 16; i++)
                {
                    float u = i / 16f;
                    Vector3 p = Vector3.Lerp(a, c, u) - new Vector3(0f, MathF.Sin(u * MathF.PI) * 0.9f, 0f);
                    Shapes.Prism(b, prev, p, 0.012f, 0.012f, 3, Palette.DarkMetal);
                    if (i < 16) b.AddBoxFromTo(p - new Vector3(0.06f, 0.12f, 0.06f), p + new Vector3(0.06f, -0.02f, 0.06f), bulb);
                    prev = p;
                }
            }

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
        // ---------- Inside ----------

        private static readonly Color CabinPanel = new Color(150, 184, 164);
        private static readonly Color CabinLower = new Color(84, 116, 104);
        private static readonly Color Ceiling = new Color(226, 224, 212);
        private static readonly Color RubberFloor = new Color(120, 58, 46);
        private static readonly Color Locker = new Color(86, 104, 120);
        private static readonly Color Bunk = new Color(54, 70, 96);
        private static readonly Color Wood = new Color(132, 98, 66);

        /// <summary>The cabin in the deckhouse: a mess for the crew, with the stairs down.</summary>
        private static void BuildCabin(MeshBuilder b)
        {
            float d = MainDeck;
            float inA = HouseAft + Wall, inF = HouseFore - Wall, inH = HouseHalf - Wall;
            // Pale green lining with a darker band low down, a light ceiling, lights in it.
            float roofIn = HouseRoof - Wall;
            for (int side = -1; side <= 1; side += 2)
            {
                b.AddBoxFromTo(new Vector3(inA, d, side * inH - 0.02f), new Vector3(inF, roofIn, side * inH + 0.02f), CabinPanel);
                b.AddBoxFromTo(new Vector3(inA, d, side * inH - 0.03f), new Vector3(inF, d + 1.0f, side * inH + 0.03f), CabinLower);
                b.AddBoxFromTo(new Vector3(inA - 0.02f, d, side > 0 ? DoorHalf : -inH), new Vector3(inA + 0.02f, roofIn, side > 0 ? inH : -DoorHalf), CabinPanel);
            }
            b.AddBoxFromTo(new Vector3(inF - 0.02f, d, -inH), new Vector3(inF + 0.02f, roofIn, inH), CabinPanel);
            b.AddBoxFromTo(new Vector3(inF - 0.03f, d, -inH), new Vector3(inF + 0.03f, d + 1.0f, inH), CabinLower);
            b.AddBoxFromTo(new Vector3(inA, roofIn - 0.02f, -inH), new Vector3(inF, roofIn + 0.01f, inH), Ceiling);
            // Rubber matting on the cabin floor (it follows the deck's slope in two pieces).
            Mat(inA, StairTopX - 0.25f, -inH, inH);
            // Forward of the stairs' top: beside the stairwell, then the full width up to the fore wall.
            Mat(StairTopX - 0.25f, StairBottomX, -inH, StairZ0);
            Mat(StairBottomX, inF, -inH, inH);

            void Mat(float x0, float x1, float z0, float z1)
            {
                float y0 = SheerAt(x0) + 0.01f, y1 = SheerAt(x1) + 0.01f;
                b.AddWorldTriangleUp(new Vector3(x0, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), RubberFloor);
                b.AddWorldTriangleUp(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), new Vector3(x0, y0, z1), RubberFloor);
            }
            foreach (float x in new[] { -1.6f, 2.0f })
                b.AddBoxFromTo(new Vector3(x - 0.5f, HouseRoof - Wall - 0.05f, -0.25f), new Vector3(x + 0.5f, HouseRoof - Wall, 0.25f), Palette.Lamp);

            // Lockers along the port wall, one per diver, with a yellow name strip.
            b.AddBoxFromTo(new Vector3(-3.3f, d, -inH), new Vector3(-0.3f, 3.7f, -2.4f), Locker);
            for (float x = -3.3f; x < -0.3f; x += 0.6f)
            {
                b.AddBoxFromTo(new Vector3(x - 0.015f, d + 0.05f, -2.42f), new Vector3(x + 0.015f, 3.65f, -2.38f), Palette.DarkMetal);
                b.AddBoxFromTo(new Vector3(x + 0.12f, 3.2f, -2.41f), new Vector3(x + 0.48f, 3.32f, -2.38f), Palette.CompanyYellow);
                b.AddBoxFromTo(new Vector3(x + 0.46f, 2.4f, -2.42f), new Vector3(x + 0.5f, 2.7f, -2.37f), Palette.DarkMetal);
            }

            // The mess table and two benches.
            b.AddBoxFromTo(new Vector3(-1.75f, d + 0.72f, -0.45f), new Vector3(-0.35f, d + 0.78f, 0.45f), Wood);
            b.AddBoxFromTo(new Vector3(-1.1f, d, -0.08f), new Vector3(-1.0f, d + 0.72f, 0.08f), Palette.DarkMetal);
            for (int side = -1; side <= 1; side += 2)
            {
                b.AddBoxFromTo(new Vector3(-1.85f, d + 0.42f, side * 0.62f - 0.18f), new Vector3(-0.25f, d + 0.48f, side * 0.62f + 0.18f), Wood);
                b.AddBoxFromTo(new Vector3(-1.1f, d, side * 0.62f - 0.05f), new Vector3(-1.0f, d + 0.42f, side * 0.62f + 0.05f), Palette.DarkMetal);
            }
            // Mugs and a deck of cards someone didn't finish.
            b.AddBoxFromTo(new Vector3(-1.4f, d + 0.78f, -0.2f), new Vector3(-1.32f, d + 0.88f, -0.12f), Palette.HullWhite);
            b.AddBoxFromTo(new Vector3(-0.7f, d + 0.78f, 0.15f), new Vector3(-0.62f, d + 0.88f, 0.23f), Palette.SafetyOrange);
            b.AddBoxFromTo(new Vector3(-1.05f, d + 0.78f, -0.05f), new Vector3(-0.9f, d + 0.8f, 0.05f), Palette.HullRed);

            // The archive board on the starboard wall: cork, pinned pages, a Company notice.
            b.AddBoxFromTo(new Vector3(-2.6f, 2.35f, inH - 0.04f), new Vector3(-0.6f, 3.35f, inH - 0.01f), Wood);
            b.AddBoxFromTo(new Vector3(-2.5f, 2.45f, inH - 0.05f), new Vector3(-0.7f, 3.25f, inH - 0.04f), new Color(176, 132, 84));
            {
                var rng = new Random(7);
                for (int i = 0; i < 9; i++)
                {
                    float px = -2.4f + (i % 3) * 0.6f + (float)rng.NextDouble() * 0.12f;
                    float py = 2.55f + (i / 3) * 0.24f + (float)rng.NextDouble() * 0.05f;
                    Color paper = i == 4 ? Palette.CompanyYellow : i % 4 == 1 ? new Color(200, 220, 226) : Palette.HullWhite;
                    b.AddBoxFromTo(new Vector3(px, py, inH - 0.06f), new Vector3(px + 0.34f, py + 0.2f, inH - 0.05f), paper);
                    b.AddBoxFromTo(new Vector3(px + 0.15f, py + 0.16f, inH - 0.07f), new Vector3(px + 0.19f, py + 0.2f, inH - 0.06f), Palette.HullRed);
                }
            }

            // The galley counter along the fore wall, with the coffee machine.
            float gd = SheerAt(3.9f);
            b.AddBoxFromTo(new Vector3(3.6f, d, -inH), new Vector3(inF, gd + 0.92f, -0.4f), Palette.HullNavy);
            b.AddBoxFromTo(new Vector3(3.55f, gd + 0.92f, -inH), new Vector3(inF, gd + 0.97f, -0.35f), Palette.DarkMetal);
            b.AddBoxFromTo(new Vector3(3.85f, gd + 0.97f, -2.4f), new Vector3(4.2f, gd + 1.4f, -2.0f), Palette.BootTop);
            b.AddBoxFromTo(new Vector3(3.84f, gd + 1.25f, -2.3f), new Vector3(3.86f, gd + 1.3f, -2.24f), Palette.ScreenGreen);
            b.AddBoxFromTo(new Vector3(3.8f, gd + 0.97f, -1.4f), new Vector3(4.0f, gd + 1.12f, -1.2f), Palette.HullWhite);
            // A Company poster above it: EMPLOYEE OF THE MONTH (vacant).
            b.AddBoxFromTo(new Vector3(inF - 0.02f, 2.7f, -2.2f), new Vector3(inF, 3.6f, -1.3f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(inF - 0.03f, 2.9f, -2.0f), new Vector3(inF - 0.01f, 3.35f, -1.5f), Palette.HullNavy);

            // The helm: a console against the fore wall and a wooden wheel, where the crew sets
            // tomorrow's course.
            {
                float hd = SheerAt(3.9f);
                Vector3 hub = HelmLocal;
                b.AddBoxFromTo(new Vector3(3.7f, d, -0.3f), new Vector3(inF, hd + 1.05f, 0.46f), Palette.HullNavy);
                b.AddBoxFromTo(new Vector3(3.66f, hd + 1.05f, -0.32f), new Vector3(inF, hd + 1.1f, 0.48f), Palette.DarkMetal);
                b.Transform = Matrix.CreateRotationZ(0.6f) * Matrix.CreateTranslation(3.98f, hd + 1.28f, 0.08f);
                b.AddBox(Vector3.Zero, new Vector3(0.04f, 0.3f, 0.5f), Palette.ScreenGreen);
                b.Transform = Matrix.Identity;
                // The column the wheel turns on.
                Shapes.Prism(b, new Vector3(3.72f, hub.Y, hub.Z), new Vector3(hub.X - 0.04f, hub.Y, hub.Z), 0.06f, 0.05f, 6, Palette.DarkMetal);
                // Rim, spokes with handles, and the hub.
                const int seg = 14;
                const float r = 0.36f;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * MathHelper.TwoPi / seg, a1 = (i + 1) * MathHelper.TwoPi / seg;
                    Vector3 p0 = hub + new Vector3(0f, MathF.Sin(a0) * r, MathF.Cos(a0) * r);
                    Vector3 p1 = hub + new Vector3(0f, MathF.Sin(a1) * r, MathF.Cos(a1) * r);
                    Shapes.Prism(b, p0, p1, 0.028f, 0.028f, 4, Wood);
                }
                for (int i = 0; i < 6; i++)
                {
                    float a = i * MathHelper.TwoPi / 6f + 0.26f;
                    Vector3 dir = new Vector3(0f, MathF.Sin(a), MathF.Cos(a));
                    Shapes.Prism(b, hub, hub + dir * (r + 0.13f), 0.02f, 0.02f, 4, Wood);
                    Shapes.Prism(b, hub + dir * (r + 0.04f), hub + dir * (r + 0.15f), 0.032f, 0.026f, 5, Palette.CompanyYellow);
                }
                b.AddBoxFromTo(hub - new Vector3(0.05f, 0.07f, 0.07f), hub + new Vector3(0.03f, 0.07f, 0.07f), Palette.DarkMetal);
            }

            // The chart table with a glowing plotter.
            float cd = SheerAt(3.8f);
            b.AddBoxFromTo(new Vector3(3.3f, d, 0.6f), new Vector3(inF, cd + 0.95f, 1.5f), Wood);
            b.Transform = Matrix.CreateRotationZ(0.5f) * Matrix.CreateTranslation(3.85f, cd + 1.1f, 1.05f);
            b.AddBox(Vector3.Zero, new Vector3(0.05f, 0.4f, 0.6f), Palette.ScreenGreen);
            b.Transform = Matrix.Identity;

            // The stairwell: a yellow rail round it, and a trim round the opening.
            float sd = SheerAt(StairTopX);
            for (float x = StairTopX + 0.4f; x <= StairBottomX + 0.01f; x += 0.65f)
                b.AddBoxFromTo(new Vector3(x - 0.03f, sd, StairZ0 - 0.03f), new Vector3(x + 0.03f, sd + 1.0f, StairZ0 + 0.03f), Palette.CompanyYellow);
            Shapes.Prism(b, new Vector3(StairTopX + 0.4f, sd + 1.0f, StairZ0), new Vector3(StairBottomX, SheerAt(StairBottomX) + 1.0f, StairZ0), 0.035f, 0.035f, 4, Palette.CompanyYellow);
            Shapes.Prism(b, new Vector3(StairBottomX, SheerAt(StairBottomX) + 1.0f, StairZ0), new Vector3(StairBottomX, SheerAt(StairBottomX) + 1.0f, StairZ1), 0.035f, 0.035f, 4, Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(StairBottomX - 0.03f, SheerAt(StairBottomX), (StairZ0 + StairZ1) * 0.5f - 0.03f), new Vector3(StairBottomX + 0.03f, SheerAt(StairBottomX) + 1.0f, (StairZ0 + StairZ1) * 0.5f + 0.03f), Palette.CompanyYellow);
            // Hatched edge where the stairs start.
            b.AddBoxFromTo(new Vector3(StairTopX - 0.25f, sd, StairZ0), new Vector3(StairTopX, sd + 0.012f, StairZ1), Palette.CompanyYellow);
        }

        /// <summary>The crew room under the cabin: bunks, a workbench, crates. Above the waterline, just.</summary>
        private static void BuildBelowDeck(MeshBuilder b)
        {
            float f = BelowFloor, c = BelowCeiling, h = BelowHalf;
            // Floor, walls and ceiling, all facing in.
            b.AddWorldTriangleUp(new Vector3(BelowAft, f, -h), new Vector3(BelowFore, f, -h), new Vector3(BelowFore, f, h), RubberFloor);
            b.AddWorldTriangleUp(new Vector3(BelowAft, f, -h), new Vector3(BelowFore, f, h), new Vector3(BelowAft, f, h), RubberFloor);
            // A darker band low on the walls.
            b.AddBoxFromTo(new Vector3(BelowAft, f, -h), new Vector3(BelowAft + 0.03f, f + 0.8f, h), CabinLower);
            b.AddBoxFromTo(new Vector3(BelowFore - 0.03f, f, -h), new Vector3(BelowFore, f + 0.8f, h), CabinLower);
            for (int side = -1; side <= 1; side += 2)
                b.AddBoxFromTo(new Vector3(BelowAft, f, side * h - 0.03f), new Vector3(BelowFore, f + 0.8f, side * h + 0.03f), CabinLower);
            Face(b, new Vector3(BelowAft, f, -h), new Vector3(BelowAft, f, h), new Vector3(BelowAft, c, h), new Vector3(BelowAft, c, -h), Vector3.UnitX, CabinPanel);
            Face(b, new Vector3(BelowFore, f, -h), new Vector3(BelowFore, f, h), new Vector3(BelowFore, c, h), new Vector3(BelowFore, c, -h), -Vector3.UnitX, CabinPanel);
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * h;
                Face(b, new Vector3(BelowAft, f, z), new Vector3(BelowFore, f, z), new Vector3(BelowFore, c, z), new Vector3(BelowAft, c, z), new Vector3(0f, 0f, -side), CabinPanel);
                // Ribs: the hull frames showing on the walls.
                for (float x = BelowAft + 0.6f; x < BelowFore; x += 1.2f)
                    b.AddBoxFromTo(new Vector3(x - 0.06f, f, z - side * 0.1f - 0.05f), new Vector3(x + 0.06f, c, z + 0.01f * side + 0.05f), Palette.HullNavy);
            }
            // The ceiling (the underside of the deck), with the stairwell opening in it.
            CeilingPiece(b, BelowAft, StairTopX, -h, h, c);
            CeilingPiece(b, StairTopX, StairBottomX, -h, StairZ0, c);
            CeilingPiece(b, StairBottomX, BelowFore, -h, h, c);
            // Close the gap between the ceiling and the deck round the opening.
            float s0 = SheerAt(StairTopX), s1 = SheerAt(StairBottomX);
            Face(b, new Vector3(StairTopX, c, StairZ0), new Vector3(StairTopX, c, StairZ1), new Vector3(StairTopX, s0, StairZ1), new Vector3(StairTopX, s0, StairZ0), Vector3.UnitX, Palette.DarkMetal);
            Face(b, new Vector3(StairBottomX, c, StairZ0), new Vector3(StairBottomX, c, StairZ1), new Vector3(StairBottomX, s1, StairZ1), new Vector3(StairBottomX, s1, StairZ0), -Vector3.UnitX, Palette.DarkMetal);
            Face(b, new Vector3(StairTopX, c, StairZ0), new Vector3(StairBottomX, c, StairZ0), new Vector3(StairBottomX, s1, StairZ0), new Vector3(StairTopX, s0, StairZ0), Vector3.UnitZ, Palette.DarkMetal);
            Face(b, new Vector3(StairTopX, c - 0.05f, StairZ1), new Vector3(StairBottomX, c - 0.05f, StairZ1), new Vector3(StairBottomX, MainDeck + 0.05f, StairZ1), new Vector3(StairTopX, MainDeck + 0.05f, StairZ1), -Vector3.UnitZ, CabinPanel);

            // The stairs: steel treads with yellow nosings.
            for (int k = 0; k < StairCount; k++)
            {
                float x0 = StairTopX + k * StairDepth, top = s0 - (k + 1) * StairRise;
                b.AddBoxFromTo(new Vector3(x0, f, StairZ0), new Vector3(x0 + StairDepth, top, StairZ1), Palette.Grating);
                b.AddBoxFromTo(new Vector3(x0 - 0.005f, top - 0.04f, StairZ0), new Vector3(x0 + 0.06f, top + 0.005f, StairZ1), Palette.CompanyYellow);
            }

            // Bunks along the port side: two tiers, navy blankets, white pillows.
            float bx0 = -2.9f, bx1 = -0.6f, bz = -h;
            foreach (float y in new[] { f + 0.35f, f + 1.3f })
            {
                b.AddBoxFromTo(new Vector3(bx0, y, bz), new Vector3(bx1, y + 0.08f, -1.95f), Palette.DarkMetal);
                b.AddBoxFromTo(new Vector3(bx0 + 0.05f, y + 0.08f, bz + 0.05f), new Vector3(bx1 - 0.05f, y + 0.22f, -2.0f), Bunk);
                b.AddBoxFromTo(new Vector3(bx0 + 0.1f, y + 0.22f, bz + 0.15f), new Vector3(bx0 + 0.55f, y + 0.32f, -2.1f), Palette.HullWhite);
            }
            foreach (float x in new[] { bx0, bx1 })
                b.AddBoxFromTo(new Vector3(x - 0.04f, f, -1.99f), new Vector3(x + 0.04f, c, -1.91f), Palette.DarkMetal);

            // A workbench with tools and a spare tank.
            b.AddBoxFromTo(new Vector3(0.4f, f, -h), new Vector3(2.7f, f + 0.9f, -2.1f), Palette.HullNavy);
            b.AddBoxFromTo(new Vector3(0.35f, f + 0.9f, -h), new Vector3(2.75f, f + 0.95f, -2.05f), Wood);
            b.AddBoxFromTo(new Vector3(0.7f, f + 0.95f, -2.6f), new Vector3(1.1f, f + 1.1f, -2.3f), Palette.SafetyOrange);
            Shapes.Prism(b, new Vector3(1.6f, f + 1.05f, -2.5f), new Vector3(2.4f, f + 1.05f, -2.5f), 0.1f, 0.1f, 6, Palette.CompanyYellow, capTop: true);
            b.AddBoxFromTo(new Vector3(0.6f, f + 1.3f, -h + 0.01f), new Vector3(2.5f, f + 1.9f, -h + 0.04f), Palette.Grating); // tool board

            // Crates and a life ring on the starboard side.
            b.AddBoxFromTo(new Vector3(-2.9f, f, 1.3f), new Vector3(-1.7f, f + 0.6f, 2.5f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(-2.8f, f + 0.6f, 1.6f), new Vector3(-1.9f, f + 1.05f, 2.5f), Wood);
            b.AddBoxFromTo(new Vector3(-2.75f, f + 0.25f, 1.29f), new Vector3(-1.85f, f + 0.35f, 1.3f), Palette.BootTop);
            Ring(b, new Vector3(-0.8f, f + 1.3f, h - 0.1f), 0.32f, Palette.SafetyOrange);

            // A small table with a lamp, under a bare bulb.
            b.AddBoxFromTo(new Vector3(-0.55f, f + 0.72f, -0.45f), new Vector3(0.55f, f + 0.78f, 0.45f), Wood);
            b.AddBoxFromTo(new Vector3(-0.05f, f, -0.05f), new Vector3(0.05f, f + 0.72f, 0.05f), Palette.DarkMetal);
            b.AddBoxFromTo(new Vector3(0.15f, f + 0.78f, 0.1f), new Vector3(0.3f, f + 0.95f, 0.25f), Palette.Lamp);
            // The radio: crackles with Nereid traffic and other boats.
            b.AddBoxFromTo(new Vector3(-0.5f, f + 0.78f, -0.38f), new Vector3(-0.1f, f + 1.0f, -0.08f), Palette.DarkMetal);
            b.AddBoxFromTo(new Vector3(-0.45f, f + 0.84f, -0.07f), new Vector3(-0.25f, f + 0.95f, -0.06f), new Color(255, 170, 60, 250));
            b.AddBoxFromTo(new Vector3(-0.2f, f + 0.85f, -0.07f), new Vector3(-0.14f, f + 0.93f, -0.05f), Palette.HullWhite);
            Shapes.Prism(b, new Vector3(-0.15f, f + 1.0f, -0.3f), new Vector3(-0.1f, f + 1.45f, -0.35f), 0.008f, 0.008f, 3, Palette.DarkMetal);
            foreach (float x in new[] { -1.8f, 1.2f })
            {
                b.AddBoxFromTo(new Vector3(x - 0.01f, c - 0.25f, -0.01f), new Vector3(x + 0.01f, c, 0.01f), Palette.BootTop);
                b.AddBoxFromTo(new Vector3(x - 0.07f, c - 0.4f, -0.07f), new Vector3(x + 0.07f, c - 0.25f, 0.07f), Palette.Lamp);
            }
        }

        private static void CeilingPiece(MeshBuilder b, float x0, float x1, float z0, float z1, float y)
        {
            Face(b, new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), -Vector3.UnitY, Ceiling);
        }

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

        public void Dispose()
        {
            Mesh?.Dispose();
            InteriorMesh?.Dispose();
        }
    }
}
