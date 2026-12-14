using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Rendering;

namespace DeepContract.Game.World
{
    /// <summary>
    /// The Company dive-support vessel <i>Quarterly Outlook</i>: the hub between dives. About
    /// 21 m long, built from code in its own local space (bow towards +X, waterline at y = 0),
    /// then bobbed on the waves each frame. Everything a diver uses from the water sits at
    /// the stern: the dive platform with the salvage hatch, the Company terminal kiosk and
    /// the A-frame that lowers the winch basket.
    /// </summary>
    public sealed class Boat : IDisposable
    {
        /// <summary>Local-space boxes the diver can't swim through (the hull, stern to bow).</summary>
        public static readonly BoundingBox[] LocalHull =
        {
            new BoundingBox(new Vector3(-10.25f, -2.6f, -3.6f), new Vector3(6.2f, 3.4f, 3.6f)),
            new BoundingBox(new Vector3(6.2f, -2.4f, -2.5f), new Vector3(9.0f, 3.6f, 2.5f)),
            new BoundingBox(new Vector3(9.0f, -1.8f, -1.1f), new Vector3(11.2f, 3.8f, 1.1f)),
        };

        /// <summary>Where divers come up and climb on: the stern dive platform (local x).</summary>
        public const float SternX = -10.25f;
        public const float PlatformAftX = -11.5f;

        public Mesh Mesh { get; private set; }
        public Matrix World { get; private set; } = Matrix.Identity;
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

        /// <summary>Gentle bob and roll on the swell (a big boat moves less than the old one did).</summary>
        public void Update(float time)
        {
            float heave = WaterSurface.HeightAt(Position.X, Position.Z, time) * 0.35f;
            World = Matrix.CreateRotationZ(MathF.Sin(time * 0.41f) * 0.012f)
                  * Matrix.CreateRotationX(MathF.Sin(time * 0.57f + 1f) * 0.022f)
                  * Matrix.CreateTranslation(Position + new Vector3(0f, heave, 0f));
            _inverse = Matrix.Invert(World);
        }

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
            new Station(-10.25f, 3.25f, -1.6f, 1.55f),
            new Station(-7.5f, 3.5f, -2.3f, 1.55f),
            new Station(-2.0f, 3.55f, -2.5f, 1.6f),
            new Station(3.0f, 3.45f, -2.5f, 1.75f),
            new Station(6.0f, 2.85f, -2.35f, 2.1f),
            new Station(8.2f, 1.95f, -2.0f, 2.6f),
            new Station(9.8f, 0.95f, -1.4f, 3.0f),
            new Station(10.9f, 0.08f, -0.4f, 3.2f),
        };

        private const float WaterlineY = 0.0f;

        /// <summary>A point on the hull side at height y (between keel and sheer) for a station.</summary>
        private static Vector3 Side(in Station s, float t, int side)
        {
            // t: 0 keel, 0.35 bilge, 0.55 waterline, 1 sheer. Flared above the waterline.
            float y, w;
            float bilgeY = s.Keel * 0.45f;
            if (t < 0.35f) { float k = t / 0.35f; y = MathHelper.Lerp(s.Keel, bilgeY, k); w = s.HalfWidth * 0.8f * MathF.Sqrt(k); }
            else if (t < 0.55f) { float k = (t - 0.35f) / 0.2f; y = MathHelper.Lerp(bilgeY, WaterlineY, k); w = s.HalfWidth * MathHelper.Lerp(0.8f, 0.94f, k); }
            else { float k = (t - 0.55f) / 0.45f; y = MathHelper.Lerp(WaterlineY, s.Sheer, k); w = s.HalfWidth * MathHelper.Lerp(0.94f, 1f, k); }
            return new Vector3(s.X, y, side * w);
        }

        private static void BuildHull(MeshBuilder b)
        {
            // Bands of the hull side: (from t, to t, colour). Antifouling red below the
            // waterline, a black boot stripe, navy topsides, a Company-yellow band, white sheer.
            var bands = new (float, float, Color)[]
            {
                (0f, 0.35f, Palette.HullRed), (0.35f, 0.55f, Palette.HullRed),
                (0.55f, 0.6f, Palette.BootTop), (0.6f, 0.83f, Palette.HullNavy),
                (0.83f, 0.92f, Palette.CompanyYellow), (0.92f, 1f, Palette.HullWhite),
            };
            for (int i = 0; i < Stations.Length - 1; i++)
            {
                Station a = Stations[i], c = Stations[i + 1];
                for (int side = -1; side <= 1; side += 2)
                {
                    foreach (var (t0, t1, col) in bands)
                    {
                        Face(b, Side(a, t0, side), Side(c, t0, side), Side(c, t1, side), Side(a, t1, side), new Vector3(0f, 0f, side), col);
                    }
                }
            }

            // Transom: a fan from the centreline, same bands.
            Station st = Stations[0];
            for (int side = -1; side <= 1; side += 2)
            {
                float[] ts = { 0f, 0.35f, 0.55f, 0.6f, 0.83f, 0.92f, 1f };
                for (int i = 0; i < ts.Length - 1; i++)
                {
                    Vector3 p0 = Side(st, ts[i], side), p1 = Side(st, ts[i + 1], side);
                    Vector3 c0 = new Vector3(st.X, p0.Y, 0f), c1 = new Vector3(st.X, p1.Y, 0f);
                    Color col = ts[i] < 0.55f ? Palette.HullRed : ts[i] < 0.6f ? Palette.BootTop : ts[i] < 0.83f ? Palette.HullNavy : ts[i] < 0.92f ? Palette.CompanyYellow : Palette.HullWhite;
                    Face(b, c0, p0, p1, c1, -Vector3.UnitX, col);
                }
            }

            // Bulwarks: solid walls round the foredeck, rails further aft.
            for (int i = 2; i < Stations.Length - 1; i++)
            {
                Station a = Stations[i], c = Stations[i + 1];
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 a0 = new Vector3(a.X, a.Sheer, side * a.HalfWidth), c0 = new Vector3(c.X, c.Sheer, side * c.HalfWidth);
                    Vector3 a1 = a0 + new Vector3(0f, 0.95f, 0f), c1 = c0 + new Vector3(0f, 0.95f, 0f);
                    b.AddDoubleQuad(a0, c0, c1, a1, i < 3 ? Palette.HullWhite : Palette.HullNavy);
                    Shapes.Prism(b, a1, c1, 0.07f, 0.07f, 4, Palette.HullWhite);
                }
            }

            // Rub rails along the sheer.
            for (int i = 0; i < Stations.Length - 2; i++)
            {
                Station a = Stations[i], c = Stations[i + 1];
                for (int side = -1; side <= 1; side += 2)
                    Shapes.Prism(b, Side(a, 0.9f, side) + new Vector3(0f, 0f, side * 0.06f), Side(c, 0.9f, side) + new Vector3(0f, 0f, side * 0.06f), 0.09f, 0.09f, 4, Palette.DarkMetal);
            }

            // Portholes on the topsides, and the Company diamond on each bow.
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = -6.5f; x <= 4.5f; x += 1.6f)
                {
                    float w = HalfWidthAt(x) * 0.985f + 0.02f;
                    b.AddBoxFromTo(new Vector3(x - 0.2f, 0.95f, side * w - 0.05f), new Vector3(x + 0.2f, 1.25f, side * w + 0.05f), Palette.Glass);
                }
                Vector3 logo = new Vector3(7.4f, 1.55f, side * (HalfWidthAt(7.4f) * 0.97f + 0.05f));
                b.Transform = Matrix.CreateRotationX(MathHelper.PiOver4) * Matrix.CreateTranslation(logo);
                b.AddBox(Vector3.Zero, new Vector3(0.1f, 0.85f, 0.85f), Palette.CompanyYellow);
                b.AddBox(new Vector3(side * 0.02f, 0f, 0f), new Vector3(0.1f, 0.45f, 0.45f), Palette.HullNavy);
                b.Transform = Matrix.Identity;
            }
        }

        /// <summary>What divers see from below: keel, propeller, rudder, a bulbous bow.</summary>
        private static void BuildUnderwater(MeshBuilder b)
        {
            // Skeg along the keel.
            b.AddBoxFromTo(new Vector3(-8.6f, -2.75f, -0.15f), new Vector3(5.5f, -2.3f, 0.15f), Palette.HullRed);
            // Propeller shaft, hub and four blades.
            Shapes.Prism(b, new Vector3(-6.5f, -1.9f, 0f), new Vector3(-8.9f, -1.9f, 0f), 0.14f, 0.14f, 6, Palette.DarkMetal);
            Shapes.Prism(b, new Vector3(-8.9f, -1.9f, 0f), new Vector3(-9.3f, -1.9f, 0f), 0.28f, 0.12f, 6, Palette.Rope, capTop: true);
            for (int i = 0; i < 4; i++)
            {
                b.Transform = Matrix.CreateRotationY(0.35f) * Matrix.CreateTranslation(0f, 0.55f, 0f)
                            * Matrix.CreateRotationX(i * MathHelper.PiOver2 + 0.3f) * Matrix.CreateTranslation(-9.05f, -1.9f, 0f);
                b.AddBox(Vector3.Zero, new Vector3(0.06f, 0.9f, 0.5f), Palette.Rope);
            }
            b.Transform = Matrix.Identity;
            // Rudder behind the propeller.
            b.AddBoxFromTo(new Vector3(-10.1f, -2.6f, -0.09f), new Vector3(-9.55f, -0.7f, 0.09f), Palette.HullRed);
            // Bulbous bow.
            Shapes.Prism(b, new Vector3(9.4f, -1.3f, 0f), new Vector3(11.3f, -1.15f, 0f), 0.55f, 0.32f, 8, Palette.HullRed, capTop: true);
            // Sacrificial anodes, the zinc blocks that dot every working hull.
            for (float x = -5f; x <= 4f; x += 3f)
                for (int side = -1; side <= 1; side += 2)
                    b.AddBoxFromTo(new Vector3(x - 0.25f, -1.6f, side * 2.75f - 0.08f), new Vector3(x + 0.25f, -1.4f, side * 2.75f + 0.08f), Palette.Grating);
        }

        // ---------- Deck and superstructure ----------

        private static float SheerAt(float x) => Lerp(x, s => s.Sheer);
        private static float HalfWidthAt(float x) => Lerp(x, s => s.HalfWidth);

        private static float Lerp(float x, Func<Station, float> get)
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

        private const float MainDeck = 1.55f;

        private static void BuildDeck(MeshBuilder b)
        {
            // Deck surface following the sheer (it rises to the foredeck).
            for (int i = 0; i < Stations.Length - 1; i++)
            {
                Station a = Stations[i], c = Stations[i + 1];
                Vector3 aL = new Vector3(a.X, a.Sheer, -a.HalfWidth), aR = new Vector3(a.X, a.Sheer, a.HalfWidth);
                Vector3 cL = new Vector3(c.X, c.Sheer, -c.HalfWidth), cR = new Vector3(c.X, c.Sheer, c.HalfWidth);
                Color deck = a.X < -3.5f ? Palette.Grating : Palette.Deck;
                b.AddWorldTriangleUp(aL, cL, cR, deck);
                b.AddWorldTriangleUp(aL, cR, aR, deck);
            }
            // Yellow safety lines round the working deck.
            for (int side = -1; side <= 1; side += 2)
                b.AddBoxFromTo(new Vector3(-10.1f, MainDeck, side * 2.9f - 0.06f), new Vector3(-3.6f, MainDeck + 0.02f, side * 2.9f + 0.06f), Palette.CompanyYellow);

            // Railings aft, where there's no bulwark.
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = -10.0f; x <= -2.0f; x += 1.6f)
                {
                    float w = HalfWidthAt(x) - 0.1f, y = SheerAt(x);
                    b.AddBoxFromTo(new Vector3(x - 0.04f, y, side * w - 0.04f), new Vector3(x + 0.04f, y + 1.05f, side * w + 0.04f), Palette.HullWhite);
                }
                Shapes.Prism(b, new Vector3(-10.0f, MainDeck + 1.05f, side * (HalfWidthAt(-10f) - 0.1f)),
                                new Vector3(-2.0f, MainDeck + 1.05f, side * (HalfWidthAt(-2f) - 0.1f)), 0.045f, 0.045f, 4, Palette.HullWhite);
                Shapes.Prism(b, new Vector3(-10.0f, MainDeck + 0.55f, side * (HalfWidthAt(-10f) - 0.1f)),
                                new Vector3(-2.0f, MainDeck + 0.55f, side * (HalfWidthAt(-2f) - 0.1f)), 0.03f, 0.03f, 4, Palette.HullWhite);
            }

            // Bollards and a windlass on the foredeck.
            foreach (float x in new[] { -8.8f, -4.0f, 7.0f })
                for (int side = -1; side <= 1; side += 2)
                {
                    float y = SheerAt(x), z = side * (HalfWidthAt(x) - 0.55f);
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
            b.AddBoxFromTo(new Vector3(-3.5f, d, -2.7f), new Vector3(4.4f, 4.3f, 2.7f), Palette.HullWhite);
            // Its windows: a dark strip down each side, and doors.
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = -2.8f; x < 3.8f; x += 1.3f)
                    b.AddBoxFromTo(new Vector3(x, 2.9f, side * 2.7f - 0.04f), new Vector3(x + 0.8f, 3.6f, side * 2.7f + 0.04f), Palette.Glass);
                b.AddBoxFromTo(new Vector3(-3.3f, d, side * 2.7f - 0.05f), new Vector3(-2.6f, 3.5f, side * 2.7f + 0.05f), Palette.Grating);
                // A life ring on the wall.
                Ring(b, new Vector3(-1.6f, 2.5f, side * 2.76f), side, 0.38f, Palette.SafetyOrange);
            }
            // Aft wall door to the working deck.
            b.AddBoxFromTo(new Vector3(-3.55f, d, -0.5f), new Vector3(-3.45f, 3.6f, 0.5f), Palette.Grating);

            // Bridge on top: wider, with wraparound windows and wings.
            b.AddBoxFromTo(new Vector3(0.4f, 4.3f, -2.9f), new Vector3(4.6f, 6.5f, 2.9f), Palette.HullWhite);
            b.AddBoxFromTo(new Vector3(4.56f, 5.1f, -2.6f), new Vector3(4.66f, 6.15f, 2.6f), Palette.Glass);
            for (int side = -1; side <= 1; side += 2)
            {
                b.AddBoxFromTo(new Vector3(0.9f, 5.1f, side * 2.9f - 0.05f), new Vector3(4.3f, 6.15f, side * 2.9f + 0.05f), Palette.Glass);
                // Bridge wings.
                b.AddBoxFromTo(new Vector3(2.8f, 4.3f, side > 0 ? 2.9f : -3.7f), new Vector3(4.4f, 4.45f, side > 0 ? 3.7f : -2.9f), Palette.HullWhite);
                b.AddBoxFromTo(new Vector3(2.8f, 4.45f, side * 3.65f - 0.04f), new Vector3(4.4f, 5.4f, side * 3.65f + 0.04f), Palette.HullWhite);
            }
            // Roof with a sun visor over the front windows.
            b.AddBoxFromTo(new Vector3(0.2f, 6.5f, -3.1f), new Vector3(4.9f, 6.7f, 3.1f), Palette.DarkMetal);

            // Mast: radar, lights, antennas.
            Shapes.Prism(b, new Vector3(2.0f, 6.7f, 0f), new Vector3(2.0f, 10.4f, 0f), 0.16f, 0.1f, 6, Palette.HullWhite, capTop: true);
            b.AddBoxFromTo(new Vector3(1.9f, 8.3f, -1.1f), new Vector3(2.1f, 8.42f, 1.1f), Palette.HullWhite);
            b.AddBoxFromTo(new Vector3(1.3f, 9.1f, -0.12f), new Vector3(2.7f, 9.25f, 0.12f), Palette.DarkMetal);   // radar
            b.AddBoxFromTo(new Vector3(1.85f, 10.35f, -0.1f), new Vector3(2.15f, 10.6f, 0.1f), Palette.Lamp);
            for (int side = -1; side <= 1; side += 2)
            {
                b.AddBoxFromTo(new Vector3(1.9f, 8.42f, side * 1.0f - 0.08f), new Vector3(2.1f, 8.6f, side * 1.0f + 0.08f), side < 0 ? Palette.HullRed : Palette.ScreenGreen);
                Shapes.Prism(b, new Vector3(0.6f, 6.7f, side * 2.4f), new Vector3(0.6f, 9.6f, side * 2.4f), 0.03f, 0.015f, 3, Palette.DarkMetal);
            }
            // A searchlight on the bridge roof.
            Shapes.Prism(b, new Vector3(4.2f, 6.9f, 0f), new Vector3(4.6f, 6.9f, 0f), 0.22f, 0.22f, 8, Palette.DarkMetal, capTop: true);
            b.AddBoxFromTo(new Vector3(4.58f, 6.75f, -0.15f), new Vector3(4.64f, 7.05f, 0.15f), Palette.Lamp);

            // Funnel with the Company band.
            b.AddBoxFromTo(new Vector3(-2.7f, 4.3f, -0.8f), new Vector3(-0.9f, 6.6f, 0.8f), Palette.HullNavy);
            b.AddBoxFromTo(new Vector3(-2.75f, 5.9f, -0.85f), new Vector3(-0.85f, 6.3f, 0.85f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(-2.75f, 6.6f, -0.85f), new Vector3(-0.85f, 6.8f, 0.85f), Palette.BootTop);

            // Life raft canisters in cradles on the deckhouse roof.
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = -3.1f; x < -0.4f; x += 1.3f)
                {
                    b.AddBoxFromTo(new Vector3(x + 0.1f, 4.3f, side * 2.2f - 0.35f), new Vector3(x + 0.9f, 4.45f, side * 2.2f + 0.35f), Palette.DarkMetal);
                    Shapes.Prism(b, new Vector3(x, 4.75f, side * 2.2f), new Vector3(x + 1.0f, 4.75f, side * 2.2f), 0.32f, 0.32f, 8, Palette.HullWhite, capTop: true);
                    b.AddBoxFromTo(new Vector3(x + 0.45f, 4.42f, side * 2.2f - 0.34f), new Vector3(x + 0.55f, 5.08f, side * 2.2f + 0.34f), Palette.SafetyOrange);
                }
            }
            // Deck lights on the aft wall, looking over the working deck.
            for (int side = -1; side <= 1; side += 2)
                b.AddBoxFromTo(new Vector3(-3.62f, 4.0f, side * 1.8f - 0.2f), new Vector3(-3.5f, 4.2f, side * 1.8f + 0.2f), Palette.Lamp);
        }

        /// <summary>The working deck: a Company container, a rack of tanks, crates, hose reels.</summary>
        private static void BuildAftDeck(MeshBuilder b)
        {
            float d = MainDeck;
            // Container with ribbed sides.
            b.AddBoxFromTo(new Vector3(-8.4f, d, 0.4f), new Vector3(-4.9f, d + 2.4f, 2.7f), Palette.CompanyYellow);
            for (float x = -8.2f; x < -5f; x += 0.45f)
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = side < 0 ? 0.38f : 2.72f;
                    b.AddBoxFromTo(new Vector3(x, d + 0.1f, z - 0.03f), new Vector3(x + 0.12f, d + 2.3f, z + 0.03f), MeshBuilder.Shade(Palette.CompanyYellow, 0.8f));
                }
            b.AddBoxFromTo(new Vector3(-8.42f, d + 0.2f, 0.6f), new Vector3(-8.38f, d + 2.2f, 2.5f), Palette.Grating);

            // Rack of dive tanks along the port rail.
            b.AddBoxFromTo(new Vector3(-8.6f, d, -2.95f), new Vector3(-5.0f, d + 0.12f, -2.35f), Palette.DarkMetal);
            b.AddBoxFromTo(new Vector3(-8.6f, d + 1.05f, -2.95f), new Vector3(-5.0f, d + 1.15f, -2.85f), Palette.DarkMetal);
            for (float x = -8.3f; x < -5.1f; x += 0.42f)
            {
                Shapes.Prism(b, new Vector3(x, d + 0.12f, -2.62f), new Vector3(x, d + 1.15f, -2.62f), 0.17f, 0.17f, 6, Palette.CompanyYellow);
                Shapes.Prism(b, new Vector3(x, d + 1.15f, -2.62f), new Vector3(x, d + 1.35f, -2.62f), 0.1f, 0.05f, 5, Palette.DarkMetal, capTop: true);
            }

            // Crates and a hose reel by the deckhouse.
            b.AddBoxFromTo(new Vector3(-4.6f, d, -1.6f), new Vector3(-3.8f, d + 0.8f, -0.8f), Palette.Deck);
            b.AddBoxFromTo(new Vector3(-4.5f, d + 0.8f, -1.5f), new Vector3(-3.9f, d + 1.3f, -0.9f), MeshBuilder.Shade(Palette.Deck, 0.85f));
            Shapes.Prism(b, new Vector3(-4.4f, d + 0.6f, 0.7f), new Vector3(-4.4f, d + 0.6f, 1.6f), 0.55f, 0.55f, 8, Palette.SafetyOrange, capTop: true);
            Shapes.Prism(b, new Vector3(-4.4f, d + 0.6f, 0.65f), new Vector3(-4.4f, d + 0.6f, 0.7f), 0.62f, 0.62f, 8, Palette.DarkMetal, capTop: true);
        }

        // ---------- The stern: where divers work ----------

        /// <summary>The terminal screen (boat space), on the kiosk at the port side of the dive platform.</summary>
        public static readonly Vector3 TerminalLocal = new Vector3(-11.36f, 1.05f, -2.35f);
        /// <summary>The salvage hatch in the middle of the dive platform (boat space).</summary>
        public static readonly Vector3 HatchLocal = new Vector3(-10.9f, 0.4f, 0f);
        /// <summary>Where the winch basket hangs when it's home, and the A-frame sheave above it (boat space).</summary>
        public static readonly Vector3 BasketHomeLocal = new Vector3(-12.3f, -1.3f, 1.7f);
        public static readonly Vector3 WinchTipLocal = new Vector3(-12.3f, 6.15f, 1.7f);

        private static void BuildStern(MeshBuilder b)
        {
            // Dive platform: a grating just above the water across the whole transom.
            b.AddBoxFromTo(new Vector3(PlatformAftX, -0.05f, -3.0f), new Vector3(SternX, 0.18f, 3.0f), Palette.Grating);
            b.AddBoxFromTo(new Vector3(PlatformAftX - 0.05f, -0.06f, -3.05f), new Vector3(PlatformAftX + 0.1f, 0.22f, 3.05f), Palette.CompanyYellow);
            // Brackets under it.
            for (int side = -1; side <= 1; side += 2)
                b.AddBoxFromTo(new Vector3(PlatformAftX + 0.2f, -0.8f, side * 2.2f - 0.1f), new Vector3(SternX, -0.05f, side * 2.2f + 0.1f), Palette.DarkMetal);
            // Two ladders into the water.
            for (int l = -1; l <= 1; l += 2)
            {
                float z = l * 1.0f;
                for (int side = -1; side <= 1; side += 2)
                    b.AddBoxFromTo(new Vector3(PlatformAftX - 0.06f, -2.2f, z + side * 0.3f - 0.035f), new Vector3(PlatformAftX + 0.04f, 0.9f, z + side * 0.3f + 0.035f), Palette.CompanyYellow);
                for (float y = -2.0f; y < 0f; y += 0.42f)
                    b.AddBoxFromTo(new Vector3(PlatformAftX - 0.06f, y, z - 0.3f), new Vector3(PlatformAftX + 0.04f, y + 0.06f, z + 0.3f), Palette.CompanyYellow);
            }
            // Steps up from the platform to the deck.
            for (int i = 0; i < 4; i++)
                b.AddBoxFromTo(new Vector3(SternX + 0.0f - 0.0f, 0.18f + i * 0.35f, -0.5f), new Vector3(SternX + 0.35f + i * 0.3f, 0.53f + i * 0.35f, 0.5f), Palette.Grating);

            // The salvage hatch: a yellow-and-black frame with a chute.
            Vector3 h = HatchLocal;
            b.AddBoxFromTo(new Vector3(h.X - 0.55f, 0.18f, h.Z - 0.75f), new Vector3(h.X + 0.55f, 0.32f, h.Z + 0.75f), Palette.BootTop);
            for (int i = 0; i < 5; i++)
                b.AddBoxFromTo(new Vector3(h.X - 0.55f, 0.32f, h.Z - 0.75f + i * 0.32f), new Vector3(h.X + 0.55f, 0.34f, h.Z - 0.6f + i * 0.32f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(h.X - 0.35f, 0.34f, h.Z - 0.4f), new Vector3(h.X + 0.35f, 1.0f, h.Z + 0.4f), Palette.HullNavy);
            b.AddBoxFromTo(new Vector3(h.X - 0.4f, 1.0f, h.Z - 0.45f), new Vector3(h.X + 0.4f, 1.1f, h.Z + 0.45f), Palette.CompanyYellow);

            // The Company terminal kiosk: screen facing aft, over the water.
            Vector3 t = TerminalLocal;
            b.AddBoxFromTo(new Vector3(t.X + 0.05f, 0.18f, t.Z - 0.45f), new Vector3(t.X + 0.75f, 1.75f, t.Z + 0.45f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(t.X, 0.75f, t.Z - 0.35f), new Vector3(t.X + 0.06f, 1.35f, t.Z + 0.35f), Palette.ScreenGreen);
            b.AddBoxFromTo(new Vector3(t.X - 0.05f, 1.75f, t.Z - 0.6f), new Vector3(t.X + 0.85f, 1.85f, t.Z + 0.6f), Palette.DarkMetal);
            b.AddBoxFromTo(new Vector3(t.X + 0.3f, 1.85f, t.Z - 0.08f), new Vector3(t.X + 0.45f, 2.05f, t.Z + 0.08f), Palette.SafetyOrange);

            // The A-frame: two legs leaning out over the stern, a crossbeam, the sheave block.
            float topX = WinchTipLocal.X, topY = WinchTipLocal.Y + 0.25f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 foot = new Vector3(-9.6f, MainDeck, side * 2.75f), top = new Vector3(topX, topY, side * 2.75f);
                Shapes.Prism(b, foot, top, 0.2f, 0.16f, 4, Palette.CompanyYellow, capTop: true, twist: MathHelper.PiOver4);
                b.AddBoxFromTo(foot + new Vector3(-0.3f, 0f, -0.3f), foot + new Vector3(0.3f, 0.25f, 0.3f), Palette.DarkMetal);
                // Hydraulic ram.
                Shapes.Prism(b, new Vector3(-8.2f, MainDeck, side * 2.75f), Vector3.Lerp(foot, top, 0.45f), 0.09f, 0.07f, 5, Palette.Grating);
            }
            Shapes.Prism(b, new Vector3(topX, topY, -2.9f), new Vector3(topX, topY, 2.9f), 0.17f, 0.17f, 4, Palette.CompanyYellow, capTop: true, twist: MathHelper.PiOver4);
            b.AddBoxFromTo(new Vector3(topX - 0.18f, WinchTipLocal.Y - 0.1f, WinchTipLocal.Z - 0.12f), new Vector3(topX + 0.18f, topY, WinchTipLocal.Z + 0.12f), Palette.DarkMetal);
            // Winch drum on deck.
            Shapes.Prism(b, new Vector3(-8.9f, MainDeck + 0.45f, 0.9f), new Vector3(-8.9f, MainDeck + 0.45f, 2.3f), 0.4f, 0.4f, 8, Palette.DarkMetal, capTop: true);
            b.AddBoxFromTo(new Vector3(-9.2f, MainDeck, 0.8f), new Vector3(-8.6f, MainDeck + 0.3f, 2.4f), Palette.CompanyYellow);

            // Name board across the transom.
            b.AddBoxFromTo(new Vector3(SternX - 0.04f, 0.75f, -1.9f), new Vector3(SternX, 1.2f, 1.9f), Palette.HullWhite);
            for (int i = 0; i < 9; i++)
                b.AddBoxFromTo(new Vector3(SternX - 0.06f, 0.85f, -1.6f + i * 0.36f), new Vector3(SternX - 0.03f, 1.1f, -1.4f + i * 0.36f), Palette.HullNavy);
        }

        /// <summary>A life ring: eight short segments round a circle on a wall facing ±Z.</summary>
        private static void Ring(MeshBuilder b, Vector3 centre, int side, float radius, Color color)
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
            Vector3 bow = new Vector3(10.4f, 2.2f, 0f);
            Vector3 anchorWorld = Position + new Vector3(30f, 0f, 4f);
            anchorWorld.Y = seabed.HeightAt(anchorWorld.X, anchorWorld.Z);
            Vector3 anchor = anchorWorld - Position;
            // Slight catenary sag.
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
            // The anchor itself: a chunky rusted shape on the seabed.
            b.AddBoxFromTo(anchor + new Vector3(-0.2f, 0f, -0.2f), anchor + new Vector3(0.2f, 1.6f, 0.2f), Palette.Rust);
            b.AddBoxFromTo(anchor + new Vector3(-0.2f, 0f, -1.0f), anchor + new Vector3(0.2f, 0.35f, 1.0f), Palette.Rust);
            b.AddBoxFromTo(anchor + new Vector3(-0.15f, 1.45f, -0.5f), anchor + new Vector3(0.15f, 1.6f, 0.5f), Palette.Rust);
        }

        public void Dispose() => Mesh?.Dispose();
    }
}
