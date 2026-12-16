using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.World
{
    /// <summary>The depth zones a dive passes through, shallow to deep.</summary>
    public enum Zone { Reef, Kelp, Wreck, Cliff, Abyss }

    /// <summary>
    /// Layout of a dive site. The sea has no edge: the seabed, wrecks, vents, salvage and
    /// creatures are generated region by region as divers swim into them. The boat sits
    /// at the origin; heading towards the deep (a direction that changes with every site,
    /// see <see cref="SetSite"/>) the seabed falls away through reef → kelp forest → wreck
    /// plain → the drop → an abyss that never ends. Behind the boat stays shallow reef. The
    /// zone borders wander so they aren't straight lines.
    /// </summary>
    /// <summary>A dive site in brief: which way the deep is, how far out the boat anchors, how rich it is.</summary>
    public readonly record struct SiteInfo(int Seed, float Angle, float Shift, float Richness)
    {
        /// <summary>The zone under the boat when it anchors here.</summary>
        public Zone Anchorage => WorldLayout.ZoneAtProfile(Shift);
    }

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

        // ---------- The site: which way the deep lies, and how far the boat is anchored out ----------

        /// <summary>Compass bearing of the deep water from the boat, radians (0 = +X).</summary>
        public static float DeepAngle { get; private set; }
        /// <summary>How far along the profile the boat is anchored (0 = over the shallow reef).</summary>
        public static float Shift { get; private set; }
        /// <summary>How much salvage the site has, as a multiplier on its worth (about 0.9–1.35).</summary>
        public static float Richness { get; private set; } = 1f;
        /// <summary>Unit vector (X, Z) towards the deep.</summary>
        public static Vector2 DeepDir { get; private set; } = Vector2.UnitX;

        /// <summary>The smallest and largest anchoring shift a site can have.</summary>
        public const float MinShift = -50f, MaxShift = 140f;

        /// <summary>Sets up the layout for a dive site. Everything else follows from the seed.</summary>
        public static void SetSite(int seed)
        {
            var info = Describe(seed);
            DeepAngle = info.Angle;
            Shift = info.Shift;
            Richness = info.Richness;
            DeepDir = new Vector2(MathF.Cos(DeepAngle), MathF.Sin(DeepAngle));
        }

        /// <summary>What a site with this seed is like, without building it (for the chart table).</summary>
        public static SiteInfo Describe(int seed)
        {
            var rng = new SeededRandom(seed ^ 0x5173);
            float angle = rng.Range(0f, MathF.PI * 2f);
            float shift = rng.Range(MinShift, MaxShift);
            float richness = rng.Range(0.9f, 1.2f) + 0.15f * Math.Clamp(shift / MaxShift, 0f, 1f);
            return new SiteInfo(seed, angle, shift, richness);
        }

        /// <summary>A point in the site's own frame: u towards the deep, v across.</summary>
        public static void ToSite(float x, float z, out float u, out float v)
        {
            Vector2 d = DeepDir;
            u = x * d.X + z * d.Y;
            v = -x * d.Y + z * d.X;
        }

        /// <summary>Back from the site's frame to the world.</summary>
        public static Vector2 FromSite(float u, float v)
        {
            Vector2 d = DeepDir;
            return new Vector2(u * d.X - v * d.Y, u * d.Y + v * d.X);
        }

        /// <summary>
        /// How far "out" a point is for the purpose of depth and zones: its distance towards
        /// the deep (plus the site's shift), bent by a slow wave across so the zone borders
        /// meander. The boat sits at exactly <see cref="Shift"/>.
        /// </summary>
        public static float ProfileX(float x, float z)
        {
            ToSite(x, z, out float u, out float v);
            return u + Shift + 26f * MathF.Sin(v * 0.011f) + 14f * (MathF.Sin(v * 0.027f + 1.3f) - 0.9635582f);
        }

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
            ToSite(x, z, out x, out z);
            float centre = 28f * MathF.Sin(x * 0.021f + seed * 0.37f) - 10f;
            float d = z - centre;
            d -= MathF.Floor(d / 220f + 0.5f) * 220f;
            return MathF.Abs(d);
        }

        public static int RegionOf(float v) => (int)MathF.Floor(v / RegionSize);
        public static int ChunkOf(float v) => (int)MathF.Floor(v / ChunkSize);
        public static long Key(int a, int b) => ((long)a << 32) | (uint)b;

        /// <summary>The compass name of a bearing (0 = +X = east, +Z = south).</summary>
        public static string CompassName(float angle)
        {
            // Compass degrees: 0 = north (-Z), 90 = east (+X).
            float deg = (MathHelper.ToDegrees(angle) + 90f) % 360f;
            if (deg < 0f) deg += 360f;
            string[] names = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            return names[(int)MathF.Round(deg / 45f) % 8];
        }

        internal static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
            return t * t * (3f - 2f * t);
        }
    }
}
