using Microsoft.Xna.Framework;

namespace DeepContract.Game.Creatures
{
    /// <summary>One of Nereid Biogenics' engineered lines, now loose in the wild.</summary>
    public sealed class StrainDef
    {
        public string Name = "";
        /// <summary>The project code it was filed under.</summary>
        public string Code = "";
        public string Note = "";
        /// <summary>Colour multiplier for its body.</summary>
        public Vector3 Tint = Vector3.One;
        /// <summary>Glow added to its body.</summary>
        public Vector3 Glow = Vector3.Zero;
        public float Scale = 1f;
        /// <summary>Research it's worth, as a multiple of the ordinary animal's.</summary>
        public float Worth = 2.5f;
    }

    /// <summary>
    /// The mutated strains. Any species can turn up as one of these: a tinted, glowing, or
    /// oversized version of itself, worth far more to scan. Index 0 is the ordinary animal.
    /// </summary>
    public static class Strains
    {
        public static readonly StrainDef[] All =
        {
            new StrainDef { Name = "Wild type", Code = "", Worth = 1f },
            new StrainDef
            {
                Name = "Lumen strain", Code = "NB-L7", Tint = new Vector3(0.55f, 1.05f, 1.1f), Glow = new Vector3(0.05f, 0.42f, 0.5f), Worth = 2.5f,
                Note = "Spliced with deep-sea photophores for Project LANTERN (underwater lighting without the electricity bill). It glows. It also attracts things that eat glowing things.",
            },
            new StrainDef
            {
                Name = "Gigas strain", Code = "NB-G2", Tint = new Vector3(0.85f, 0.8f, 0.75f), Scale = 1.6f, Worth = 3f,
                Note = "Growth-factor trial for Project HARVEST: twice the biomass, half the feed. The feed part did not work out.",
            },
            new StrainDef
            {
                Name = "Pallid strain", Code = "NB-P4", Tint = new Vector3(1.9f, 1.85f, 1.8f), Glow = new Vector3(0.08f, 0.08f, 0.09f), Worth = 2.5f,
                Note = "Pigment knockout used as a visual marker in the Thetis tanks. Easy to spot. Hard to forget.",
            },
            new StrainDef
            {
                Name = "Chimera strain", Code = "NB-X1", Tint = new Vector3(1.4f, 0.55f, 0.9f), Glow = new Vector3(0.22f, 0.02f, 0.12f), Scale = 1.15f, Worth = 4f,
                Note = "Unlicensed cross-species splice from the Galatea annex. Nereid's official position is that it does not exist.",
            },
        };

        /// <summary>Number of mutated strains (excluding the wild type).</summary>
        public static int Count => All.Length - 1;

        public static StrainDef Get(int strain) => All[strain < 0 || strain >= All.Length ? 0 : strain];
    }
}
