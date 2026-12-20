using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Rendering.Shaders;
using DeepContract.Game.World;

namespace DeepContract.Game.Rendering
{
    /// <summary>
    /// Draws <see cref="AmbientLife"/>: every fish, turtle, dolphin and bird is a small low-poly
    /// template transformed on the CPU into one dynamic buffer, so the whole lot is a single
    /// draw call. Also draws the islands on the horizon (see <see cref="BuildIslands"/>).
    /// </summary>
    public sealed class AmbientRenderer : IDisposable
    {
        private const int Capacity = 30000;

        private readonly GraphicsDevice _device;
        private readonly DynamicVertexBuffer _buffer;
        private readonly VertexPositionNormalColor[] _verts = new VertexPositionNormalColor[Capacity];
        private int _count;

        private readonly VertexPositionNormalColor[][] _fish = new VertexPositionNormalColor[AmbientLife.FishKinds][];
        private readonly VertexPositionNormalColor[] _turtleShell, _turtleFlipper, _dolphin, _gullBody, _gullWing;
        private Mesh _islands;
        private int _islandSeed = int.MinValue;

        public AmbientRenderer(GraphicsDevice device)
        {
            _device = device;
            _buffer = new DynamicVertexBuffer(device, VertexPositionNormalColor.VertexDeclaration, Capacity, BufferUsage.WriteOnly);
            var b = new MeshBuilder();

            // Fish: sardines, yellow grunts, blue tangs and little orange anthias.
            _fish[0] = Fish(b, 0.24f, 0.045f, 0.028f, new Color(70, 96, 120), new Color(205, 218, 226), new Color(150, 170, 185));
            _fish[1] = Fish(b, 0.36f, 0.095f, 0.045f, new Color(196, 166, 50), new Color(244, 230, 160), new Color(220, 190, 70));
            _fish[2] = Fish(b, 0.32f, 0.12f, 0.032f, new Color(38, 78, 176), new Color(70, 120, 210), new Color(240, 204, 50));
            _fish[3] = Fish(b, 0.18f, 0.055f, 0.026f, new Color(232, 104, 70), new Color(250, 178, 140), new Color(245, 150, 100));

            // Sea turtle: a domed shell with a pale underside, and a head.
            b.Clear();
            Color shell = new Color(92, 98, 58), shellEdge = new Color(120, 110, 68), belly = new Color(206, 192, 140), skin = new Color(118, 128, 96);
            const int seg = 10;
            Vector3 top = new Vector3(-0.05f, 0.27f, 0f), bottom = new Vector3(0f, -0.06f, 0f);
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * MathHelper.TwoPi / seg, a1 = (i + 1) * MathHelper.TwoPi / seg;
                Vector3 r0 = new Vector3(MathF.Cos(a0) * 0.58f, 0.04f, MathF.Sin(a0) * 0.42f);
                Vector3 r1 = new Vector3(MathF.Cos(a1) * 0.58f, 0.04f, MathF.Sin(a1) * 0.42f);
                Vector3 m0 = Vector3.Lerp(r0, top, 0.45f) + new Vector3(0f, 0.05f, 0f), m1 = Vector3.Lerp(r1, top, 0.45f) + new Vector3(0f, 0.05f, 0f);
                b.AddTriangle(r0, m1, r1, shellEdge);
                b.AddTriangle(r0, m0, m1, shellEdge);
                b.AddTriangle(m0, top, m1, i % 2 == 0 ? shell : MeshBuilder.Shade(shell, 1.15f));
                b.AddTriangle(r0, r1, bottom, belly);
            }
            Shapes.Prism(b, new Vector3(0.5f, 0.03f, 0f), new Vector3(0.8f, 0.06f, 0f), 0.1f, 0.075f, 6, skin, capTop: true);
            b.AddBox(new Vector3(0.78f, 0.1f, 0.05f), new Vector3(0.03f, 0.03f, 0.02f), new Color(20, 20, 20));
            b.AddBox(new Vector3(0.78f, 0.1f, -0.05f), new Vector3(0.03f, 0.03f, 0.02f), new Color(20, 20, 20));
            _turtleShell = b.ToTriangleList();
            b.Clear();
            DoubleTri(b, new Vector3(0.08f, 0f, 0f), new Vector3(-0.08f, 0f, 0f), new Vector3(-0.12f, 0f, 0.5f), skin);
            DoubleTri(b, new Vector3(0.08f, 0f, 0f), new Vector3(-0.12f, 0f, 0.5f), new Vector3(0.06f, 0f, 0.42f), MeshBuilder.Shade(skin, 0.9f));
            _turtleFlipper = b.ToTriangleList();

            // Dolphin: grey, paler underneath, a dorsal fin, flukes and flippers.
            b.Clear();
            Color grey = new Color(104, 116, 132), pale = new Color(186, 192, 200);
            Shapes.Prism(b, new Vector3(-1.15f, 0.02f, 0f), new Vector3(-0.6f, 0.02f, 0f), 0.06f, 0.18f, 7, grey);
            Shapes.Prism(b, new Vector3(-0.6f, 0.02f, 0f), new Vector3(0.15f, 0f, 0f), 0.18f, 0.27f, 7, grey);
            Shapes.Prism(b, new Vector3(0.15f, 0f, 0f), new Vector3(0.75f, -0.02f, 0f), 0.27f, 0.17f, 7, grey);
            Shapes.Prism(b, new Vector3(0.75f, -0.02f, 0f), new Vector3(1.08f, -0.06f, 0f), 0.11f, 0.04f, 6, pale, capTop: true);
            b.AddBox(new Vector3(0.1f, -0.17f, 0f), new Vector3(0.9f, 0.1f, 0.34f), pale);
            DoubleTri(b, new Vector3(0.05f, 0.24f, 0f), new Vector3(-0.35f, 0.18f, 0f), new Vector3(-0.3f, 0.55f, 0f), grey);
            DoubleTri(b, new Vector3(-1.1f, 0.02f, 0f), new Vector3(-1.42f, 0.02f, 0.38f), new Vector3(-1.25f, 0.02f, 0f), grey);
            DoubleTri(b, new Vector3(-1.1f, 0.02f, 0f), new Vector3(-1.25f, 0.02f, 0f), new Vector3(-1.42f, 0.02f, -0.38f), grey);
            DoubleTri(b, new Vector3(0.45f, -0.12f, 0.2f), new Vector3(0.2f, -0.18f, 0.22f), new Vector3(0.15f, -0.3f, 0.48f), grey);
            DoubleTri(b, new Vector3(0.45f, -0.12f, -0.2f), new Vector3(0.15f, -0.3f, -0.48f), new Vector3(0.2f, -0.18f, -0.22f), grey);
            _dolphin = b.ToTriangleList();

            // Gull: white body, grey back, yellow beak; wings drawn separately so they can flap.
            b.Clear();
            Color white = new Color(236, 238, 240), back = new Color(150, 158, 168);
            Shapes.Prism(b, new Vector3(-0.22f, 0f, 0f), new Vector3(0.18f, 0.01f, 0f), 0.045f, 0.065f, 6, white);
            Shapes.Prism(b, new Vector3(0.18f, 0.01f, 0f), new Vector3(0.3f, 0.04f, 0f), 0.06f, 0.04f, 6, white, capTop: true);
            Shapes.Prism(b, new Vector3(0.3f, 0.035f, 0f), new Vector3(0.38f, 0.03f, 0f), 0.014f, 0.004f, 4, new Color(236, 190, 50), capTop: true);
            DoubleTri(b, new Vector3(-0.18f, 0.02f, 0f), new Vector3(-0.36f, 0.01f, 0.08f), new Vector3(-0.36f, 0.01f, -0.08f), back);
            _gullBody = b.ToTriangleList();
            b.Clear();
            DoubleTri(b, new Vector3(0.08f, 0f, 0.02f), new Vector3(-0.1f, 0f, 0.02f), new Vector3(-0.06f, 0f, 0.4f), back);
            DoubleTri(b, new Vector3(0.08f, 0f, 0.02f), new Vector3(-0.06f, 0f, 0.4f), new Vector3(0.05f, 0f, 0.4f), back);
            DoubleTri(b, new Vector3(0.05f, 0f, 0.4f), new Vector3(-0.06f, 0f, 0.4f), new Vector3(-0.08f, 0f, 0.72f), new Color(40, 42, 46));
            _gullWing = b.ToTriangleList();
        }

        private static VertexPositionNormalColor[] Fish(MeshBuilder b, float len, float h, float w, Color top, Color belly, Color tail)
        {
            b.Clear();
            Vector3 nose = new Vector3(len * 0.5f, 0f, 0f), back = new Vector3(-len * 0.28f, 0f, 0f);
            Vector3 up = new Vector3(len * 0.05f, h, 0f), down = new Vector3(len * 0.05f, -h * 0.85f, 0f);
            Vector3 l = new Vector3(len * 0.08f, 0f, -w), r = new Vector3(len * 0.08f, 0f, w);
            // Upper half (darker back) and lower half (pale belly), front and rear.
            b.AddTriangle(nose, up, r, top); b.AddTriangle(nose, l, up, top);
            b.AddTriangle(back, r, up, top); b.AddTriangle(back, up, l, top);
            b.AddTriangle(nose, r, down, belly); b.AddTriangle(nose, down, l, belly);
            b.AddTriangle(back, down, r, belly); b.AddTriangle(back, l, down, belly);
            DoubleTri(b, back + new Vector3(0.01f, 0f, 0f), new Vector3(-len * 0.5f, h * 0.9f, 0f), new Vector3(-len * 0.5f, -h * 0.9f, 0f), tail);
            return b.ToTriangleList();
        }

        private static void DoubleTri(MeshBuilder b, Vector3 a, Vector3 c, Vector3 d, Color col)
        {
            b.AddTriangle(a, c, d, col);
            b.AddTriangle(a, d, c, col);
        }

        private void Emit(VertexPositionNormalColor[] t, in Matrix m)
        {
            if (_count + t.Length > Capacity) return;
            for (int i = 0; i < t.Length; i++)
            {
                ref VertexPositionNormalColor v = ref _verts[_count++];
                v.Position = Vector3.Transform(t[i].Position, m);
                Vector3 n = Vector3.TransformNormal(t[i].Normal, m);
                float len = n.Length();
                v.Normal = len > 1e-6f ? n / len : Vector3.Up;
                v.Color = t[i].Color;
            }
        }

        /// <summary>A transform with +X along fwd, +Y up (rolled by roll) and +Z to the side.</summary>
        private static Matrix Basis(Vector3 pos, Vector3 fwd, float scale, float roll = 0f) =>
            Creatures.Creature.Basis(pos, fwd, scale, roll);

        public void Draw(AmbientLife life, WorldEffect effect, FrameEnvironment env, BoundingFrustum frustum)
        {
            _count = 0;
            bool above = !env.Underwater;
            float t = env.Time;

            // Fish and turtles only show underwater (from above, the surface hides them anyway).
            if (!above)
            {
                foreach (var s in life.Schools)
                {
                    if (!s.Active || !frustum.Intersects(new BoundingSphere(s.Center, 5f))) continue;
                    var tpl = _fish[s.Kind];
                    for (int f = 0; f < AmbientLife.FishPerSchool; f++)
                    {
                        Vector3 v = s.Vel[f];
                        if (v.LengthSquared() < 1e-4f) v = s.Heading;
                        float wig = MathF.Sin(t * (s.Panic > 0f ? 22f : 11f) + s.Phase[f] * 3f) * 0.22f;
                        Emit(tpl, Matrix.CreateRotationY(wig) * Basis(s.Pos[f], v, 1.15f + (f % 4) * 0.12f));
                    }
                }
                for (int i = 0; i < AmbientLife.Turtles; i++)
                {
                    var tu = life.TurtleList[i];
                    if (!tu.Active || !frustum.Intersects(new BoundingSphere(tu.Pos, 2f))) continue;
                    Vector3 fwd = tu.Heading + new Vector3(0f, tu.Climb * 0.2f, 0f);
                    Matrix body = Basis(tu.Pos, fwd, 1.1f);
                    Emit(_turtleShell, body);
                    float stroke = MathF.Sin(tu.Phase);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Matrix mirror = side < 0 ? Matrix.CreateScale(1f, 1f, -1f) : Matrix.Identity;
                        Emit(_turtleFlipper, mirror * Matrix.CreateRotationX(side * stroke * 0.6f) * Matrix.CreateRotationY(-side * 0.5f)
                             * Matrix.CreateScale(1.25f) * Matrix.CreateTranslation(0.25f, 0f, side * 0.33f) * body);
                        Emit(_turtleFlipper, mirror * Matrix.CreateRotationX(-side * stroke * 0.25f) * Matrix.CreateRotationY(-side * 1.2f)
                             * Matrix.CreateScale(0.6f) * Matrix.CreateTranslation(-0.42f, 0f, side * 0.25f) * body);
                    }
                }
            }

            if (life.PodActive)
                for (int i = 0; i < AmbientLife.PodSize; i++)
                {
                    var d = life.Pod[i];
                    if (above && d.Pos.Y < -1.4f) continue;
                    if (!frustum.Intersects(new BoundingSphere(d.Pos, 1.6f))) continue;
                    Emit(_dolphin, Basis(d.Pos, d.Forward, 1.15f));
                }

            // Birds: only worth drawing from at or near the surface.
            if (env.CamPos.Y > -4f)
            {
                for (int i = 0; i < AmbientLife.Gulls; i++) Bird(life.GullList[i], frustum);
                if (life.FlockActive)
                    for (int i = 0; i < AmbientLife.FlockSize; i++) Bird(life.Flock[i], frustum, 1.6f);
            }

            if (_count == 0) return;
            _buffer.SetData(_verts, 0, _count, SetDataOptions.Discard);
            effect.World = Matrix.Identity;
            effect.SetEmissive(Vector3.Zero);
            effect.Apply();
            _device.SetVertexBuffer(_buffer);
            _device.DrawPrimitives(PrimitiveType.TriangleList, 0, _count / 3);
        }

        private void Bird(in AmbientLife.Gull g, BoundingFrustum frustum, float scale = 1.3f)
        {
            if (!frustum.Intersects(new BoundingSphere(g.Pos, 1.5f))) return;
            Matrix body = Basis(g.Pos, g.Forward, scale, g.Roll);
            Emit(_gullBody, body);
            Emit(_gullWing, Matrix.CreateRotationX(-g.Wing) * Matrix.CreateTranslation(0f, 0.03f, 0f) * body);
            Emit(_gullWing, Matrix.CreateScale(1f, 1f, -1f) * Matrix.CreateRotationX(g.Wing) * Matrix.CreateTranslation(0f, 0.03f, 0f) * body);
        }

        // ---------- Islands on the horizon ----------

        /// <summary>How far out the islands sit. Inside the far plane, beyond the surface grid.</summary>
        private const float IslandRing = 265f;

        /// <summary>
        /// A handful of islands round the horizon, different every day: green tops, grey cliffs,
        /// a pale beach line, hazed towards the sky colour by distance. One carries Nereid's old
        /// relay mast with its red light. They're drawn around the camera, so they stay on the
        /// horizon however far you go (you can't reach them).
        /// </summary>
        public void BuildIslands(int seed, Vector3 haze)
        {
            if (seed == _islandSeed) return;
            _islandSeed = seed;
            _islands?.Dispose();
            var rng = new SeededRandom(seed ^ 0x15A1D);
            var b = new MeshBuilder();
            int count = rng.RangeInt(4, 8);
            float bearing = rng.Angle();
            Color hz = new Color(haze);
            for (int n = 0; n < count; n++)
            {
                bearing += MathHelper.TwoPi / count * rng.Range(0.6f, 1.3f);
                float dist = IslandRing + rng.Range(-15f, 18f);
                Vector3 c = new Vector3(MathF.Cos(bearing) * dist, -0.6f, MathF.Sin(bearing) * dist);
                float radius = rng.Range(12f, 34f), height = rng.Range(4f, 16f) * (rng.Chance(0.25f) ? 1.8f : 1f);
                float far = MathHelper.Clamp((dist - 240f) / 60f, 0f, 1f);
                float mix = 0.42f + far * 0.15f;
                Color Hz(Color col) => Color.Lerp(col, hz, mix);
                int iseed = rng.RangeInt(0, 1 << 20);
                const int segs = 18, rings = 5;
                var pts = new Vector3[rings + 1, segs];
                for (int r = 0; r <= rings; r++)
                    for (int s = 0; s < segs; s++)
                    {
                        float a = s * MathHelper.TwoPi / segs;
                        float rr = r / (float)rings;
                        float wobble = 0.75f + 0.5f * Noise.Fbm(MathF.Cos(a) * 1.7f + n * 3.1f, MathF.Sin(a) * 1.7f, iseed, 3);
                        float rad = radius * (0.08f + rr * 0.92f) * wobble;
                        float h = r == rings ? 0f : height * MathF.Pow(1f - rr, 1.5f) * (0.8f + 0.4f * Noise.Value(a * 2f, rr * 3f, iseed)) + 0.9f;
                        pts[r, s] = c + new Vector3(MathF.Cos(a) * rad, h, MathF.Sin(a) * rad);
                    }
                Vector3 peak = c + new Vector3(0f, height + 1.2f, 0f);
                for (int s = 0; s < segs; s++)
                {
                    int s1 = (s + 1) % segs;
                    b.AddTriangle(peak, pts[0, s1], pts[0, s], Hz(new Color(66, 104, 58)));
                    for (int r = 0; r < rings; r++)
                    {
                        Color col = r < 2 ? new Color(70, 110, 60) : r < 3 ? new Color(96, 116, 70) : r < 4 ? new Color(128, 124, 110) : new Color(222, 210, 170);
                        col = MeshBuilder.Shade(col, 0.9f + 0.2f * Noise.Hash01(r, s, iseed));
                        b.AddQuad(pts[r, s], pts[r, s1], pts[r + 1, s1], pts[r + 1, s], Hz(col));
                    }
                }
                // Nereid's relay mast on one of them: a lattice tower with a red light.
                if (n == 0)
                {
                    Vector3 foot = pts[1, 3];
                    Shapes.Prism(b, foot, foot + new Vector3(0f, 14f, 0f), 0.9f, 0.25f, 4, Hz(new Color(170, 170, 166)));
                    b.AddBox(foot + new Vector3(0f, 14.4f, 0f), new Vector3(1.2f, 1.2f, 1.2f), MeshBuilder.Glowing(new Color(255, 60, 40)));
                }
            }
            _islands = b.Build(_device);
        }

        public void DrawIslands(WorldEffect effect, FrameEnvironment env)
        {
            if (_islands == null || env.Underwater) return;
            effect.World = Matrix.CreateTranslation(env.CamPos.X, 0f, env.CamPos.Z);
            effect.SetEmissive(Vector3.Zero);
            effect.Apply();
            _islands.Draw(_device);
            effect.World = Matrix.Identity;
        }

        public void Dispose()
        {
            _buffer.Dispose();
            _islands?.Dispose();
        }
    }
}
