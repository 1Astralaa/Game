using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Rendering;

namespace DeepContract.Game.World
{
    /// <summary>
    /// The Company dive boat: the hub between dives. Built from code in its own local
    /// space (bow towards +X, deck at y = 0.9), then bobbed on the waves each frame.
    /// </summary>
    public sealed class Boat : IDisposable
    {
        /// <summary>Local-space box the diver can't swim through.</summary>
        public static readonly BoundingBox LocalBounds = new BoundingBox(new Vector3(-6.4f, -1.5f, -2.35f), new Vector3(6.4f, 3.4f, 2.35f));

        public Mesh Mesh { get; private set; }
        public Matrix World { get; private set; } = Matrix.Identity;
        public Vector3 Position = WorldLayout.BoatPosition;

        private Matrix _inverse = Matrix.Identity;

        public void Build(GraphicsDevice device, MeshBuilder b, Seabed seabed)
        {
            b.Clear();
            BuildHull(b);
            BuildDeck(b);
            BuildAnchorLine(b, seabed);
            Mesh = b.Build(device);
            b.Clear();
        }

        /// <summary>Gentle bob and roll on the swell.</summary>
        public void Update(float time)
        {
            float heave = WaterSurface.HeightAt(Position.X, Position.Z, time) * 0.5f;
            World = Matrix.CreateRotationZ(MathF.Sin(time * 0.53f) * 0.025f)
                  * Matrix.CreateRotationX(MathF.Sin(time * 0.71f + 1f) * 0.035f)
                  * Matrix.CreateTranslation(Position + new Vector3(0f, heave, 0f));
            _inverse = Matrix.Invert(World);
        }

        /// <summary>Pushes a sphere out of the hull's bounding box (in the boat's frame).</summary>
        public bool Resolve(ref Vector3 position, float radius, ref Vector3 velocity)
        {
            Vector3 local = Vector3.Transform(position, _inverse);
            BoundingBox box = LocalBounds;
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

        // Hull cross-sections from stern (-X) to bow (+X): x, half-width at deck, keel depth.
        private static readonly Vector3[] Sections =
        {
            new Vector3(-6.0f, 2.05f, -1.05f),
            new Vector3(-3.0f, 2.25f, -1.4f),
            new Vector3(1.0f, 2.2f, -1.45f),
            new Vector3(3.8f, 1.65f, -1.25f),
            new Vector3(5.6f, 0.7f, -0.8f),
            new Vector3(6.35f, 0.05f, -0.2f),
        };

        private const float DeckY = 0.9f;
        private const float ChineY = -0.35f;

        private static void BuildHull(MeshBuilder b)
        {
            // Each section has 3 points per side: deck edge, chine, keel (centre).
            for (int s = 0; s < Sections.Length - 1; s++)
            {
                Vector3 a = Sections[s], c = Sections[s + 1];
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 aDeck = new Vector3(a.X, DeckY + (a.X > 4f ? 0.35f : 0f), side * a.Y);
                    Vector3 cDeck = new Vector3(c.X, DeckY + (c.X > 4f ? 0.35f : 0f), side * c.Y);
                    Vector3 aChine = new Vector3(a.X, ChineY, side * a.Y * 0.93f);
                    Vector3 cChine = new Vector3(c.X, ChineY, side * c.Y * 0.93f);
                    Vector3 aKeel = new Vector3(a.X, a.Z, 0f);
                    Vector3 cKeel = new Vector3(c.X, c.Z, 0f);

                    // Upper topsides (white, with a yellow stripe band) and lower hull (antifouling red).
                    Vector3 aMid = Vector3.Lerp(aChine, aDeck, 0.55f), cMid = Vector3.Lerp(cChine, cDeck, 0.55f);
                    Vector3 aStripe = Vector3.Lerp(aChine, aDeck, 0.75f), cStripe = Vector3.Lerp(cChine, cDeck, 0.75f);
                    Quad(b, aChine, cChine, cMid, aMid, side, Palette.HullWhite);
                    Quad(b, aMid, cMid, cStripe, aStripe, side, Palette.CompanyYellow);
                    Quad(b, aStripe, cStripe, cDeck, aDeck, side, Palette.HullWhite);
                    Quad(b, aKeel, cKeel, cChine, aChine, side, Palette.HullRed);
                }
            }

            // Transom (flat stern).
            Vector3 st = Sections[0];
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 deck = new Vector3(st.X, DeckY, side * st.Y);
                Vector3 chine = new Vector3(st.X, ChineY, side * st.Y * 0.93f);
                Vector3 keel = new Vector3(st.X, st.Z, 0f);
                Vector3 centreTop = new Vector3(st.X, DeckY, 0f);
                Vector3 centreChine = new Vector3(st.X, ChineY, 0f);
                Tri(b, centreTop, deck, chine, side, Vector3.UnitX * -1, Palette.HullWhite);
                Tri(b, centreTop, chine, centreChine, side, Vector3.UnitX * -1, Palette.HullWhite);
                Tri(b, centreChine, chine, keel, side, Vector3.UnitX * -1, Palette.HullRed);
            }
        }

        // Adds a quad and makes sure it faces away from the hull centreline.
        private static void Quad(MeshBuilder b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int side, Color c)
        {
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (n.Z * side < 0f) b.AddQuad(p0, p3, p2, p1, c);
            else b.AddQuad(p0, p1, p2, p3, c);
        }

        private static void Tri(MeshBuilder b, Vector3 p0, Vector3 p1, Vector3 p2, int side, Vector3 outward, Color c)
        {
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (Vector3.Dot(n, outward) < 0f) b.AddTriangle(p0, p2, p1, c);
            else b.AddTriangle(p0, p1, p2, c);
        }

        private static void BuildDeck(MeshBuilder b)
        {
            // Deck surface: a polygon over the sections (raised foredeck forward of x=4).
            for (int s = 0; s < Sections.Length - 1; s++)
            {
                Vector3 a = Sections[s], c = Sections[s + 1];
                float ya = DeckY + (a.X > 4f ? 0.35f : 0f), yc = DeckY + (c.X > 4f ? 0.35f : 0f);
                Vector3 aL = new Vector3(a.X, ya, -a.Y), aR = new Vector3(a.X, ya, a.Y);
                Vector3 cL = new Vector3(c.X, yc, -c.Y), cR = new Vector3(c.X, yc, c.Y);
                b.AddWorldTriangleUp(aL, cL, cR, Palette.Deck);
                b.AddWorldTriangleUp(aL, cR, aR, Palette.Deck);
            }

            // Cabin / wheelhouse.
            b.AddBoxFromTo(new Vector3(-2.6f, DeckY, -1.45f), new Vector3(1.2f, 2.9f, 1.45f), Palette.HullWhite);
            b.AddBoxFromTo(new Vector3(-2.8f, 2.9f, -1.6f), new Vector3(1.4f, 3.1f, 1.6f), Palette.DarkMetal);
            // Windows.
            b.AddBoxFromTo(new Vector3(-2.2f, 2.0f, -1.5f), new Vector3(0.8f, 2.6f, -1.43f), Palette.Glass);
            b.AddBoxFromTo(new Vector3(-2.2f, 2.0f, 1.43f), new Vector3(0.8f, 2.6f, 1.5f), Palette.Glass);
            b.AddBoxFromTo(new Vector3(1.18f, 2.0f, -1.1f), new Vector3(1.25f, 2.6f, 1.1f), Palette.Glass);
            // Mast and a little Company flag.
            b.AddBoxFromTo(new Vector3(-0.8f, 3.1f, -0.06f), new Vector3(-0.68f, 4.6f, 0.06f), Palette.DarkMetal);
            b.AddBoxFromTo(new Vector3(-1.5f, 4.15f, -0.02f), new Vector3(-0.8f, 4.55f, 0.02f), Palette.CompanyYellow);

            // The Company terminal (contract + shop), aft of the cabin.
            b.AddBoxFromTo(new Vector3(-3.6f, DeckY, -1.6f), new Vector3(-3.0f, 2.15f, -0.9f), Palette.CompanyYellow);
            b.AddBoxFromTo(new Vector3(-3.66f, 1.55f, -1.5f), new Vector3(-3.6f, 2.05f, -1.0f), Palette.ScreenGreen);

            // Stern winch crane.
            b.AddBoxFromTo(new Vector3(-5.3f, DeckY, 1.05f), new Vector3(-5.0f, 3.2f, 1.35f), Palette.CompanyYellow);
            Shapes.Prism(b, new Vector3(-5.15f, 3.1f, 1.2f), new Vector3(-7.3f, 3.0f, 1.2f), 0.12f, 0.08f, 4, Palette.CompanyYellow);
            Shapes.Prism(b, new Vector3(-7.25f, 2.95f, 1.2f), new Vector3(-7.25f, -2.5f, 1.2f), 0.02f, 0.02f, 3, Palette.DarkMetal);

            // Railings along both sides.
            for (int side = -1; side <= 1; side += 2)
            {
                for (float x = -5.8f; x <= 3.6f; x += 1.6f)
                {
                    float w = HalfWidthAt(x) - 0.08f;
                    b.AddBoxFromTo(new Vector3(x - 0.04f, DeckY, side * w - 0.04f), new Vector3(x + 0.04f, DeckY + 0.9f, side * w + 0.04f), Palette.DarkMetal);
                }
                Shapes.Prism(b, new Vector3(-5.8f, DeckY + 0.9f, side * (HalfWidthAt(-5.8f) - 0.08f)),
                                new Vector3(3.6f, DeckY + 0.9f, side * (HalfWidthAt(3.6f) - 0.08f)), 0.04f, 0.04f, 4, Palette.DarkMetal);
            }

            // Boarding ladder hanging off the stern.
            for (int side = -1; side <= 1; side += 2)
                b.AddBoxFromTo(new Vector3(-6.25f, -2.0f, side * 0.45f - 0.04f), new Vector3(-6.15f, DeckY + 0.8f, side * 0.45f + 0.04f), Palette.CompanyYellow);
            for (float y = -1.8f; y < DeckY + 0.6f; y += 0.42f)
                b.AddBoxFromTo(new Vector3(-6.26f, y, -0.45f), new Vector3(-6.14f, y + 0.06f, 0.45f), Palette.CompanyYellow);
        }

        private static float HalfWidthAt(float x)
        {
            for (int s = 0; s < Sections.Length - 1; s++)
            {
                if (x <= Sections[s + 1].X)
                {
                    float t = (x - Sections[s].X) / (Sections[s + 1].X - Sections[s].X);
                    return MathHelper.Lerp(Sections[s].Y, Sections[s + 1].Y, Math.Clamp(t, 0f, 1f));
                }
            }
            return Sections[^1].Y;
        }

        /// <summary>Yellow anchor line from the bow down to the seabed: a handy "way home" marker.</summary>
        private void BuildAnchorLine(MeshBuilder b, Seabed seabed)
        {
            Vector3 bow = new Vector3(6.1f, 0.6f, 0f);
            Vector3 anchorWorld = Position + new Vector3(20f, 0f, 3f);
            anchorWorld.Y = seabed.HeightAt(anchorWorld.X, anchorWorld.Z);
            Vector3 anchor = anchorWorld - Position;
            // Slight catenary sag.
            Vector3 prev = bow;
            const int segments = 10;
            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 p = Vector3.Lerp(bow, anchor, t);
                p.Y -= MathF.Sin(t * MathF.PI) * 2.5f;
                Shapes.Prism(b, prev, p, 0.05f, 0.05f, 3, Palette.Rope);
                prev = p;
            }
            // The anchor itself: a chunky rusted shape on the seabed.
            b.AddBoxFromTo(anchor + new Vector3(-0.15f, 0f, -0.15f), anchor + new Vector3(0.15f, 1.1f, 0.15f), Palette.Rust);
            b.AddBoxFromTo(anchor + new Vector3(-0.15f, 0f, -0.7f), anchor + new Vector3(0.15f, 0.25f, 0.7f), Palette.Rust);
        }

        public void Dispose() => Mesh?.Dispose();
    }
}
