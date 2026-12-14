using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Rendering;
using DeepContract.Game.World;

namespace DeepContract.Game.Loot
{
    /// <summary>
    /// Builds one low-poly mesh per item kind, in item space: resting on y = 0, centred
    /// on x/z, longest side along x. Salvage is drawn at least 1.6× life size (and
    /// never under half a metre) so it can be seen and grabbed underwater.
    /// </summary>
    public static class ItemMeshes
    {
        /// <summary>Smallest size (m) a tool is drawn at.</summary>
        private const float MinVisibleSize = 0.26f;
        /// <summary>Salvage is drawn larger than life so it reads from a distance in murky water.</summary>
        private const float SalvageScale = 2.0f;
        /// <summary>Smallest size (m) a piece of salvage is drawn at.</summary>
        private const float MinSalvageSize = 0.7f;

        public static float DisplayScale(ItemDef def)
        {
            float max = MathF.Max(def.Size.X, MathF.Max(def.Size.Y, def.Size.Z));
            if (def.Category == ItemCategory.Salvage) return MathF.Max(SalvageScale, MinSalvageSize / max);
            return MathF.Max(1f, MinVisibleSize / max);
        }

        public static Mesh[] BuildAll(GraphicsDevice device)
        {
            var b = new MeshBuilder();
            var meshes = new Mesh[ItemCatalog.All.Length];
            for (int i = 0; i < meshes.Length; i++)
            {
                ItemDef def = ItemCatalog.All[i];
                b.Clear();
                var rng = new SeededRandom(1000 + i);
                float k = DisplayScale(def);
                Build(b, def, def.Size * k, ref rng);
                meshes[i] = b.Build(device);
            }
            return meshes;
        }

        /// <summary>The blinking Company salvage tag hovering over items: a small diamond.</summary>
        public static Mesh BuildTag(GraphicsDevice device)
        {
            var b = new MeshBuilder();
            Vector3 top = new Vector3(0f, 0.09f, 0f), bot = new Vector3(0f, -0.09f, 0f);
            Vector3[] ring = { new Vector3(0.06f, 0f, 0f), new Vector3(0f, 0f, 0.06f), new Vector3(-0.06f, 0f, 0f), new Vector3(0f, 0f, -0.06f) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = ring[i], c = ring[(i + 1) % 4];
                b.AddTriangle(top, c, a, Palette.CompanyYellow);
                b.AddTriangle(bot, a, c, Palette.CompanyYellow);
            }
            return b.Build(device);
        }

        /// <summary>A unit-length rope along +Y (scaled and rotated per frame for the winch cable).</summary>
        public static Mesh BuildCable(GraphicsDevice device)
        {
            var b = new MeshBuilder();
            Shapes.Prism(b, Vector3.Zero, Vector3.Up, 0.03f, 0.03f, 4, Palette.DarkMetal);
            return b.Build(device);
        }

        private static void Build(MeshBuilder b, ItemDef def, Vector3 s, ref SeededRandom rng)
        {
            Color c = def.Color, a = def.Accent;
            switch (def.Shape)
            {
                case ItemShape.Box:
                    b.AddBox(new Vector3(0f, s.Y * 0.5f, 0f), s, c);
                    // Straps / lid band.
                    b.AddBox(new Vector3(0f, s.Y * 0.5f, 0f), new Vector3(s.X * 0.18f, s.Y * 1.04f, s.Z * 1.04f), a);
                    break;

                case ItemShape.Flat:
                    b.AddBox(new Vector3(0f, s.Y * 0.5f, 0f), s, c);
                    b.AddBox(new Vector3(0f, s.Y * 1.0f, 0f), new Vector3(s.X * 0.8f, s.Y * 0.2f, s.Z * 0.7f), a);
                    break;

                case ItemShape.Bar:
                    // Trapezoid ingot.
                    b.AddBox(new Vector3(0f, s.Y * 0.35f, 0f), new Vector3(s.X, s.Y * 0.7f, s.Z), c);
                    b.AddBox(new Vector3(0f, s.Y * 0.85f, 0f), new Vector3(s.X * 0.82f, s.Y * 0.3f, s.Z * 0.75f), a);
                    break;

                case ItemShape.Barrel:
                    Shapes.Prism(b, Vector3.Zero, new Vector3(0f, s.Y, 0f), s.X * 0.45f, s.X * 0.45f, 8, c, capTop: true);
                    Shapes.Prism(b, new Vector3(0f, s.Y * 0.2f, 0f), new Vector3(0f, s.Y * 0.28f, 0f), s.X * 0.5f, s.X * 0.5f, 8, a);
                    Shapes.Prism(b, new Vector3(0f, s.Y * 0.72f, 0f), new Vector3(0f, s.Y * 0.8f, 0f), s.X * 0.5f, s.X * 0.5f, 8, a);
                    break;

                case ItemShape.Canister:
                    Shapes.Prism(b, Vector3.Zero, new Vector3(0f, s.Y * 0.8f, 0f), s.X * 0.5f, s.X * 0.5f, 7, c);
                    Shapes.Prism(b, new Vector3(0f, s.Y * 0.8f, 0f), new Vector3(0f, s.Y * 0.9f, 0f), s.X * 0.5f, s.X * 0.25f, 7, c);
                    Shapes.Prism(b, new Vector3(0f, s.Y * 0.9f, 0f), new Vector3(0f, s.Y, 0f), s.X * 0.18f, s.X * 0.18f, 5, a, capTop: true);
                    break;

                case ItemShape.Bell:
                    Shapes.Prism(b, Vector3.Zero, new Vector3(0f, s.Y * 0.12f, 0f), s.X * 0.5f, s.X * 0.46f, 9, c);
                    Shapes.Prism(b, new Vector3(0f, s.Y * 0.12f, 0f), new Vector3(0f, s.Y * 0.78f, 0f), s.X * 0.46f, s.X * 0.28f, 9, c, capTop: true);
                    Shapes.Prism(b, new Vector3(0f, s.Y * 0.78f, 0f), new Vector3(0f, s.Y, 0f), s.X * 0.08f, s.X * 0.08f, 4, a, capTop: true);
                    break;

                case ItemShape.Porthole:
                    // A ring of chunky segments around a glass disc, lying flat.
                    for (int i = 0; i < 8; i++)
                    {
                        float a0 = i * MathF.PI / 4f;
                        b.Transform = Matrix.CreateRotationY(a0);
                        b.AddBox(new Vector3(s.X * 0.4f, s.Y * 0.5f, 0f), new Vector3(s.X * 0.18f, s.Y, s.X * 0.36f), c);
                        b.Transform = Matrix.Identity;
                    }
                    Shapes.Prism(b, new Vector3(0f, s.Y * 0.2f, 0f), new Vector3(0f, s.Y * 0.6f, 0f), s.X * 0.33f, s.X * 0.33f, 8, a, capTop: true);
                    break;

                case ItemShape.Amphora:
                {
                    float r = s.X * 0.5f;
                    Shapes.Prism(b, Vector3.Zero, new Vector3(0f, s.Y * 0.15f, 0f), r * 0.35f, r * 0.8f, 8, c);
                    Shapes.Prism(b, new Vector3(0f, s.Y * 0.15f, 0f), new Vector3(0f, s.Y * 0.55f, 0f), r * 0.8f, r, 8, c);
                    Shapes.Prism(b, new Vector3(0f, s.Y * 0.55f, 0f), new Vector3(0f, s.Y * 0.8f, 0f), r, r * 0.35f, 8, c);
                    Shapes.Prism(b, new Vector3(0f, s.Y * 0.8f, 0f), new Vector3(0f, s.Y, 0f), r * 0.3f, r * 0.42f, 8, a, capTop: true);
                    b.AddBox(new Vector3(r * 0.55f, s.Y * 0.78f, 0f), new Vector3(r * 0.15f, s.Y * 0.2f, r * 0.12f), c);
                    b.AddBox(new Vector3(-r * 0.55f, s.Y * 0.78f, 0f), new Vector3(r * 0.15f, s.Y * 0.2f, r * 0.12f), c);
                    break;
                }

                case ItemShape.Bottle:
                    Shapes.Prism(b, Vector3.Zero, new Vector3(0f, s.Y * 0.65f, 0f), s.X * 0.5f, s.X * 0.5f, 7, c);
                    Shapes.Prism(b, new Vector3(0f, s.Y * 0.65f, 0f), new Vector3(0f, s.Y, 0f), s.X * 0.5f, s.X * 0.18f, 7, c, capTop: true);
                    Shapes.Prism(b, new Vector3(0f, s.Y * 0.15f, 0f), new Vector3(0f, s.Y * 0.5f, 0f), s.X * 0.36f, s.X * 0.36f, 5, a);
                    break;

                case ItemShape.Blob:
                    b.Transform = Matrix.CreateScale(s * 0.5f) * Matrix.CreateTranslation(0f, s.Y * 0.5f, 0f);
                    Shapes.Blob(b, ref rng, c, 0.12f, 0.08f);
                    b.Transform = Matrix.Identity;
                    break;

                case ItemShape.Idol:
                    b.AddBox(new Vector3(0f, s.Y * 0.08f, 0f), new Vector3(s.X * 1.1f, s.Y * 0.16f, s.Z * 1.1f), MeshBuilder.Shade(c, 0.8f));
                    b.AddBox(new Vector3(0f, s.Y * 0.45f, 0f), new Vector3(s.X * 0.8f, s.Y * 0.6f, s.Z * 0.7f), c);
                    b.AddBox(new Vector3(0f, s.Y * 0.88f, 0f), new Vector3(s.X, s.Y * 0.26f, s.Z * 0.9f), c);
                    b.AddBox(new Vector3(s.X * 0.2f, s.Y * 0.9f, s.Z * 0.46f), new Vector3(s.X * 0.16f, s.Y * 0.06f, 0.02f), a);
                    b.AddBox(new Vector3(-s.X * 0.2f, s.Y * 0.9f, s.Z * 0.46f), new Vector3(s.X * 0.16f, s.Y * 0.06f, 0.02f), a);
                    break;

                case ItemShape.Propeller:
                    Shapes.Prism(b, Vector3.Zero, new Vector3(0f, s.Y, 0f), s.X * 0.1f, s.X * 0.08f, 6, a, capTop: true);
                    for (int i = 0; i < 3; i++)
                    {
                        b.Transform = Matrix.CreateRotationX(0.35f) * Matrix.CreateTranslation(s.X * 0.27f, 0f, 0f)
                                    * Matrix.CreateRotationY(i * MathF.PI * 2f / 3f) * Matrix.CreateTranslation(0f, s.Y * 0.5f, 0f);
                        b.AddBox(Vector3.Zero, new Vector3(s.X * 0.42f, s.Y * 0.2f, s.X * 0.2f), c);
                        b.Transform = Matrix.Identity;
                    }
                    break;

                case ItemShape.Cage:
                {
                    // Wire cage: the 12 edges of a box plus a floor.
                    float t = MathF.Max(0.025f, s.X * 0.04f);
                    Vector3 h = s * 0.5f;
                    b.AddBox(new Vector3(0f, t * 0.5f, 0f), new Vector3(s.X, t, s.Z), MeshBuilder.Shade(c, 0.7f));
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i & 1) == 0 ? -h.X : h.X, z = (i & 2) == 0 ? -h.Z : h.Z;
                        b.AddBox(new Vector3(x, h.Y, z), new Vector3(t, s.Y, t), c);
                    }
                    for (int y = 0; y <= 1; y++)
                    {
                        float yy = y * s.Y;
                        b.AddBox(new Vector3(0f, yy, -h.Z), new Vector3(s.X, t, t), c);
                        b.AddBox(new Vector3(0f, yy, h.Z), new Vector3(s.X, t, t), c);
                        b.AddBox(new Vector3(-h.X, yy, 0f), new Vector3(t, t, s.Z), c);
                        b.AddBox(new Vector3(h.X, yy, 0f), new Vector3(t, t, s.Z), c);
                    }
                    // Mid bars and a float/buoy on top (the basket's yellow float, a trap's bait tag).
                    b.AddBox(new Vector3(0f, h.Y, -h.Z), new Vector3(s.X, t, t), c);
                    b.AddBox(new Vector3(0f, h.Y, h.Z), new Vector3(s.X, t, t), c);
                    b.AddBox(new Vector3(0f, s.Y + s.Y * 0.12f, 0f), new Vector3(s.X * 0.3f, s.Y * 0.2f, s.Z * 0.3f), a);
                    break;
                }

                case ItemShape.Scooter:
                    Shapes.Prism(b, new Vector3(-s.X * 0.4f, s.Y * 0.5f, 0f), new Vector3(s.X * 0.3f, s.Y * 0.5f, 0f), s.Y * 0.4f, s.Y * 0.45f, 8, c);
                    Shapes.Prism(b, new Vector3(s.X * 0.3f, s.Y * 0.5f, 0f), new Vector3(s.X * 0.5f, s.Y * 0.5f, 0f), s.Y * 0.45f, s.Y * 0.1f, 8, a, capTop: true);
                    Shapes.Prism(b, new Vector3(-s.X * 0.5f, s.Y * 0.5f, 0f), new Vector3(-s.X * 0.4f, s.Y * 0.5f, 0f), s.Y * 0.5f, s.Y * 0.5f, 8, a, capTop: true);
                    b.AddBox(new Vector3(s.X * 0.05f, s.Y * 0.95f, 0f), new Vector3(s.X * 0.08f, s.Y * 0.2f, s.Y * 1.1f), a);
                    break;

                case ItemShape.Sextant:
                    b.AddBox(new Vector3(0f, 0.02f, 0f), new Vector3(s.X, 0.04f, s.Z * 2f), MeshBuilder.Shade(a, 0.9f));
                    b.Transform = Matrix.CreateRotationZ(0.4f) * Matrix.CreateTranslation(0f, s.Y * 0.4f, 0f);
                    b.AddBox(Vector3.Zero, new Vector3(s.X, s.Y * 0.08f, s.Z * 0.4f), c);
                    b.Transform = Matrix.CreateRotationZ(-0.4f) * Matrix.CreateTranslation(0f, s.Y * 0.4f, 0f);
                    b.AddBox(Vector3.Zero, new Vector3(s.X, s.Y * 0.08f, s.Z * 0.4f), c);
                    b.Transform = Matrix.Identity;
                    Shapes.Prism(b, new Vector3(0f, s.Y * 0.4f, -s.Z * 0.3f), new Vector3(0f, s.Y * 0.4f, s.Z * 0.3f), s.X * 0.12f, s.X * 0.12f, 6, c, capTop: true);
                    break;

                case ItemShape.FlarePack:
                    // A bundle of red sticks with a yellow band.
                    for (int i = 0; i < 3; i++)
                    {
                        float z = (i - 1) * s.Z * 0.32f;
                        Shapes.Prism(b, new Vector3(-s.X * 0.5f, s.Y * 0.5f, z), new Vector3(s.X * 0.5f, s.Y * 0.5f, z), s.Z * 0.17f, s.Z * 0.17f, 6, c, capTop: true);
                    }
                    b.AddBox(new Vector3(0f, s.Y * 0.5f, 0f), new Vector3(s.X * 0.2f, s.Y * 1.05f, s.Z * 1.05f), a);
                    break;

                case ItemShape.Harpoon:
                    // Stock, barrel and a barbed bolt.
                    b.AddBox(new Vector3(-s.X * 0.32f, s.Y * 0.45f, 0f), new Vector3(s.X * 0.36f, s.Y * 0.6f, s.Z * 0.8f), a);
                    b.AddBox(new Vector3(-s.X * 0.22f, s.Y * 0.1f, 0f), new Vector3(s.X * 0.08f, s.Y * 0.3f, s.Z * 0.5f), a);
                    Shapes.Prism(b, new Vector3(-s.X * 0.15f, s.Y * 0.55f, 0f), new Vector3(s.X * 0.35f, s.Y * 0.55f, 0f), s.Y * 0.22f, s.Y * 0.22f, 6, c, capTop: true);
                    Shapes.Prism(b, new Vector3(s.X * 0.35f, s.Y * 0.55f, 0f), new Vector3(s.X * 0.5f, s.Y * 0.55f, 0f), s.Y * 0.08f, 0.005f, 4, Palette.DarkMetal);
                    break;

                case ItemShape.Sonar:
                    b.AddBox(new Vector3(0f, s.Y * 0.35f, 0f), new Vector3(s.X * 0.7f, s.Y * 0.7f, s.Z), c);
                    Shapes.Prism(b, new Vector3(s.X * 0.35f, s.Y * 0.45f, 0f), new Vector3(s.X * 0.5f, s.Y * 0.45f, 0f), s.Y * 0.2f, s.Y * 0.45f, 8, a, capTop: true);
                    b.AddBox(new Vector3(-s.X * 0.1f, s.Y * 0.8f, 0f), new Vector3(s.X * 0.3f, s.Y * 0.2f, s.Z * 0.3f), Palette.DarkMetal);
                    break;

                case ItemShape.Recorder:
                    b.AddBox(new Vector3(0f, s.Y * 0.5f, 0f), s, c);
                    b.AddBox(new Vector3(0f, s.Y * 0.5f, 0f), new Vector3(s.X * 1.02f, s.Y * 0.18f, s.Z * 1.02f), a);
                    Shapes.Prism(b, new Vector3(s.X * 0.5f, s.Y * 0.5f, 0f), new Vector3(s.X * 0.62f, s.Y * 0.5f, 0f), s.Y * 0.3f, s.Y * 0.3f, 6, a, capTop: true);
                    break;
            }
        }
    }
}
