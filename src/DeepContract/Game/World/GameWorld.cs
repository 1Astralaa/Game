using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Oxygen;
using DeepContract.Game.Rendering;

namespace DeepContract.Game.World
{
    /// <summary>One square of the seabed with its props, drawn in one or two calls.</summary>
    public sealed class WorldChunk
    {
        public readonly BoundingBox Bounds;
        public readonly Vector3 Center;
        public readonly List<Mesh> Meshes = new List<Mesh>(1);

        public WorldChunk(BoundingBox bounds)
        {
            Bounds = bounds;
            Center = (bounds.Min + bounds.Max) * 0.5f;
        }
    }

    /// <summary>
    /// A generated dive site: seabed, props, colliders and the boat. Everything is
    /// derived from <see cref="Seed"/>, so every co-op peer gets an identical world.
    /// </summary>
    public sealed class GameWorld : IDisposable
    {
        public readonly int Seed;
        public readonly Seabed Seabed;
        public readonly ColliderGrid Colliders = new ColliderGrid();
        public readonly List<WorldChunk> Chunks = new List<WorldChunk>();
        public readonly Boat Boat = new Boat();
        public readonly AirVents Vents = new AirVents();
        public readonly List<Wreck> Wrecks;

        public GameWorld(int seed)
        {
            Seed = seed;
            Wrecks = World.Wrecks.PlanSites(seed);
            Seabed = new Seabed(seed, Wrecks);
            World.Wrecks.Settle(Wrecks, Seabed);
            Vents.Generate(seed, Seabed, Wrecks);
        }

        /// <summary>True if a point is inside (or right next to) a wreck's hull.</summary>
        public bool InWreck(Vector3 p, float margin)
        {
            for (int i = 0; i < Wrecks.Count; i++)
                if (Wrecks[i].Contains(p, margin)) return true;
            return false;
        }

        /// <summary>Builds all meshes. Heavy; call once while a loading message is showing.</summary>
        public void Build(GraphicsDevice device)
        {
            var b = new MeshBuilder();
            int chunksX = WorldLayout.CellsX / WorldLayout.ChunkCells;
            int chunksZ = WorldLayout.CellsZ / WorldLayout.ChunkCells;
            for (int cz = 0; cz < chunksZ; cz++)
                for (int cx = 0; cx < chunksX; cx++)
                    Chunks.Add(BuildChunk(device, b, cx, cz));

            // Each wreck is its own drawable chunk spanning whatever terrain chunks it lies across.
            for (int i = 0; i < Wrecks.Count; i++)
            {
                b.Clear();
                var rng = new SeededRandom(Seed ^ (0x77 + i * 131));
                World.Wrecks.Build(b, Colliders, Wrecks[i], ref rng);
                var chunk = new WorldChunk(Wrecks[i].Bounds);
                Flush(device, b, chunk);
                Chunks.Add(chunk);
            }
            Boat.Build(device, b, Seabed);
        }

        private WorldChunk BuildChunk(GraphicsDevice device, MeshBuilder b, int cx, int cz)
        {
            b.Clear();
            int i0 = cx * WorldLayout.ChunkCells, j0 = cz * WorldLayout.ChunkCells;
            float minY = float.MaxValue, maxY = float.MinValue;

            // --- Terrain triangles ---
            for (int j = j0; j < j0 + WorldLayout.ChunkCells; j++)
            {
                for (int i = i0; i < i0 + WorldLayout.ChunkCells; i++)
                {
                    Vector3 p00 = Corner(i, j), p10 = Corner(i + 1, j), p01 = Corner(i, j + 1), p11 = Corner(i + 1, j + 1);
                    minY = MathF.Min(minY, MathF.Min(MathF.Min(p00.Y, p10.Y), MathF.Min(p01.Y, p11.Y)));
                    maxY = MathF.Max(maxY, MathF.Max(MathF.Max(p00.Y, p10.Y), MathF.Max(p01.Y, p11.Y)));
                    if (!Seabed.FlipDiagonal(i, j))
                    {
                        AddGround(b, p00, p10, p11, i, j, 0);
                        AddGround(b, p00, p11, p01, i, j, 1);
                    }
                    else
                    {
                        AddGround(b, p00, p10, p01, i, j, 0);
                        AddGround(b, p11, p01, p10, i, j, 1);
                    }
                }
            }

            // --- Props ---
            float x0 = WorldLayout.MinX + i0 * WorldLayout.CellSize;
            float z0 = WorldLayout.MinZ + j0 * WorldLayout.CellSize;
            float size = WorldLayout.ChunkCells * WorldLayout.CellSize;
            var rng = SeededRandom.For(Seed, cx, cz, 1);
            var chunk = new WorldChunk(new BoundingBox(
                new Vector3(x0, minY - 1f, z0),
                new Vector3(x0 + size, maxY + 1f, z0 + size)));
            PlaceProps(device, b, chunk, ref rng, x0, z0, size, ref maxY);
            PlaceVents(b, ref rng, x0, z0, size);

            // Props can stand tall (kelp nearly reaches the surface), so widen the bounds.
            chunk = Rebound(chunk, maxY);
            Flush(device, b, chunk);
            return chunk;
        }

        private static WorldChunk Rebound(WorldChunk c, float maxY)
        {
            if (maxY <= c.Bounds.Max.Y) return c;
            var n = new WorldChunk(new BoundingBox(c.Bounds.Min, new Vector3(c.Bounds.Max.X, maxY + 1f, c.Bounds.Max.Z)));
            n.Meshes.AddRange(c.Meshes);
            return n;
        }

        private static void Flush(GraphicsDevice device, MeshBuilder b, WorldChunk chunk)
        {
            if (!b.IsEmpty) chunk.Meshes.Add(b.Build(device));
            b.Clear();
        }

        // Start a new mesh before the 16-bit index limit is reached.
        private static void FlushIfFull(GraphicsDevice device, MeshBuilder b, WorldChunk chunk)
        {
            if (b.VertexCount > MeshBuilder.MaxVertices - 6000) Flush(device, b, chunk);
        }

        private Vector3 Corner(int i, int j) => new Vector3(
            WorldLayout.MinX + i * WorldLayout.CellSize, Seabed.Corner(i, j), WorldLayout.MinZ + j * WorldLayout.CellSize);

        private void AddGround(MeshBuilder b, Vector3 a, Vector3 c, Vector3 d, int i, int j, int tri)
        {
            Vector3 centre = (a + c + d) / 3f;
            Vector3 n = Vector3.Normalize(Vector3.Cross(c - a, d - a));
            float slope = MathF.Abs(n.Y);
            // Wobble the zone boundary so colour bands aren't ruler-straight.
            float wobble = (Noise.Value(centre.X * 0.08f, centre.Z * 0.08f, Seed + 3) - 0.5f) * 24f;
            Zone zone = WorldLayout.ZoneAt(centre.X + wobble);
            bool wall = MathF.Abs(centre.Z) > 96f || centre.X < -64f;
            Color baseColor = slope < 0.78f || wall ? Palette.Rock(zone) : Palette.Ground(zone);
            float jitter = 0.92f + Noise.Hash01(i * 2 + tri, j, Seed + 9) * 0.16f;
            b.AddWorldTriangleUp(a, c, d, MeshBuilder.Shade(baseColor, jitter));
        }

        private void PlaceProps(GraphicsDevice device, MeshBuilder b, WorldChunk chunk, ref SeededRandom rng,
            float x0, float z0, float size, ref float maxY)
        {
            float centreX = x0 + size * 0.5f;
            Zone zone = WorldLayout.ZoneAt(centreX);

            // Helper: random point in this chunk sitting on the seabed, outside any wreck.
            Vector3 Spot(ref SeededRandom r)
            {
                Vector3 p = default;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    float x = x0 + r.Range(0f, size), z = z0 + r.Range(0f, size);
                    p = new Vector3(x, Seabed.HeightAt(x, z), z);
                    if (!InWreck(p, 1f)) return p;
                }
                // Somewhere harmless if the chunk is mostly wreck: far below anything visible.
                return p + new Vector3(0f, -50f, 0f);
            }

            int rocks = zone switch { Zone.Reef => 5, Zone.Kelp => 5, Zone.Wreck => 7, Zone.Cliff => 9, _ => 6 };
            if (MathF.Abs(z0 + size * 0.5f) > 90f) rocks += 6;
            for (int n = 0; n < rocks; n++)
            {
                Vector3 p = Spot(ref rng);
                float s = rng.Chance(0.12f) ? rng.Range(2.5f, 5.5f) : rng.Range(0.4f, 1.8f);
                Props.Rock(b, Colliders, ref rng, p, s, MeshBuilder.Shade(Palette.Rock(WorldLayout.ZoneAt(p.X)), rng.Range(0.85f, 1.1f)));
            }
            FlushIfFull(device, b, chunk);

            switch (zone)
            {
                case Zone.Reef:
                    for (int n = 0; n < 9; n++) Props.BrainCoral(b, Colliders, ref rng, Spot(ref rng), rng.Range(0.35f, 1.4f));
                    for (int n = 0; n < 18; n++) Props.BranchCoral(b, ref rng, Spot(ref rng), rng.Range(0.8f, 1.9f));
                    for (int n = 0; n < 9; n++) Props.FanCoral(b, ref rng, Spot(ref rng), rng.Range(0.6f, 1.5f));
                    for (int n = 0; n < 7; n++) Props.Sponges(b, ref rng, Spot(ref rng));
                    for (int n = 0; n < 16; n++) Props.Seagrass(b, ref rng, Spot(ref rng), Palette.Seagrass);
                    break;

                case Zone.Kelp:
                    for (int n = 0; n < 42; n++)
                    {
                        Vector3 p = Spot(ref rng);
                        // Clumpy forest with clearings: only where the density noise says so.
                        if (Noise.Value(p.X * 0.045f, p.Z * 0.045f, Seed + 50) < 0.45f) continue;
                        Kelp(b, ref rng, p, ref maxY);
                        FlushIfFull(device, b, chunk);
                    }
                    for (int n = 0; n < 22; n++) Props.Seagrass(b, ref rng, Spot(ref rng), MeshBuilder.Shade(Palette.Seagrass, 0.85f));
                    for (int n = 0; n < 3; n++) Props.Sponges(b, ref rng, Spot(ref rng));
                    break;

                case Zone.Wreck:
                    for (int n = 0; n < 5; n++) Props.Debris(b, Colliders, ref rng, Spot(ref rng));
                    for (int n = 0; n < 2; n++) if (rng.Chance(0.6f)) Props.Spire(b, Colliders, ref rng, Spot(ref rng), rng.Range(5f, 12f), Palette.Rock(zone));
                    for (int n = 0; n < 4; n++) { Vector3 p = Spot(ref rng); Props.Kelp(b, ref rng, p, rng.Range(2f, 6f), dead: true); }
                    break;

                case Zone.Cliff:
                    for (int n = 0; n < 3; n++) Props.Spire(b, Colliders, ref rng, Spot(ref rng), rng.Range(4f, 9f), Palette.Rock(zone));
                    break;

                default: // Abyss
                    for (int n = 0; n < 4; n++) if (rng.Chance(0.7f)) Props.Spire(b, Colliders, ref rng, Spot(ref rng), rng.Range(6f, 16f), Palette.Rock(zone));
                    for (int n = 0; n < 5; n++) Props.TubeWorms(b, ref rng, Spot(ref rng));
                    break;
            }
            FlushIfFull(device, b, chunk);
        }

        /// <summary>Rocky chimneys for the air vents (and lures) that fall in this chunk.</summary>
        private void PlaceVents(MeshBuilder b, ref SeededRandom rng, float x0, float z0, float size)
        {
            for (int i = 0; i < Vents.Vents.Count; i++)
            {
                AirVent v = Vents.Vents[i];
                if (v.Position.X < x0 || v.Position.X >= x0 + size || v.Position.Z < z0 || v.Position.Z >= z0 + size) continue;
                Color rock = Palette.Rock(WorldLayout.ZoneAt(v.Position.X));
                Vector3 baseP = new Vector3(v.Position.X, Seabed.HeightAt(v.Position.X, v.Position.Z) - 0.4f, v.Position.Z);
                Shapes.Prism(b, baseP, v.Position - new Vector3(0f, 0.05f, 0f), 0.75f, 0.3f, 6,
                    MeshBuilder.Shade(rock, 0.75f), capTop: true, twist: rng.Angle());
                // Dark mouth so the vent reads from above.
                Shapes.Prism(b, v.Position - new Vector3(0f, 0.08f, 0f), v.Position, 0.22f, 0.2f, 6, Palette.VentMouth, capTop: true);
                for (int r = 0; r < 4; r++)
                {
                    float a = rng.Angle(), d = rng.Range(0.7f, 1.4f);
                    Vector3 p = new Vector3(v.Position.X + MathF.Cos(a) * d, 0f, v.Position.Z + MathF.Sin(a) * d);
                    p.Y = Seabed.HeightAt(p.X, p.Z);
                    Props.Rock(b, Colliders, ref rng, p, rng.Range(0.25f, 0.5f), MeshBuilder.Shade(rock, rng.Range(0.7f, 0.95f)));
                }
                Colliders.Add(new SphereCollider(new Vector3(v.Position.X, baseP.Y + 0.5f, v.Position.Z), 0.6f));
            }
        }

        private static void Kelp(MeshBuilder b, ref SeededRandom rng, Vector3 p, ref float maxY)
        {
            float depth = -p.Y;
            float h = depth * rng.Range(0.5f, 0.88f);
            Props.Kelp(b, ref rng, p, h);
            maxY = MathF.Max(maxY, p.Y + h + 2f);
        }

        public void Dispose()
        {
            foreach (var c in Chunks)
                foreach (var m in c.Meshes) m.Dispose();
            Chunks.Clear();
            Boat.Dispose();
        }
    }
}
