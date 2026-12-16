using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Rendering;
using DeepContract.Game.World;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// Low-poly meshes for every creature part, in part space: +X forward, +Y up, +Z to
    /// the side (see <see cref="Creature.Basis"/>). Also the flare and noise-maker.
    /// </summary>
    public static class CreatureMeshes
    {
        private static readonly Color JawSkin = new Color(70, 64, 52);
        private static readonly Color JawBelly = new Color(110, 96, 74);
        private static readonly Color Tooth = new Color(226, 220, 196);
        private static readonly Color Gum = new Color(120, 30, 34);
        private static readonly Color Silver = new Color(170, 186, 196);
        private static readonly Color StranglerSkin = new Color(74, 40, 34);
        private static readonly Color StranglerLeaf = new Color(92, 70, 34);
        private static readonly Color CrawlerShell = new Color(150, 140, 150);
        private static readonly Color CrawlerDark = new Color(96, 88, 98);
        private static readonly Color LeviSkin = new Color(44, 52, 62);
        private static readonly Color LeviBelly = new Color(86, 92, 96);
        private static readonly Color EyeWhite = new Color(255, 255, 255);
        private static readonly Color Suit = new Color(52, 60, 70);
        private static readonly Color SuitDark = new Color(32, 36, 42);
        private static readonly Color Brass = new Color(176, 140, 70);
        private static readonly Color Visor = new Color(20, 34, 40);
        private static readonly Color TankYellow = new Color(220, 176, 40);
        private static readonly Color RaySand = new Color(150, 134, 102);
        private static readonly Color RayDark = new Color(104, 92, 70);
        private static readonly Color EelGlass = new Color(150, 192, 204);
        private static readonly Color EelCore = new Color(205, 230, 236);
        private static readonly Color BellSkin = new Color(196, 150, 220);
        private static readonly Color BellThread = new Color(150, 96, 176);
        private static readonly Color ClamShell = new Color(118, 110, 96);
        private static readonly Color ClamRib = new Color(86, 96, 84);
        private static readonly Color ClamFlesh = new Color(176, 92, 110);
        private static readonly Color WatcherSkin = new Color(206, 204, 196);
        private static readonly Color WatcherDark = new Color(150, 146, 140);

        public static Mesh[] BuildAll(GraphicsDevice device)
        {
            var parts = (CreaturePart[])Enum.GetValues(typeof(CreaturePart));
            var meshes = new Mesh[parts.Length];
            var b = new MeshBuilder();
            foreach (var part in parts)
            {
                b.Clear();
                b.Transform = Matrix.Identity;
                var rng = new SeededRandom(7000 + (int)part);
                Build(b, part, ref rng);
                b.Transform = Matrix.Identity;
                meshes[(int)part] = b.Build(device);
            }
            return meshes;
        }

        private static void Build(MeshBuilder b, CreaturePart part, ref SeededRandom rng)
        {
            switch (part)
            {
                case CreaturePart.JawBody:
                    Shapes.Prism(b, new Vector3(-0.95f, 0f, 0f), new Vector3(0.1f, 0.05f, 0f), 0.32f, 0.62f, 6, JawSkin);
                    Shapes.Prism(b, new Vector3(0.1f, 0.05f, 0f), new Vector3(0.5f, 0.05f, 0f), 0.62f, 0.6f, 6, JawSkin);
                    // Ragged dorsal spines.
                    for (int i = 0; i < 4; i++)
                    {
                        float x = -0.6f + i * 0.28f;
                        Shapes.Blade(b, new Vector3(x, 0.45f, 0f), Vector3.Normalize(new Vector3(-0.4f, 1f, 0f)), Vector3.UnitX, 0.4f, 0.16f, JawBelly, 0f, 0f);
                    }
                    break;

                case CreaturePart.JawTail:
                    Shapes.Prism(b, Vector3.Zero, new Vector3(-0.9f, 0f, 0f), 0.34f, 0.08f, 5, JawSkin);
                    Shapes.Blade(b, new Vector3(-0.8f, 0f, 0f), Vector3.Normalize(new Vector3(-0.6f, 1f, 0f)), Vector3.UnitX, 0.5f, 0.35f, JawBelly, 0f, 0f);
                    Shapes.Blade(b, new Vector3(-0.8f, 0f, 0f), Vector3.Normalize(new Vector3(-0.6f, -1f, 0f)), Vector3.UnitX, 0.45f, 0.3f, JawBelly, 0f, 0f);
                    break;

                case CreaturePart.JawHead:
                    // Upper jaw: a broad, flat wedge with a row of needle teeth.
                    b.Transform = Matrix.CreateScale(1f, 0.75f, 1.1f);
                    Shapes.Prism(b, new Vector3(-0.15f, 0.1f, 0f), new Vector3(1.0f, 0.05f, 0f), 0.62f, 0.3f, 6, JawSkin, capTop: true);
                    b.Transform = Matrix.Identity;
                    Teeth(b, 0.05f, 0.95f, -0.32f, -1f, 7, 0.42f, 0.2f);
                    break;

                case CreaturePart.JawLower:
                    b.AddBoxFromTo(new Vector3(0f, -0.5f, -0.45f), new Vector3(1.05f, -0.3f, 0.45f), JawBelly);
                    b.AddBoxFromTo(new Vector3(0.05f, -0.32f, -0.38f), new Vector3(0.95f, -0.28f, 0.38f), Gum);
                    Teeth(b, 0.1f, 0.95f, -0.3f, 1f, 6, 0.38f, 0.18f);
                    break;

                case CreaturePart.LureBulb:
                {
                    Color stalk = new Color(20, 20, 18);
                    Shapes.Prism(b, Vector3.Zero, new Vector3(0.25f, 0.6f, 0f), 0.04f, 0.03f, 4, stalk);
                    Shapes.Prism(b, new Vector3(0.25f, 0.6f, 0f), new Vector3(0.7f, 0.75f, 0f), 0.03f, 0.02f, 4, stalk);
                    b.Transform = Matrix.CreateScale(0.14f) * Matrix.CreateTranslation(0.76f, 0.7f, 0f);
                    Shapes.Blob(b, ref rng, new Color(200, 255, 245), 0.08f, 0.04f);
                    break;
                }

                case CreaturePart.ShiverFish:
                {
                    // A tiny silver diamond with a forked tail, visible from both sides.
                    Vector3 nose = new Vector3(0.14f, 0f, 0f), top = new Vector3(0f, 0.05f, 0f), bot = new Vector3(0f, -0.045f, 0f), tail = new Vector3(-0.1f, 0f, 0f);
                    Vector3 l = new Vector3(0f, 0f, 0.025f), r = new Vector3(0f, 0f, -0.025f);
                    b.AddTriangle(nose, top, l, Silver); b.AddTriangle(nose, l, bot, Silver);
                    b.AddTriangle(nose, r, top, Silver); b.AddTriangle(nose, bot, r, Silver);
                    b.AddTriangle(tail, l, top, Silver); b.AddTriangle(tail, bot, l, Silver);
                    b.AddTriangle(tail, top, r, Silver); b.AddTriangle(tail, r, bot, Silver);
                    Color fin = MeshBuilder.Shade(Silver, 0.7f);
                    b.AddDoubleQuad(tail, new Vector3(-0.19f, 0.06f, 0f), new Vector3(-0.16f, 0f, 0f), new Vector3(-0.19f, -0.06f, 0f), fin);
                    break;
                }

                case CreaturePart.StranglerBulb:
                    b.Transform = Matrix.CreateScale(0.55f, 0.7f, 0.55f);
                    Shapes.Blob(b, ref rng, StranglerSkin, 0.25f);
                    b.Transform = Matrix.Identity;
                    Shapes.Prism(b, new Vector3(0f, -1.8f, 0f), new Vector3(0f, -0.3f, 0f), 0.14f, 0.22f, 5, StranglerSkin);
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * 0.9f;
                        Vector3 dir = Vector3.Normalize(new Vector3(MathF.Cos(a) * 0.5f, 1f, MathF.Sin(a) * 0.5f));
                        Shapes.Blade(b, new Vector3(MathF.Cos(a) * 0.25f, 0.2f, MathF.Sin(a) * 0.25f), dir,
                            new Vector3(-MathF.Sin(a), 0f, MathF.Cos(a)), rng.Range(1.6f, 2.6f), 0.35f, StranglerLeaf, 0f, 0.6f);
                    }
                    break;

                case CreaturePart.StranglerTendril:
                    Shapes.Prism(b, Vector3.Zero, new Vector3(1f, 0f, 0f), 0.09f, 0.08f, 4, StranglerSkin);
                    Shapes.Blade(b, new Vector3(0.4f, 0f, 0f), Vector3.Normalize(new Vector3(0.5f, 1f, 0f)), Vector3.UnitZ, 0.35f, 0.14f, StranglerLeaf, 0f, 0f);
                    break;

                case CreaturePart.CrawlerBody:
                    b.Transform = Matrix.CreateScale(1f, 0.55f, 1f);
                    for (int i = 0; i < 6; i++)
                    {
                        float x0 = -0.6f + i * 0.19f;
                        float r = 0.3f + 0.08f * MathF.Sin(i / 5f * MathF.PI);
                        Shapes.Prism(b, new Vector3(x0, 0f, 0f), new Vector3(x0 + 0.21f, 0f, 0f), r * 0.92f, r, 7, i % 2 == 0 ? CrawlerShell : MeshBuilder.Shade(CrawlerShell, 0.85f));
                    }
                    b.Transform = Matrix.Identity;
                    Shapes.Prism(b, new Vector3(-0.6f, 0f, 0f), new Vector3(-0.85f, 0f, 0.12f), 0.05f, 0.01f, 3, CrawlerDark);
                    Shapes.Prism(b, new Vector3(-0.6f, 0f, 0f), new Vector3(-0.85f, 0f, -0.12f), 0.05f, 0.01f, 3, CrawlerDark);
                    break;

                case CreaturePart.CrawlerHead:
                    b.Transform = Matrix.CreateScale(1f, 0.6f, 1f);
                    Shapes.Prism(b, new Vector3(-0.08f, 0f, 0f), new Vector3(0.22f, -0.02f, 0f), 0.26f, 0.15f, 6, CrawlerShell, capTop: true);
                    b.Transform = Matrix.Identity;
                    Shapes.Prism(b, new Vector3(0.18f, 0.03f, 0.08f), new Vector3(0.65f, 0.2f, 0.35f), 0.02f, 0.008f, 3, CrawlerDark);
                    Shapes.Prism(b, new Vector3(0.18f, 0.03f, -0.08f), new Vector3(0.65f, 0.2f, -0.35f), 0.02f, 0.008f, 3, CrawlerDark);
                    // Mouthparts.
                    Shapes.Prism(b, new Vector3(0.2f, -0.07f, 0.05f), new Vector3(0.3f, -0.12f, 0.01f), 0.025f, 0.01f, 3, Gum);
                    Shapes.Prism(b, new Vector3(0.2f, -0.07f, -0.05f), new Vector3(0.3f, -0.12f, -0.01f), 0.025f, 0.01f, 3, Gum);
                    break;

                case CreaturePart.CrawlerLeg:
                    Shapes.Prism(b, Vector3.Zero, new Vector3(0f, 0.08f, 0.22f), 0.03f, 0.025f, 3, CrawlerDark);
                    Shapes.Prism(b, new Vector3(0f, 0.08f, 0.22f), new Vector3(0.03f, -0.32f, 0.38f), 0.025f, 0.01f, 3, CrawlerDark);
                    break;

                // ---- Another diver, lying along +X (swimming), the head at the origin ----
                case CreaturePart.DiverBody:
                    b.Transform = Matrix.CreateScale(0.21f, 0.2f, 0.2f);
                    Shapes.Blob(b, ref rng, Brass, 0.04f, 0.04f);
                    b.Transform = Matrix.CreateScale(0.06f, 0.13f, 0.15f) * Matrix.CreateTranslation(0.17f, 0.01f, 0f);
                    Shapes.Blob(b, ref rng, Visor, 0.02f, 0.02f);
                    b.Transform = Matrix.Identity;
                    Shapes.Prism(b, new Vector3(-0.16f, -0.1f, 0f), new Vector3(-0.85f, -0.12f, 0f), 0.2f, 0.16f, 6, Suit);
                    Shapes.Prism(b, new Vector3(-0.22f, 0.11f, 0f), new Vector3(-0.8f, 0.09f, 0f), 0.1f, 0.1f, 6, TankYellow, capTop: true);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Shapes.Prism(b, new Vector3(-0.82f, -0.12f, side * 0.09f), new Vector3(-1.5f, -0.14f, side * 0.11f), 0.08f, 0.06f, 5, SuitDark);
                        Shapes.Prism(b, new Vector3(-0.28f, -0.1f, side * 0.2f), new Vector3(0.2f, -0.24f, side * 0.17f), 0.06f, 0.05f, 5, Suit);
                    }
                    break;

                case CreaturePart.DiverStand:
                    // Local +X is up, -Y is the way they face, origin at the head (0.3 m below the eyes).
                    // The feet are at x = -1.32, so with the head at eye height - 0.3 they're on the deck.
                    b.Transform = Matrix.CreateScale(0.2f, 0.2f, 0.19f);
                    Shapes.Blob(b, ref rng, Brass, 0.04f, 0.04f);
                    b.Transform = Matrix.CreateScale(0.12f, 0.06f, 0.14f) * Matrix.CreateTranslation(0.02f, -0.16f, 0f);
                    Shapes.Blob(b, ref rng, Visor, 0.02f, 0.02f);
                    b.Transform = Matrix.Identity;
                    Shapes.Prism(b, new Vector3(-0.16f, 0f, 0f), new Vector3(-0.78f, 0f, 0f), 0.2f, 0.17f, 6, Suit);
                    Shapes.Prism(b, new Vector3(-0.2f, 0.2f, 0f), new Vector3(-0.7f, 0.2f, 0f), 0.1f, 0.1f, 6, TankYellow, capTop: true);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // Legs down to the deck, arms hanging by the sides.
                        Shapes.Prism(b, new Vector3(-0.76f, 0f, side * 0.09f), new Vector3(-1.3f, 0.01f, side * 0.1f), 0.08f, 0.065f, 5, SuitDark);
                        Shapes.Prism(b, new Vector3(-0.24f, 0f, side * 0.24f), new Vector3(-0.8f, -0.04f, side * 0.27f), 0.06f, 0.05f, 5, Suit);
                        // Fins worn on the feet, flat on the deck, toes forward.
                        Shapes.Blade(b, new Vector3(-1.3f, 0.06f, side * 0.1f), -Vector3.UnitY, Vector3.UnitZ, 0.42f, 0.18f, new Color(30, 30, 34), 0f, 0f);
                    }
                    break;

                case CreaturePart.DiverFin:
                    Shapes.Blade(b, Vector3.Zero, -Vector3.UnitX, Vector3.UnitZ, 0.45f, 0.2f, new Color(30, 30, 34), 0f, 0f);
                    break;

                case CreaturePart.DiverStripe:
                    Shapes.Prism(b, new Vector3(-0.42f, -0.105f, 0f), new Vector3(-0.54f, -0.11f, 0f), 0.212f, 0.205f, 6, new Color(200, 200, 200));
                    break;

                case CreaturePart.DiverLamp:
                    b.Transform = Matrix.CreateScale(0.055f) * Matrix.CreateTranslation(0.13f, 0.17f, 0f);
                    Shapes.Blob(b, ref rng, new Color(235, 230, 200), 0.05f, 0.02f);
                    break;

                case CreaturePart.Eye:
                    b.Transform = Matrix.CreateScale(0.08f);
                    Shapes.Blob(b, ref rng, EyeWhite, 0.05f, 0.02f);
                    break;

                case CreaturePart.LeviHead:
                    b.Transform = Matrix.CreateScale(1f, 0.8f, 1f);
                    Shapes.Prism(b, new Vector3(-1.3f, 0f, 0f), new Vector3(0.6f, 0.1f, 0f), 1.35f, 1.15f, 7, LeviSkin);
                    Shapes.Prism(b, new Vector3(0.6f, 0.1f, 0f), new Vector3(2.4f, 0.0f, 0f), 1.15f, 0.45f, 7, LeviSkin, capTop: true);
                    b.Transform = Matrix.Identity;
                    Teeth(b, 0.2f, 2.2f, -0.55f, -1f, 9, 0.85f, 0.45f);
                    // Bony brow ridges over the tiny eyes.
                    Shapes.Prism(b, new Vector3(0.3f, 0.8f, 0.85f), new Vector3(1.5f, 0.6f, 0.7f), 0.18f, 0.08f, 4, LeviBelly);
                    Shapes.Prism(b, new Vector3(0.3f, 0.8f, -0.85f), new Vector3(1.5f, 0.6f, -0.7f), 0.18f, 0.08f, 4, LeviBelly);
                    break;

                case CreaturePart.LeviJaw:
                    b.Transform = Matrix.CreateScale(1f, 0.5f, 1f);
                    Shapes.Prism(b, new Vector3(-0.4f, -0.3f, 0f), new Vector3(2.9f, -0.2f, 0f), 1.0f, 0.4f, 6, LeviBelly, capTop: true);
                    b.Transform = Matrix.Identity;
                    Teeth(b, 0.4f, 2.6f, 0.05f, 1f, 8, 0.75f, 0.4f);
                    break;

                case CreaturePart.LeviSegment:
                    Shapes.Prism(b, new Vector3(-0.3f, 0f, 0f), new Vector3(1.0f, 0f, 0f), 1.15f, 1.3f, 7, LeviSkin);
                    Shapes.Prism(b, new Vector3(1.0f, 0f, 0f), new Vector3(2.0f, 0f, 0f), 1.3f, 1.2f, 7, MeshBuilder.Shade(LeviSkin, 0.85f));
                    // Pale belly plates.
                    b.AddBoxFromTo(new Vector3(-0.1f, -1.25f, -0.55f), new Vector3(1.7f, -1.0f, 0.55f), LeviBelly);
                    break;

                case CreaturePart.LeviFin:
                    Shapes.Blade(b, new Vector3(0.8f, 1.1f, 0f), Vector3.Normalize(new Vector3(-0.7f, 1f, 0f)), Vector3.UnitX, 1.6f, 1.3f, LeviBelly, 0f, 0f);
                    Shapes.Blade(b, new Vector3(0.8f, -0.4f, 1.1f), Vector3.Normalize(new Vector3(-0.8f, -0.2f, 1f)), Vector3.UnitX, 1.8f, 0.9f, LeviSkin, 0f, 0f);
                    Shapes.Blade(b, new Vector3(0.8f, -0.4f, -1.1f), Vector3.Normalize(new Vector3(-0.8f, -0.2f, -1f)), Vector3.UnitX, 1.8f, 0.9f, LeviSkin, 0f, 0f);
                    break;

                case CreaturePart.RayBody:
                    // A low, flat body with a whip of a tail ending in a barb.
                    b.Transform = Matrix.CreateScale(0.55f, 0.11f, 0.32f);
                    Shapes.Blob(b, ref rng, RaySand, 0.08f, 0.2f);
                    b.Transform = Matrix.Identity;
                    Shapes.Prism(b, new Vector3(-0.45f, 0f, 0f), new Vector3(-1.7f, 0.03f, 0f), 0.05f, 0.012f, 4, RayDark);
                    Shapes.Blade(b, new Vector3(-1.2f, 0.02f, 0f), Vector3.Normalize(new Vector3(-0.5f, 1f, 0f)), Vector3.UnitX, 0.18f, 0.06f, RayDark, 0f, 0f);
                    break;

                case CreaturePart.RayWing:
                {
                    // One wing (+Z side); drawn mirrored for the other. Speckled like the sand.
                    Vector3 root0 = new Vector3(0.45f, 0f, 0.12f), root1 = new Vector3(-0.42f, 0f, 0.14f);
                    Vector3 tip = new Vector3(-0.08f, -0.02f, 0.98f), mid = new Vector3(0.1f, 0.03f, 0.5f);
                    b.AddTriangle(root0, mid, root1, RaySand); b.AddTriangle(root0, root1, mid, RaySand);
                    b.AddTriangle(mid, tip, root1, RayDark); b.AddTriangle(mid, root1, tip, RayDark);
                    b.AddTriangle(root0, tip, mid, MeshBuilder.Shade(RaySand, 0.9f)); b.AddTriangle(root0, mid, tip, MeshBuilder.Shade(RaySand, 0.9f));
                    break;
                }

                case CreaturePart.EelHead:
                    Shapes.Prism(b, new Vector3(-0.25f, 0f, 0f), new Vector3(0.38f, -0.02f, 0f), 0.13f, 0.05f, 6, EelGlass, capTop: true);
                    // A thin glowing core and a needle-toothed underbite.
                    Shapes.Prism(b, new Vector3(-0.25f, 0.02f, 0f), new Vector3(0.2f, 0.02f, 0f), 0.04f, 0.03f, 4, EelCore);
                    Teeth(b, 0.05f, 0.33f, -0.05f, 1f, 3, 0.06f, 0.07f);
                    break;

                case CreaturePart.EelSegment:
                    Shapes.Prism(b, Vector3.Zero, new Vector3(0.36f, 0f, 0f), 0.11f, 0.12f, 6, EelGlass);
                    Shapes.Prism(b, new Vector3(0f, 0.01f, 0f), new Vector3(0.36f, 0.01f, 0f), 0.035f, 0.035f, 4, EelCore);
                    Shapes.Blade(b, new Vector3(0.05f, 0.1f, 0f), Vector3.Normalize(new Vector3(0.3f, 1f, 0f)), Vector3.UnitX, 0.14f, 0.3f, EelGlass, 0f, 0f);
                    break;

                case CreaturePart.BellCap:
                    // A soft dome with a frilled rim.
                    Shapes.Prism(b, new Vector3(0f, -0.08f, 0f), new Vector3(0f, 0.22f, 0f), 0.55f, 0.42f, 8, BellSkin);
                    Shapes.Prism(b, new Vector3(0f, 0.22f, 0f), new Vector3(0f, 0.42f, 0f), 0.42f, 0.12f, 8, BellSkin, capTop: true);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * MathF.PI / 4f;
                        Vector3 rim = new Vector3(MathF.Cos(a) * 0.52f, -0.08f, MathF.Sin(a) * 0.52f);
                        Shapes.Blade(b, rim, Vector3.Normalize(new Vector3(MathF.Cos(a) * 0.3f, -1f, MathF.Sin(a) * 0.3f)),
                            new Vector3(-MathF.Sin(a), 0f, MathF.Cos(a)), 0.22f, 0.2f, MeshBuilder.Shade(BellSkin, 0.85f), 0f, 0f);
                    }
                    break;

                case CreaturePart.BellThread:
                    // A thin, wavy thread: three short bends.
                    Shapes.Prism(b, Vector3.Zero, new Vector3(0.08f, -0.5f, 0f), 0.022f, 0.018f, 3, BellThread);
                    Shapes.Prism(b, new Vector3(0.08f, -0.5f, 0f), new Vector3(-0.05f, -1.0f, 0.04f), 0.018f, 0.012f, 3, BellThread);
                    Shapes.Prism(b, new Vector3(-0.05f, -1.0f, 0.04f), new Vector3(0.04f, -1.45f, -0.03f), 0.012f, 0.005f, 3, BellThread);
                    break;

                case CreaturePart.ClamShell:
                    // One half of the shell (the top; drawn mirrored for the bottom), ribbed, with a
                    // frilly pink mantle along the lip.
                    b.Transform = Matrix.CreateScale(0.62f, 0.2f, 0.5f) * Matrix.CreateTranslation(0f, 0.08f, 0f);
                    Shapes.Blob(b, ref rng, ClamShell, 0.06f, 0.12f);
                    b.Transform = Matrix.Identity;
                    for (int i = -3; i <= 3; i++)
                    {
                        float a = i * 0.32f;
                        Vector3 tip = new Vector3(MathF.Cos(a) * 0.62f, 0.12f, MathF.Sin(a) * 0.5f);
                        Shapes.Prism(b, new Vector3(-0.5f, 0.2f, 0f), tip, 0.035f, 0.02f, 4, ClamRib);
                    }
                    for (int i = -4; i <= 4; i++)
                    {
                        float a = i * 0.24f;
                        Vector3 at = new Vector3(MathF.Cos(a) * 0.58f, 0.02f, MathF.Sin(a) * 0.47f);
                        b.AddBox(at, new Vector3(0.06f, 0.03f, 0.08f), ClamFlesh);
                    }
                    break;

                case CreaturePart.ClamLure:
                    // The fake treasure: a fleshy knob that glints gold.
                    b.Transform = Matrix.CreateScale(0.13f, 0.1f, 0.13f);
                    Shapes.Blob(b, ref rng, new Color(236, 190, 70), 0.1f, 0.05f);
                    b.Transform = Matrix.Identity;
                    Shapes.Prism(b, new Vector3(0f, -0.12f, 0f), new Vector3(0f, -0.02f, 0f), 0.05f, 0.04f, 5, ClamFlesh);
                    break;

                case CreaturePart.WatcherBody:
                    // Standing in the water: +Y up, origin at the hips. Thin torso, long trailing legs.
                    Shapes.Prism(b, new Vector3(0f, 0f, 0f), new Vector3(0.02f, 0.9f, 0f), 0.13f, 0.17f, 6, WatcherSkin);
                    Shapes.Prism(b, new Vector3(0.02f, 0.9f, 0f), new Vector3(0.04f, 1.0f, 0f), 0.06f, 0.05f, 5, WatcherDark);
                    for (int i = 0; i < 4; i++)
                    {
                        float y = 0.3f + i * 0.14f;
                        Shapes.Prism(b, new Vector3(0.1f, y, -0.14f), new Vector3(0.12f, y + 0.02f, 0.14f), 0.018f, 0.018f, 3, WatcherDark);
                    }
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Shapes.Prism(b, new Vector3(0f, 0.02f, side * 0.07f), new Vector3(-0.08f, -0.7f, side * 0.1f), 0.06f, 0.045f, 5, WatcherSkin);
                        Shapes.Prism(b, new Vector3(-0.08f, -0.7f, side * 0.1f), new Vector3(-0.3f, -1.35f, side * 0.08f), 0.045f, 0.01f, 5, WatcherDark);
                    }
                    break;

                case CreaturePart.WatcherFace:
                    // A smooth, pale, eyeless-looking head: two dark hollows where eyes should be.
                    b.Transform = Matrix.CreateScale(0.13f, 0.17f, 0.12f);
                    Shapes.Blob(b, ref rng, WatcherSkin, 0.04f, 0.03f);
                    b.Transform = Matrix.Identity;
                    for (int side = -1; side <= 1; side += 2)
                        b.AddBox(new Vector3(0.115f, 0.03f, side * 0.05f), new Vector3(0.025f, 0.05f, 0.035f), new Color(10, 10, 12));
                    b.AddBox(new Vector3(0.115f, -0.08f, 0f), new Vector3(0.02f, 0.012f, 0.06f), new Color(30, 20, 22));
                    break;

                case CreaturePart.WatcherLimb:
                    // An arm far too long, hanging from the shoulder (origin) with spidery fingers.
                    Shapes.Prism(b, Vector3.Zero, new Vector3(0.04f, -0.75f, 0f), 0.045f, 0.035f, 5, WatcherSkin);
                    Shapes.Prism(b, new Vector3(0.04f, -0.75f, 0f), new Vector3(0.16f, -1.45f, 0f), 0.035f, 0.025f, 5, WatcherSkin);
                    for (int f = -1; f <= 1; f++)
                        Shapes.Prism(b, new Vector3(0.16f, -1.45f, 0f), new Vector3(0.24f, -1.75f, f * 0.05f), 0.012f, 0.004f, 3, WatcherDark);
                    break;

                case CreaturePart.LeviTail:
                    Shapes.Prism(b, Vector3.Zero, new Vector3(-2.2f, 0f, 0f), 0.6f, 0.15f, 6, LeviSkin);
                    Shapes.Blade(b, new Vector3(-2f, 0f, 0f), Vector3.Normalize(new Vector3(-0.6f, 1f, 0f)), Vector3.UnitX, 3f, 1.6f, LeviBelly, 0f, 0f);
                    Shapes.Blade(b, new Vector3(-2f, 0f, 0f), Vector3.Normalize(new Vector3(-0.6f, -1f, 0f)), Vector3.UnitX, 3f, 1.6f, LeviBelly, 0f, 0f);
                    break;
            }
        }

        /// <summary>Two rows of teeth along x pointing up (dir 1) or down (dir -1).</summary>
        private static void Teeth(MeshBuilder b, float x0, float x1, float y, float dir, int count, float halfWidth, float length)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < count; i++)
                {
                    float t = count == 1 ? 0f : i / (float)(count - 1);
                    float x = MathHelper.Lerp(x0, x1, t);
                    float z = side * halfWidth * (1f - t * 0.55f);
                    float len = length * (0.6f + 0.4f * MathF.Sin(i * 2.3f) * MathF.Sin(i * 2.3f));
                    Vector3 basePos = new Vector3(x, y, z);
                    Shapes.Blade(b, basePos, new Vector3(0f, dir, 0f), Vector3.UnitX, len, len * 0.45f, Tooth, 0f, 0f);
                }
            }
        }

        /// <summary>A hand flare: a red stick with a white-hot tip (drawn emissive).</summary>
        public static Mesh BuildFlare(GraphicsDevice device)
        {
            var b = new MeshBuilder();
            Shapes.Prism(b, new Vector3(0f, -0.12f, 0f), new Vector3(0f, 0.1f, 0f), 0.025f, 0.025f, 5, new Color(200, 40, 30), capTop: true);
            b.Transform = Matrix.CreateScale(0.045f) * Matrix.CreateTranslation(0f, 0.13f, 0f);
            var rng = new SeededRandom(91);
            Shapes.Blob(b, ref rng, new Color(255, 230, 220), 0.1f, 0.02f);
            return b.Build(device);
        }

        /// <summary>A noise-maker: a yellow Company canister with a clapper.</summary>
        public static Mesh BuildNoiseMaker(GraphicsDevice device)
        {
            var b = new MeshBuilder();
            Shapes.Prism(b, Vector3.Zero, new Vector3(0f, 0.22f, 0f), 0.07f, 0.07f, 6, Palette.CompanyYellow, capTop: true);
            b.AddBoxFromTo(new Vector3(-0.02f, 0.22f, -0.02f), new Vector3(0.02f, 0.3f, 0.02f), Palette.DarkMetal);
            b.AddBoxFromTo(new Vector3(-0.075f, 0.08f, -0.075f), new Vector3(0.075f, 0.1f, 0.075f), Palette.DarkMetal);
            return b.Build(device);
        }
    }
}
