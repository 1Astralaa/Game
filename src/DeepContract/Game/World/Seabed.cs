using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.World
{
    /// <summary>
    /// The seabed heightmap: generated from noise once per dive, then used both to build
    /// the low-poly terrain meshes and for collision (<see cref="HeightAt"/> matches the
    /// rendered triangles exactly).
    /// </summary>
    public sealed class Seabed
    {
        private readonly float[] _heights;   // (CellsX + 1) * (CellsZ + 1)
        private readonly int _stride;
        private readonly int _seed;

        /// <param name="wrecks">Wreck sites whose ground gets levelled (may be null).</param>
        public Seabed(int seed, System.Collections.Generic.List<Wreck> wrecks = null)
        {
            _seed = seed;
            _stride = WorldLayout.CellsX + 1;
            _heights = new float[_stride * (WorldLayout.CellsZ + 1)];
            for (int j = 0; j <= WorldLayout.CellsZ; j++)
            {
                float z = WorldLayout.MinZ + j * WorldLayout.CellSize;
                for (int i = 0; i <= WorldLayout.CellsX; i++)
                {
                    float x = WorldLayout.MinX + i * WorldLayout.CellSize;
                    _heights[j * _stride + i] = Generate(x, z);
                }
            }
            if (wrecks != null)
                foreach (var w in wrecks) Flatten(w);
        }

        /// <summary>Levels the ground under a wreck to the height at its centre.</summary>
        private void Flatten(Wreck w)
        {
            float target = Generate(w.Position.X, w.Position.Z);
            for (int j = 0; j <= WorldLayout.CellsZ; j++)
            {
                float z = WorldLayout.MinZ + j * WorldLayout.CellSize;
                if (MathF.Abs(z - w.Position.Z) > w.Length + 20f) continue;
                for (int i = 0; i <= WorldLayout.CellsX; i++)
                {
                    float x = WorldLayout.MinX + i * WorldLayout.CellSize;
                    if (MathF.Abs(x - w.Position.X) > w.Length + 20f) continue;
                    float k = Wrecks.FlattenWeight(w, x, z);
                    if (k <= 0f) continue;
                    ref float h = ref _heights[j * _stride + i];
                    h += (target - h) * k;
                }
            }
        }

        /// <summary>Height of grid corner (i, j).</summary>
        public float Corner(int i, int j) => _heights[j * _stride + i];

        /// <summary>Which diagonal splits cell (i, j); varied per cell for a less regular look.</summary>
        public bool FlipDiagonal(int i, int j) => (Noise.HashInt(i, j, 7, _seed) & 1) == 0;

        /// <summary>Seabed height at a world position, on the same triangles that are rendered.</summary>
        public float HeightAt(float x, float z)
        {
            float gx = (x - WorldLayout.MinX) / WorldLayout.CellSize;
            float gz = (z - WorldLayout.MinZ) / WorldLayout.CellSize;
            gx = Math.Clamp(gx, 0f, WorldLayout.CellsX - 0.0001f);
            gz = Math.Clamp(gz, 0f, WorldLayout.CellsZ - 0.0001f);
            int i = (int)gx, j = (int)gz;
            float u = gx - i, v = gz - j;
            float h00 = Corner(i, j), h10 = Corner(i + 1, j), h01 = Corner(i, j + 1), h11 = Corner(i + 1, j + 1);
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

        /// <summary>The terrain shape. Deterministic for a given seed.</summary>
        private float Generate(float x, float z)
        {
            static float S(float a, float b, float t) => WorldLayout.SmoothStep(a, b, t);

            // Overall profile: falls away along +X through the zones.
            float h = -11f;
            h -= 6f * S(-20f, WorldLayout.KelpStartX, x);
            h -= 20f * S(WorldLayout.KelpStartX, WorldLayout.WreckStartX, x);
            h -= 32f * S(WorldLayout.WreckStartX, WorldLayout.CliffStartX - 3f, x);
            h -= 68f * S(WorldLayout.CliffStartX - 3f, WorldLayout.AbyssStartX, x);
            h -= 22f * S(WorldLayout.AbyssStartX, WorldLayout.MaxX, x);

            // Rolling noise, rougher the deeper you go.
            float rough = 2.5f + 6.5f * S(0f, WorldLayout.AbyssStartX, x);
            h += (Noise.Fbm(x * 0.022f, z * 0.022f, _seed, 4) - 0.5f) * 2f * rough;
            h += (Noise.Ridged(x * 0.07f, z * 0.07f, _seed + 31, 2) - 0.35f) * 1.6f;

            // Reef bommies: rounded coral heads poking up in the shallows.
            float reef = 1f - S(WorldLayout.KelpStartX - 20f, WorldLayout.KelpStartX + 10f, x);
            float bump = Noise.Value(x * 0.09f, z * 0.09f, _seed + 77);
            h += MathF.Max(0f, bump - 0.62f) * 14f * reef;

            // A winding trench across the wreck plain.
            float trenchCentre = 28f * MathF.Sin(x * 0.021f + _seed * 0.37f) - 10f;
            float inTrench = S(WorldLayout.WreckStartX + 10f, WorldLayout.WreckStartX + 40f, x) * (1f - S(WorldLayout.CliffStartX - 30f, WorldLayout.CliffStartX, x));
            float dz = (z - trenchCentre) / 11f;
            h -= 16f * MathF.Exp(-dz * dz) * inTrench;

            // Canyon walls along the sides and the back, rising close to the surface.
            float wall = MathF.Max(S(84f, 126f, MathF.Abs(z)), S(-58f, -94f, x));
            float wallTop = -3f - Noise.Fbm(x * 0.05f, z * 0.05f, _seed + 5, 3) * 7f;
            h = h + (wallTop - h) * wall * wall;

            return MathF.Min(h, -2.5f);
        }
    }
}
