using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.World
{
    /// <summary>The depth zones a dive passes through, shallow to deep.</summary>
    public enum Zone { Reef, Kelp, Wreck, Cliff, Abyss }

    /// <summary>
    /// Layout of a dive site. The sea has no edge: the seabed, wrecks, vents, salvage and
    /// creatures are generated region by region as divers swim into them. The boat sits
    /// over a shallow reef at the origin; heading east (+X) the seabed falls away through
    /// reef → kelp forest → wreck plain → the drop → an abyss that never ends. West stays
    /// shallow reef. The zone borders wander north and south so they aren't straight lines.
    /// </summary>
    public static class WorldLayout
    {
        /// <summary>Heightmap cell size in metres.</summary>
        public const float CellSize = 2f;
        /// <summary>Cells per chunk side (one chunk = one draw call).</summary>
        public const int ChunkCells = 16;
        public const float ChunkSize = CellSize * ChunkCells;
        /// <summary>Side of a region: the unit wrecks, vents, salvage and creatures are planned in.</summary>
        public const float RegionSize = 128f;
        public const int ChunksPerRegion = (int)(RegionSize / ChunkSize);

        /// <summary>Where along the profile each zone begins (see <see cref="ProfileX"/>).</summary>
        public const float KelpStartX = 40f;
        public const float WreckStartX = 150f;
        public const float CliffStartX = 258f;
        public const float AbyssStartX = 300f;
        /// <summary>Where the abyss floor stops getting deeper.</summary>
        public const float AbyssFloorX = 416f;

        /// <summary>Where the boat floats, and where divers start.</summary>
        public static readonly Vector3 BoatPosition = new Vector3(0f, 0f, 0f);

        /// <summary>
        /// How far "east" a point is for the purpose of depth and zones: its X, bent by a
        /// slow wave along Z so the zone borders meander. Zero offset at Z = 0 (the boat).
        /// </summary>
        public static float ProfileX(float x, float z)
            => x + 26f * MathF.Sin(z * 0.011f) + 14f * (MathF.Sin(z * 0.027f + 1.3f) - 0.9635582f);

        public static Zone ZoneAtProfile(float px)
        {
            if (px < KelpStartX) return Zone.Reef;
            if (px < WreckStartX) return Zone.Kelp;
            if (px < CliffStartX) return Zone.Wreck;
            if (px < AbyssStartX) return Zone.Cliff;
            return Zone.Abyss;
        }

        public static Zone ZoneAt(float x, float z) => ZoneAtProfile(ProfileX(x, z));

        public static string ZoneName(Zone zone) => zone switch
        {
            Zone.Reef => "Shallow Reef",
            Zone.Kelp => "Kelp Forest",
            Zone.Wreck => "Wreck Plain",
            Zone.Cliff => "The Drop",
            _ => "Abyss",
        };

        /// <summary>
        /// Distance across Z from the nearest of the trenches that wind over the wreck plain
        /// (they repeat every 220 m north to south).
        /// </summary>
        public static float TrenchDistance(float x, float z, int seed)
        {
            float centre = 28f * MathF.Sin(x * 0.021f + seed * 0.37f) - 10f;
            float d = z - centre;
            d -= MathF.Floor(d / 220f + 0.5f) * 220f;
            return MathF.Abs(d);
        }

        public static int RegionOf(float v) => (int)MathF.Floor(v / RegionSize);
        public static int ChunkOf(float v) => (int)MathF.Floor(v / ChunkSize);
        public static long Key(int a, int b) => ((long)a << 32) | (uint)b;

        internal static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }
}
