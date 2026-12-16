using System;
using DeepContract.Game.World;

namespace DeepContract.Game.Company
{
    /// <summary>One place the boat could sail to for the next shift.</summary>
    public sealed class CourseOption
    {
        public SiteInfo Site;
        public string Name = "";
        /// <summary>Which way the deep water lies from the anchorage.</summary>
        public string Heading = "";
        public string Anchorage = "";
        public string Salvage = "";
        public string Danger = "";
        public string Blurb = "";
    }

    /// <summary>
    /// Steering the boat: each evening the helm offers three dive sites for the next day,
    /// each a new seed (so new seabed, wrecks, salvage and creatures). What each is like
    /// follows from its seed, so the whole crew sees the same three.
    /// </summary>
    public static class Course
    {
        public const int Count = 3;

        private static readonly string[] First =
        {
            "Widow's", "Cutter", "Halloway", "Grey", "Sunken", "Bellwether", "Marrow", "Lantern", "Pale",
            "Saltmarsh", "Hollow", "Quiet", "Black Tide", "Mercer's", "Gannet", "Ironside", "Fathom", "Drowned",
        };
        private static readonly string[] Second =
        {
            "Shelf", "Bank", "Reach", "Sound", "Shoal", "Ledge", "Flats", "Deep", "Narrows", "Spit", "Gully", "Rise",
        };

        /// <summary>Tomorrow's three choices, from today's site.</summary>
        public static CourseOption[] Options(int siteSeed)
        {
            var options = new CourseOption[Count];
            for (int k = 0; k < Count; k++)
            {
                int seed = Hash(siteSeed, 0x51 + k * 7919) & 0x7fffffff;
                options[k] = Describe(seed);
            }
            return options;
        }

        /// <summary>Which of the options the boat goes to if nobody picks: one of them, at random.</summary>
        public static int DefaultChoice(int siteSeed) => (int)((uint)Hash(siteSeed, 0x3D) % Count);

        public static CourseOption Describe(int seed)
        {
            SiteInfo s = WorldLayout.Describe(seed);
            var rng = new SeededRandom(seed ^ 0x2C0);
            string name = First[rng.RangeInt(0, First.Length)] + " " + Second[rng.RangeInt(0, Second.Length)];
            string salvage = s.Richness >= 1.22f ? "Rich" : s.Richness >= 1.05f ? "Fair" : "Picked over";
            // How close the dangerous water is: the wreck plain, and the drop beyond it.
            float toWrecks = WorldLayout.WreckStartX - s.Shift, toDrop = WorldLayout.CliffStartX - s.Shift;
            string danger = toDrop < 150f ? "High" : toDrop < 230f ? "Moderate" : "Low";
            string blurb = s.Shift < 0f
                ? $"A quiet anchorage well back on the reef. The deep is a long swim {WorldLayout.CompassName(s.Angle)}, but what's out there is worth more for it."
                : toWrecks < 40f
                    ? $"Anchored at the edge of the wreck plain. The drop is only {MathF.Round(toDrop / 10f) * 10f:0} m {WorldLayout.CompassName(s.Angle)}. Bring a light."
                    : $"Over the {WorldLayout.ZoneName(s.Anchorage).ToLowerInvariant()}. The wrecks begin about {MathF.Max(10f, MathF.Round(toWrecks / 10f) * 10f):0} m {WorldLayout.CompassName(s.Angle)}.";
            return new CourseOption
            {
                Site = s,
                Name = name,
                Heading = WorldLayout.CompassName(s.Angle),
                Anchorage = WorldLayout.ZoneName(s.Anchorage),
                Salvage = salvage,
                Danger = danger,
                Blurb = blurb,
            };
        }

        private static int Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 0x9E3779B1u ^ (uint)b * 0x85EBCA77u;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (int)h;
            }
        }
    }
}
