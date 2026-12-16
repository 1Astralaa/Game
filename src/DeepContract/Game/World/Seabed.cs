using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.World
{
    /// <summary>
    /// The seabed heightmap. It has no edge: heights are generated from noise one chunk at
    /// a time, the first time anything asks about that chunk, and cached. The same
    /// numbers build the low-poly terrain meshes and answer collision (<see cref="HeightAt"/>
    /// matches the rendered triangles exactly).
    /// </summary>
    public sealed class Seabed
    {
        private const int Side = WorldLayout.ChunkCells + 1;   // corners per chunk side
        /// <summary>Cached chunks kept before the oldest ones are forgotten (about 1.2 MB).</summary>
        private const int MaxCached = 1024;

        private sealed class Patch
        {
            public readonly float[] Heights = new float[Side * Side];
            public long Key;
            public int LastUsed;
        }

        private readonly int _seed;
        private readonly Func<int, int, List<Wreck>> _wrecksIn;
        private readonly Dictionary<long, Patch> _patches = new Dictionary<long, Patch>(512);
        private readonly Stack<Patch> _spare = new Stack<Patch>();
        private readonly List<long> _evict = new List<long>(256);
        private Patch _last;
        private int _clock;
        /// <summary>Chunks <see cref="HeightAt"/> may still fill this frame (building meshes isn't limited).</summary>
        private int _fillsLeft = int.MaxValue;
        private const int FillsPerFrame = 3;

        /// <param name="wrecksIn">The wrecks planned in a region (their ground gets levelled).</param>
        public Seabed(int seed, Func<int, int, List<Wreck>> wrecksIn)
        {
            _seed = seed;
            _wrecksIn = wrecksIn;
        }

        public int CachedChunks => _patches.Count;

        /// <summary>Height of grid corner (i, j); corner (i, j) sits at (i, j) × cell size.</summary>
        public float Corner(int i, int j)
        {
            Patch p = PatchFor(i >> 4, j >> 4);
            return p.Heights[(j & 15) * Side + (i & 15)];
        }

        /// <summary>Which diagonal splits cell (i, j); varied per cell for a less regular look.</summary>
        public bool FlipDiagonal(int i, int j) => (Noise.HashInt(i, j, 7, _seed) & 1) == 0;

        /// <summary>Seabed height at a world position, on the same triangles that are rendered.</summary>
        public float HeightAt(float x, float z)
        {
            float gx = x / WorldLayout.CellSize, gz = z / WorldLayout.CellSize;
            int i = (int)MathF.Floor(gx), j = (int)MathF.Floor(gz);
            float u = gx - i, v = gz - j;
            int cx = i >> 4, cz = j >> 4;
            float h00, h10, h01, h11;
            Patch p = TryPatch(cx, cz);
            if (p != null)
            {
                float[] h = p.Heights;
                int k = (j & 15) * Side + (i & 15);
                h00 = h[k]; h10 = h[k + 1]; h01 = h[k + Side]; h11 = h[k + Side + 1];
            }
            else
            {
                // Not cached and this frame's budget for filling chunks is spent: work out just
                // the four corners (exactly as filling the chunk would have).
                h00 = Point(i, j, cx, cz); h10 = Point(i + 1, j, cx, cz);
                h01 = Point(i, j + 1, cx, cz); h11 = Point(i + 1, j + 1, cx, cz);
            }
            if (!FlipDiagonal(i, j))
            {
                // Diagonal from (0,0) to (1,1).
                return u >= v
                    ? h00 + (h10 - h00) * u + (h11 - h10) * v
                    : h00 + (h11 - h01) * u + (h01 - h00) * v;
            }
            // Diagonal from (1,0) to (0,1).
            return u + v <= 1f
                ? h00 + (h10 - h00) * u + (h01 - h00) * v
                : h11 + (h01 - h11) * (1f - u) + (h10 - h11) * (1f - v);
        }

        /// <summary>Tick once a frame: lets the cache forget chunks nobody has asked about for a while.</summary>
        public void Tick()
        {
            _clock++;
            _fillsLeft = FillsPerFrame;
            if (_patches.Count <= MaxCached) return;
            // Forget the least recently used quarter.
            int cutoff = _clock - 600;
            _evict.Clear();
            foreach (var kv in _patches)
                if (kv.Value.LastUsed < cutoff) _evict.Add(kv.Key);
            if (_evict.Count == 0) return;
            for (int n = 0; n < _evict.Count; n++)
            {
                if (_patches.Remove(_evict[n], out Patch p))
                {
                    if (p == _last) _last = null;
                    _spare.Push(p);
                }
            }
        }

        /// <summary>The cached chunk, filling it if this frame still has budget; else null.</summary>
        private Patch TryPatch(int cx, int cz)
        {
            long key = WorldLayout.Key(cx, cz);
            Patch p = _last;
            if (p != null && p.Key == key) { p.LastUsed = _clock; return p; }
            if (_patches.TryGetValue(key, out p)) { p.LastUsed = _clock; _last = p; return p; }
            if (_fillsLeft <= 0) return null;
            _fillsLeft--;
            return PatchFor(cx, cz);
        }

        private Patch PatchFor(int cx, int cz)
        {
            long key = WorldLayout.Key(cx, cz);
            Patch p = _last;
            if (p != null && p.Key == key) { p.LastUsed = _clock; return p; }
            if (!_patches.TryGetValue(key, out p))
            {
                p = _spare.Count > 0 ? _spare.Pop() : new Patch();
                p.Key = key;
                Fill(p, cx, cz);
                _patches[key] = p;
            }
            p.LastUsed = _clock;
            _last = p;
            return p;
        }

        private void Fill(Patch p, int cx, int cz)
        {
            float x0 = cx * WorldLayout.ChunkSize, z0 = cz * WorldLayout.ChunkSize;
            float[] h = p.Heights;
            for (int j = 0; j < Side; j++)
            {
                float z = z0 + j * WorldLayout.CellSize;
                for (int i = 0; i < Side; i++)
                    h[j * Side + i] = Generate(x0 + i * WorldLayout.CellSize, z);
            }

            // Level the ground under any wreck close enough to reach this chunk.
            float cxm = x0 + WorldLayout.ChunkSize * 0.5f, czm = z0 + WorldLayout.ChunkSize * 0.5f;
            int rx = WorldLayout.RegionOf(cxm), rz = WorldLayout.RegionOf(czm);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    List<Wreck> wrecks = _wrecksIn(rx + dx, rz + dz);
                    for (int n = 0; n < wrecks.Count; n++)
                    {
                        Wreck w = wrecks[n];
                        if (!Reaches(w, cxm, czm)) continue;
                        float target = Generate(w.Position.X, w.Position.Z);
                        for (int j = 0; j < Side; j++)
                        {
                            float z = z0 + j * WorldLayout.CellSize;
                            for (int i = 0; i < Side; i++)
                            {
                                float k = Wrecks.FlattenWeight(w, x0 + i * WorldLayout.CellSize, z);
                                if (k <= 0f) continue;
                                ref float hh = ref h[j * Side + i];
                                hh += (target - hh) * k;
                            }
                        }
                    }
                }
            }
        }

        private static bool Reaches(Wreck w, float cxm, float czm)
        {
            float reach = Wrecks.FlattenReach(w) + WorldLayout.ChunkSize * 0.75f;
            return MathF.Abs(w.Position.X - cxm) <= reach && MathF.Abs(w.Position.Z - czm) <= reach;
        }

        /// <summary>One corner's height, worked out on its own: the same sums, in the same order, as <see cref="Fill"/>.</summary>
        private float Point(int i, int j, int cx, int cz)
        {
            float x = i * WorldLayout.CellSize, z = j * WorldLayout.CellSize;
            float h = Generate(x, z);
            float x0 = cx * WorldLayout.ChunkSize, z0 = cz * WorldLayout.ChunkSize;
            float cxm = x0 + WorldLayout.ChunkSize * 0.5f, czm = z0 + WorldLayout.ChunkSize * 0.5f;
            int rx = WorldLayout.RegionOf(cxm), rz = WorldLayout.RegionOf(czm);
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    List<Wreck> wrecks = _wrecksIn(rx + dx, rz + dz);
                    for (int n = 0; n < wrecks.Count; n++)
                    {
                        Wreck w = wrecks[n];
                        if (!Reaches(w, cxm, czm)) continue;
                        float k = Wrecks.FlattenWeight(w, x0 + (i - cx * WorldLayout.ChunkCells) * WorldLayout.CellSize, z0 + (j - cz * WorldLayout.ChunkCells) * WorldLayout.CellSize);
                        if (k <= 0f) continue;
                        float target = Generate(w.Position.X, w.Position.Z);
                        h += (target - h) * k;
                    }
                }
            }
            return h;
        }

        /// <summary>The terrain shape. Deterministic for a given seed.</summary>
        private float Generate(float x, float z)
        {
            static float S(float a, float b, float t) => WorldLayout.SmoothStep(a, b, t);
            float px = WorldLayout.ProfileX(x, z);

            // Overall profile: falls away towards the deep through the zones.
            float h = -11f;
            h -= 6f * S(-20f, WorldLayout.KelpStartX, px);
            h -= 20f * S(WorldLayout.KelpStartX, WorldLayout.WreckStartX, px);
            h -= 32f * S(WorldLayout.WreckStartX, WorldLayout.CliffStartX - 3f, px);
            h -= 68f * S(WorldLayout.CliffStartX - 3f, WorldLayout.AbyssStartX, px);
            h -= 22f * S(WorldLayout.AbyssStartX, WorldLayout.AbyssFloorX, px);

            // Behind the boat the reef rises and falls in broad shoals; far out the abyss
            // floor rolls in long swells.
            float west = 1f - S(-60f, 0f, px);
            h += (Noise.Fbm(x * 0.007f, z * 0.007f, _seed + 61, 2) - 0.5f) * 10f * west;
            float deep = S(WorldLayout.AbyssFloorX - 40f, WorldLayout.AbyssFloorX + 80f, px);
            h += (Noise.Fbm(x * 0.006f, z * 0.006f, _seed + 67, 2) - 0.5f) * 40f * deep;

            // Rolling noise, rougher the deeper you go.
            float rough = 2.5f + 6.5f * S(0f, WorldLayout.AbyssStartX, px);
            h += (Noise.Fbm(x * 0.022f, z * 0.022f, _seed, 4) - 0.5f) * 2f * rough;
            h += (Noise.Ridged(x * 0.07f, z * 0.07f, _seed + 31, 2) - 0.35f) * 1.6f;

            // Reef bommies: rounded coral heads poking up in the shallows.
            float reef = 1f - S(WorldLayout.KelpStartX - 20f, WorldLayout.KelpStartX + 10f, px);
            float bump = Noise.Value(x * 0.09f, z * 0.09f, _seed + 77);
            h += MathF.Max(0f, bump - 0.62f) * 14f * reef;

            // Winding trenches across the wreck plain.
            float inTrench = S(WorldLayout.WreckStartX + 10f, WorldLayout.WreckStartX + 40f, px) * (1f - S(WorldLayout.CliffStartX - 30f, WorldLayout.CliffStartX, px));
            if (inTrench > 0f)
            {
                float dz = WorldLayout.TrenchDistance(x, z, _seed) / 11f;
                h -= 16f * MathF.Exp(-dz * dz) * inTrench;
            }

            return MathF.Min(h, -2.5f);
        }
    }
}
