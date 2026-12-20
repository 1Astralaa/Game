using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Oxygen;
using DeepContract.Game.Rendering;

namespace DeepContract.Game.World
{
    /// <summary>One square of the seabed with its props (or one wreck), drawn in one or two calls.</summary>
    public sealed class WorldChunk
    {
        public BoundingBox Bounds;
        public Vector3 Center;
        public readonly List<Mesh> Meshes = new List<Mesh>(1);
        /// <summary>Owner id of its colliders.</summary>
        public int Owner;
        public long Key;
        /// <summary>Set for a wreck's chunk.</summary>
        public Wreck Wreck;

        public void SetBounds(BoundingBox b)
        {
            Bounds = b;
            Center = (b.Min + b.Max) * 0.5f;
        }
    }

    /// <summary>A region's fixed features: its wrecks (settled on the seabed) and air vents.</summary>
    public sealed class Region
    {
        public int Rx, Rz;
        public List<Wreck> Wrecks;
        public List<AirVent> Vents;
    }

    /// <summary>
    /// A generated dive site with no edge. Everything is derived from <see cref="Seed"/>,
    /// so every co-op peer gets an identical world. Regions (wrecks and vents) are planned
    /// the first time something needs them; terrain meshes and colliders are built around
    /// the camera a few per frame and dropped again once far behind.
    /// </summary>
    public sealed class GameWorld : IDisposable
    {
        public readonly int Seed;
        public readonly Seabed Seabed;
        public readonly ColliderGrid Colliders = new ColliderGrid();
        /// <summary>Chunks currently built (terrain and wrecks).</summary>
        public readonly List<WorldChunk> Chunks = new List<WorldChunk>(256);
        public readonly Boat Boat = new Boat();
        public readonly AirVents Vents = new AirVents();
        /// <summary>Every wreck found (settled) so far.</summary>
        public readonly List<Wreck> Wrecks = new List<Wreck>();

        private readonly Dictionary<long, List<Wreck>> _layouts = new Dictionary<long, List<Wreck>>();
        private readonly Dictionary<long, Region> _regions = new Dictionary<long, Region>();
        private readonly Dictionary<long, WorldChunk> _terrain = new Dictionary<long, WorldChunk>(256);
        private readonly HashSet<Wreck> _builtWrecks = new HashSet<Wreck>();
        private readonly MeshBuilder _builder = new MeshBuilder();
        private GraphicsDevice _device;
        private int _nextOwner = 1;

        /// <summary>Chunks built since the site was created (for the debug readout).</summary>
        public int ChunksBuilt { get; private set; }

        public GameWorld(int seed)
        {
            Seed = seed;
            WorldLayout.SetSite(seed);
            Seabed = new Seabed(seed, LayoutWrecks);
        }

        // ---------- Regions ----------

        /// <summary>The wrecks planned in a region, not yet resting on the seabed. Needs no heights.</summary>
        public List<Wreck> LayoutWrecks(int rx, int rz)
        {
            long key = WorldLayout.Key(rx, rz);
            if (!_layouts.TryGetValue(key, out var list))
            {
                list = World.Wrecks.PlanRegion(Seed, rx, rz);
                _layouts[key] = list;
            }
            return list;
        }

        /// <summary>A region with its wrecks settled and its vents placed. Planned on first use.</summary>
        public Region RegionAt(int rx, int rz)
        {
            long key = WorldLayout.Key(rx, rz);
            if (_regions.TryGetValue(key, out Region r)) return r;
            r = new Region { Rx = rx, Rz = rz, Wrecks = LayoutWrecks(rx, rz) };
            _regions[key] = r;
            foreach (var w in r.Wrecks) Settle(w);
            r.Vents = Vents.AddRegion(Seed, rx, rz, Seabed, InWreck);
            return r;
        }

        private void Settle(Wreck w)
        {
            if (w.Settled) return;
            World.Wrecks.Settle(w, Seabed);
            Wrecks.Add(w);
        }

        /// <summary>True if a point is inside (or right next to) a wreck's hull.</summary>
        public bool InWreck(Vector3 p, float margin)
        {
            int rx = WorldLayout.RegionOf(p.X), rz = WorldLayout.RegionOf(p.Z);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    List<Wreck> list = LayoutWrecks(rx + dx, rz + dz);
                    for (int i = 0; i < list.Count; i++)
                    {
                        Wreck w = list[i];
                        float reach = w.Length + w.Beam + margin + 2f;
                        if (MathF.Abs(p.X - w.Position.X) > reach || MathF.Abs(p.Z - w.Position.Z) > reach) continue;
                        Settle(w);
                        if (w.Contains(p, margin)) return true;
                    }
                }
            }
            return false;
        }

        /// <summary>The seabed, or a wreck's floor if the point is inside one.</summary>
        public float FloorBelow(Vector3 p)
        {
            float floor = Seabed.HeightAt(p.X, p.Z);
            // Dropped on the boat: it lands on the deck (or the platform, or a step).
            {
                Vector3 bl = Vector3.Transform(p, Boat.Inverse);
                if (bl.Y > -1.0f && Boat.FloorAt(bl.X, bl.Z, bl.Y + 0.05f, out float deck))
                    floor = MathF.Max(floor, Vector3.Transform(new Vector3(bl.X, deck, bl.Z), Boat.World).Y);
            }
            int rx = WorldLayout.RegionOf(p.X), rz = WorldLayout.RegionOf(p.Z);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    List<Wreck> list = LayoutWrecks(rx + dx, rz + dz);
                    for (int i = 0; i < list.Count; i++)
                    {
                        Wreck w = list[i];
                        if (!w.Settled || !w.Contains(p, -0.3f)) continue;
                        // Floor surface under this point, in world space.
                        Vector3 l = Vector3.Transform(p, w.Inverse);
                        Vector3 onFloor = w.ToWorld(new Vector3(l.X, Wreck.FloorTop, l.Z));
                        if (onFloor.Y < p.Y + 0.05f) floor = MathF.Max(floor, onFloor.Y);
                    }
                }
            }
            return floor;
        }

        // ---------- Meshes ----------

        /// <summary>Builds the boat and everything in view of it. Heavy; call once while a loading message is showing.</summary>
        public void Build(GraphicsDevice device, float radius)
        {
            _device = device;
            Boat.Build(device, _builder, Seabed);
            Stream(WorldLayout.BoatPosition, radius, budgetMs: -1f);
        }

        /// <summary>
        /// Keeps the terrain and wrecks within <paramref name="radius"/> of a point built,
        /// nearest first, for up to <paramref name="budgetMs"/> each call (negative: no limit),
        /// and unloads what's far behind.
        /// </summary>
        public void Stream(Vector3 centre, float radius, float budgetMs)
        {
            Seabed.Tick();
            Unload(centre, radius + 48f);

            long start = Stopwatch.GetTimestamp();
            long budget = budgetMs < 0f ? long.MaxValue : (long)(budgetMs * 0.001 * Stopwatch.Frequency);
            float rSq = radius * radius;
            int cx0 = WorldLayout.ChunkOf(centre.X - radius), cx1 = WorldLayout.ChunkOf(centre.X + radius);
            int cz0 = WorldLayout.ChunkOf(centre.Z - radius), cz1 = WorldLayout.ChunkOf(centre.Z + radius);
            while (true)
            {
                // Finish the chunk in progress first (one step at a time), unless we've swum away from it.
                if (_pending != null)
                {
                    float pdx = _pending.Center.X - centre.X, pdz = _pending.Center.Z - centre.Z;
                    if (pdx * pdx + pdz * pdz > (radius + 48f) * (radius + 48f)) CancelPending();
                    else StepPending();
                }
                // Wrecks are few and big: build any in range next.
                else if (!BuildNearbyWreck(centre, radius))
                {
                    // Start the nearest missing terrain chunk.
                    float bestSq = float.MaxValue;
                    int bx = 0, bz = 0;
                    for (int cz = cz0; cz <= cz1; cz++)
                    {
                        for (int cx = cx0; cx <= cx1; cx++)
                        {
                            float dx = (cx + 0.5f) * WorldLayout.ChunkSize - centre.X;
                            float dz = (cz + 0.5f) * WorldLayout.ChunkSize - centre.Z;
                            float dSq = dx * dx + dz * dz;
                            if (dSq > rSq || dSq >= bestSq) continue;
                            if (_terrain.ContainsKey(WorldLayout.Key(cx, cz))) continue;
                            bestSq = dSq; bx = cx; bz = cz;
                        }
                    }
                    if (bestSq == float.MaxValue) return;
                    StartChunk(bx, bz);
                }
                if (Stopwatch.GetTimestamp() - start > budget) return;
            }
        }

        private bool BuildNearbyWreck(Vector3 centre, float radius)
        {
            int rx0 = WorldLayout.RegionOf(centre.X - radius), rx1 = WorldLayout.RegionOf(centre.X + radius);
            int rz0 = WorldLayout.RegionOf(centre.Z - radius), rz1 = WorldLayout.RegionOf(centre.Z + radius);
            for (int rz = rz0; rz <= rz1; rz++)
            {
                for (int rx = rx0; rx <= rx1; rx++)
                {
                    List<Wreck> list = LayoutWrecks(rx, rz);
                    for (int i = 0; i < list.Count; i++)
                    {
                        Wreck w = list[i];
                        if (_builtWrecks.Contains(w)) continue;
                        float dx = w.Position.X - centre.X, dz = w.Position.Z - centre.Z;
                        if (dx * dx + dz * dz > (radius + 20f) * (radius + 20f)) continue;
                        Settle(w);
                        BuildWreck(w);
                        return true;
                    }
                }
            }
            return false;
        }

        private void Unload(Vector3 centre, float radius)
        {
            float rSq = radius * radius;
            for (int i = Chunks.Count - 1; i >= 0; i--)
            {
                WorldChunk c = Chunks[i];
                float dx = c.Center.X - centre.X, dz = c.Center.Z - centre.Z;
                float extra = c.Wreck != null ? 30f : 0f;
                if (dx * dx + dz * dz <= (radius + extra) * (radius + extra)) continue;
                foreach (var m in c.Meshes) m.Dispose();
                c.Meshes.Clear();
                Colliders.RemoveOwner(c.Owner, c.Bounds);
                if (c.Wreck != null) _builtWrecks.Remove(c.Wreck);
                else _terrain.Remove(c.Key);
                Chunks[i] = Chunks[Chunks.Count - 1];
                Chunks.RemoveAt(Chunks.Count - 1);
            }
        }

        private void BuildWreck(Wreck w)
        {
            var b = _builder;
            b.Clear();
            var chunk = new WorldChunk { Owner = _nextOwner++, Wreck = w };
            chunk.SetBounds(w.Bounds);
            Colliders.Owner = chunk.Owner;
            var rng = new SeededRandom(w.BuildSeed);
            World.Wrecks.Build(b, Colliders, w, ref rng);
            Colliders.Owner = 0;
            Flush(b, chunk);
            _builtWrecks.Add(w);
            Chunks.Add(chunk);
            ChunksBuilt++;
        }

        // ---------- A terrain chunk, built a step at a time ----------
        // Reef and kelp chunks hold tens of thousands of vertices, so one is built over a
        // few frames (ground in two halves, props in three batches, then the vents) into
        // its own builder, and only becomes visible, as a single mesh, once it's finished.

        private const int PropBatches = 3;
        private const int StepTerrainA = 0, StepTerrainB = 1, StepPropsFirst = 2, StepVents = StepPropsFirst + PropBatches;
        private readonly MeshBuilder _chunkBuilder = new MeshBuilder();
        private WorldChunk _pending;
        private int _pendingStep, _pendingCx, _pendingCz;
        private float _pendingMinY, _pendingMaxY;

        private void StartChunk(int cx, int cz)
        {
            _chunkBuilder.Clear();
            float x0 = cx * WorldLayout.ChunkSize, z0 = cz * WorldLayout.ChunkSize;
            _pending = new WorldChunk { Owner = _nextOwner++, Key = WorldLayout.Key(cx, cz) };
            // Rough bounds for now (the centre decides when to give up on it).
            _pending.SetBounds(new BoundingBox(new Vector3(x0, -400f, z0), new Vector3(x0 + WorldLayout.ChunkSize, 0f, z0 + WorldLayout.ChunkSize)));
            _pendingCx = cx;
            _pendingCz = cz;
            _pendingStep = 0;
            _pendingMinY = float.MaxValue;
            _pendingMaxY = float.MinValue;
            _terrain[_pending.Key] = _pending;
            StepPending();
        }

        private void CancelPending()
        {
            foreach (var m in _pending.Meshes) m.Dispose();
            _pending.Meshes.Clear();
            Colliders.RemoveOwner(_pending.Owner, _pending.Bounds);
            _terrain.Remove(_pending.Key);
            _pending = null;
            _chunkBuilder.Clear();
        }

        private void StepPending()
        {
            WorldChunk chunk = _pending;
            var b = _chunkBuilder;
            int cx = _pendingCx, cz = _pendingCz;
            float x0 = cx * WorldLayout.ChunkSize, z0 = cz * WorldLayout.ChunkSize, size = WorldLayout.ChunkSize;
            Colliders.Owner = chunk.Owner;
            int step = _pendingStep++;
            if (step <= StepTerrainB)
            {
                // Ground triangles, half the rows per step.
                int half = WorldLayout.ChunkCells / 2;
                int i0 = cx * WorldLayout.ChunkCells, j0 = cz * WorldLayout.ChunkCells + step * half;
                for (int j = j0; j < j0 + half; j++)
                {
                    for (int i = i0; i < i0 + WorldLayout.ChunkCells; i++)
                    {
                        Vector3 p00 = Corner(i, j), p10 = Corner(i + 1, j), p01 = Corner(i, j + 1), p11 = Corner(i + 1, j + 1);
                        _pendingMinY = MathF.Min(_pendingMinY, MathF.Min(MathF.Min(p00.Y, p10.Y), MathF.Min(p01.Y, p11.Y)));
                        _pendingMaxY = MathF.Max(_pendingMaxY, MathF.Max(MathF.Max(p00.Y, p10.Y), MathF.Max(p01.Y, p11.Y)));
                        // Smooth shading: each corner gets the seabed's normal and colour there, so the
                        // ground reads as rolling sand and weathered rock rather than facets.
                        Vector3 n00 = GroundNormal(i, j), n10 = GroundNormal(i + 1, j), n01 = GroundNormal(i, j + 1), n11 = GroundNormal(i + 1, j + 1);
                        Color c00 = GroundColor(p00, n00, i, j), c10 = GroundColor(p10, n10, i + 1, j), c01 = GroundColor(p01, n01, i, j + 1), c11 = GroundColor(p11, n11, i + 1, j + 1);
                        if (!Seabed.FlipDiagonal(i, j))
                        {
                            b.AddSmoothTriangle(p00, p10, p11, n00, n10, n11, c00, c10, c11);
                            b.AddSmoothTriangle(p00, p11, p01, n00, n11, n01, c00, c11, c01);
                        }
                        else
                        {
                            b.AddSmoothTriangle(p00, p10, p01, n00, n10, n01, c00, c10, c01);
                            b.AddSmoothTriangle(p11, p01, p10, n11, n01, n10, c11, c01, c10);
                        }
                    }
                }
                if (step == StepTerrainB)
                    chunk.SetBounds(new BoundingBox(new Vector3(x0, _pendingMinY - 1f, z0), new Vector3(x0 + size, _pendingMaxY + 1f, z0 + size)));
            }
            else if (step < StepVents)
            {
                int batch = step - StepPropsFirst;
                var rng = SeededRandom.For(Seed, cx, cz, 1 + batch);
                PlaceProps(b, chunk, ref rng, batch, x0, z0, size, ref _pendingMaxY);
            }
            else
            {
                var rng = SeededRandom.For(Seed, cx, cz, 9);
                Region region = RegionAt(WorldLayout.RegionOf(x0 + 1f), WorldLayout.RegionOf(z0 + 1f));
                PlaceVents(b, region, ref rng, x0, z0, size);
                PlaceEquipment(b, x0, z0, size);
                // Props can stand tall (kelp nearly reaches the surface), so widen the bounds.
                if (_pendingMaxY + 1f > chunk.Bounds.Max.Y)
                    chunk.SetBounds(new BoundingBox(chunk.Bounds.Min, new Vector3(chunk.Bounds.Max.X, _pendingMaxY + 1f, chunk.Bounds.Max.Z)));
                Flush(b, chunk);
                Chunks.Add(chunk);
                ChunksBuilt++;
                _pending = null;
            }
            Colliders.Owner = 0;
        }

        private void Flush(MeshBuilder b, WorldChunk chunk)
        {
            if (!b.IsEmpty) chunk.Meshes.Add(b.Build(_device));
            b.Clear();
        }

        // Start a new mesh before the 16-bit index limit is reached.
        private void FlushIfFull(MeshBuilder b, WorldChunk chunk)
        {
            if (b.VertexCount > MeshBuilder.MaxVertices - 6000) Flush(b, chunk);
        }

        private Vector3 Corner(int i, int j) => new Vector3(i * WorldLayout.CellSize, Seabed.Corner(i, j), j * WorldLayout.CellSize);

        /// <summary>The seabed's normal at a grid corner (central differences).</summary>
        private Vector3 GroundNormal(int i, int j)
        {
            float cs = WorldLayout.CellSize;
            float dx = Seabed.Corner(i + 1, j) - Seabed.Corner(i - 1, j);
            float dz = Seabed.Corner(i, j + 1) - Seabed.Corner(i, j - 1);
            return Vector3.Normalize(new Vector3(-dx, 2f * cs, -dz));
        }

        /// <summary>Ground colour at a corner: sand on the flat, rock on the slopes, blended between.</summary>
        private Color GroundColor(Vector3 p, Vector3 n, int i, int j)
        {
            // Wobble the zone boundary so colour bands aren't ruler-straight.
            float wobble = (Noise.Value(p.X * 0.08f, p.Z * 0.08f, Seed + 3) - 0.5f) * 24f;
            Zone zone = WorldLayout.ZoneAt(p.X + wobble, p.Z);
            float rock = Math.Clamp((0.86f - n.Y) / 0.14f, 0f, 1f);
            Color baseColor = Color.Lerp(Palette.Ground(zone), Palette.Rock(zone), rock);
            float jitter = 0.94f + Noise.Hash01(i, j, Seed + 9) * 0.12f;
            return MeshBuilder.Shade(baseColor, jitter);
        }

        /// <summary>One of the <see cref="PropBatches"/> batches of a chunk's props (every third rock, coral, kelp…).</summary>
        private void PlaceProps(MeshBuilder b, WorldChunk chunk, ref SeededRandom rng, int batch,
            float x0, float z0, float size, ref float maxY)
        {
            const int k = PropBatches;
            Zone zone = WorldLayout.ZoneAt(x0 + size * 0.5f, z0 + size * 0.5f);

            // Helper: random point in this chunk sitting on the seabed, outside any wreck.
            Vector3 Spot(ref SeededRandom r)
            {
                Vector3 p = default;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    float x = x0 + r.Range(0f, size), z = z0 + r.Range(0f, size);
                    p = new Vector3(x, Seabed.HeightAt(x, z), z);
                    // Nothing growing up through the boat's hull.
                    if (x * x + z * z < 6f * 6f) continue;
                    if (!InWreck(p, 1f)) return p;
                }
                // Somewhere harmless if the chunk is mostly wreck: far below anything visible.
                return p + new Vector3(0f, -50f, 0f);
            }

            int rocks = zone switch { Zone.Reef => 5, Zone.Kelp => 5, Zone.Wreck => 7, Zone.Cliff => 9, _ => 6 };
            for (int n = batch; n < rocks; n += k)
            {
                Vector3 p = Spot(ref rng);
                float s = rng.Chance(0.12f) ? rng.Range(2.5f, 5.5f) : rng.Range(0.4f, 1.8f);
                Props.Rock(b, Colliders, ref rng, p, s, MeshBuilder.Shade(Palette.Rock(WorldLayout.ZoneAt(p.X, p.Z)), rng.Range(0.85f, 1.1f)));
            }
            FlushIfFull(b, chunk);

            switch (zone)
            {
                case Zone.Reef:
                    for (int n = batch; n < 9; n += k) Props.BrainCoral(b, Colliders, ref rng, Spot(ref rng), rng.Range(0.35f, 1.4f));
                    for (int n = batch; n < 18; n += k) Props.BranchCoral(b, ref rng, Spot(ref rng), rng.Range(0.8f, 1.9f));
                    for (int n = batch; n < 9; n += k) Props.FanCoral(b, ref rng, Spot(ref rng), rng.Range(0.6f, 1.5f));
                    for (int n = batch; n < 7; n += k) Props.Sponges(b, ref rng, Spot(ref rng));
                    for (int n = batch; n < 16; n += k) Props.Seagrass(b, ref rng, Spot(ref rng), Palette.Seagrass);
                    break;

                case Zone.Kelp:
                    for (int n = batch; n < 42; n += k)
                    {
                        Vector3 p = Spot(ref rng);
                        // Clumpy forest with clearings: only where the density noise says so.
                        if (Noise.Value(p.X * 0.045f, p.Z * 0.045f, Seed + 50) < 0.45f) continue;
                        Kelp(b, ref rng, p, ref maxY);
                        FlushIfFull(b, chunk);
                    }
                    for (int n = batch; n < 22; n += k) Props.Seagrass(b, ref rng, Spot(ref rng), MeshBuilder.Shade(Palette.Seagrass, 0.85f));
                    for (int n = batch; n < 3; n += k) Props.Sponges(b, ref rng, Spot(ref rng));
                    break;

                case Zone.Wreck:
                    for (int n = batch; n < 5; n += k) Props.Debris(b, Colliders, ref rng, Spot(ref rng));
                    for (int n = batch; n < 2; n += k) if (rng.Chance(0.6f)) Props.Spire(b, Colliders, ref rng, Spot(ref rng), rng.Range(5f, 12f), Palette.Rock(zone));
                    for (int n = batch; n < 4; n += k) { Vector3 p = Spot(ref rng); Props.Kelp(b, ref rng, p, rng.Range(2f, 6f), dead: true); }
                    break;

                case Zone.Cliff:
                    for (int n = batch; n < 3; n += k) Props.Spire(b, Colliders, ref rng, Spot(ref rng), rng.Range(4f, 9f), Palette.Rock(zone));
                    break;

                default: // Abyss
                    for (int n = batch; n < 4; n += k) if (rng.Chance(0.7f)) Props.Spire(b, Colliders, ref rng, Spot(ref rng), rng.Range(6f, 16f), Palette.Rock(zone));
                    for (int n = batch; n < 5; n += k) Props.TubeWorms(b, ref rng, Spot(ref rng));
                    break;
            }
            FlushIfFull(b, chunk);
        }

        /// <summary>Rocky chimneys for the air vents (and lures) that fall in this chunk.</summary>
        /// <summary>Nereid Biogenics' abandoned kit: crates, drums, sensor tripods, buoys and dead drones.</summary>
        private void PlaceEquipment(MeshBuilder b, float x0, float z0, float size)
        {
            var rng = SeededRandom.For(Seed, (int)MathF.Floor(x0 / size), (int)MathF.Floor(z0 / size), 23);
            float cx = x0 + size * 0.5f, cz = z0 + size * 0.5f;
            float fromBoat = MathF.Sqrt(cx * cx + cz * cz);
            if (fromBoat < 25f) return;
            // More of it further out, where the stations were.
            float chance = Math.Clamp(0.22f + fromBoat / 900f, 0f, 0.6f);
            int count = rng.Chance(chance) ? (rng.Chance(0.25f) ? 2 : 1) : 0;
            for (int n = 0; n < count; n++)
            {
                float x = x0 + rng.Range(2f, size - 2f), z = z0 + rng.Range(2f, size - 2f);
                var p = new Vector3(x, Seabed.HeightAt(x, z), z);
                if (InWreck(p, 3f) || p.Y > -3f) continue;
                Equipment.Place(b, Colliders, Seabed, ref rng, p, rng.Angle());
            }
        }

        private void PlaceVents(MeshBuilder b, Region region, ref SeededRandom rng, float x0, float z0, float size)
        {
            var vents = region.Vents;
            for (int i = 0; i < vents.Count; i++)
            {
                AirVent v = vents[i];
                if (v.Position.X < x0 || v.Position.X >= x0 + size || v.Position.Z < z0 || v.Position.Z >= z0 + size) continue;
                Color rock = Palette.Rock(WorldLayout.ZoneAt(v.Position.X, v.Position.Z));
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
            if (_pending != null)
            {
                foreach (var m in _pending.Meshes) m.Dispose();
                _pending = null;
            }
            foreach (var c in Chunks)
                foreach (var m in c.Meshes) m.Dispose();
            Chunks.Clear();
            _terrain.Clear();
            _builtWrecks.Clear();
            Colliders.Clear();
            Boat.Dispose();
        }
    }
}
