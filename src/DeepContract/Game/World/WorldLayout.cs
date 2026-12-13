using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.World
{
    /// <summary>The depth zones a dive passes through, shallow to deep.</summary>
    public enum Zone { Reef, Kelp, Wreck, Cliff, Abyss }

    /// <summary>
    /// Fixed layout of a dive site. The boat sits over a shallow reef at the origin and
    /// the seabed falls away along +X: reef → kelp forest → wreck plain → cliff → abyss.
    /// Canyon walls along ±Z keep divers inside the site.
    /// </summary>
    public static class WorldLayout
    {
        public const float MinX = -96f;
        public const float MaxX = 416f;
        public const float MinZ = -128f;
        public const float MaxZ = 128f;

        /// <summary>Heightmap cell size in metres.</summary>
        public const float CellSize = 2f;
        /// <summary>Cells per chunk side (one chunk = one draw call).</summary>
        public const int ChunkCells = 16;

        public static readonly int CellsX = (int)((MaxX - MinX) / CellSize);
        public static readonly int CellsZ = (int)((MaxZ - MinZ) / CellSize);

        /// <summary>Where along X each zone begins.</summary>
        public const float KelpStartX = 40f;
        public const float WreckStartX = 150f;
        public const float CliffStartX = 258f;
        public const float AbyssStartX = 300f;

        /// <summary>Where the boat floats, and where divers start.</summary>
        public static readonly Vector3 BoatPosition = new Vector3(0f, 0f, 0f);

        public static Zone ZoneAt(float x)
        {
            if (x < KelpStartX) return Zone.Reef;
            if (x < WreckStartX) return Zone.Kelp;
            if (x < CliffStartX) return Zone.Wreck;
            if (x < AbyssStartX) return Zone.Cliff;
            return Zone.Abyss;
        }

        public static string ZoneName(Zone zone) => zone switch
        {
            Zone.Reef => "Shallow Reef",
            Zone.Kelp => "Kelp Forest",
            Zone.Wreck => "Wreck Plain",
            Zone.Cliff => "The Drop",
            _ => "Abyss",
        };

        internal static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }
}
