using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.World;

namespace DeepContract.Game.Loot
{
    public enum ItemCategory { Salvage, Tool }

    /// <summary>What a tool does when you use it.</summary>
    public enum ToolKind { None, Canister, Scooter, Basket, Flare, NoiseMaker, Harpoon, Sonar }

    /// <summary>How an item's mesh is built (see <see cref="ItemMeshes"/>).</summary>
    public enum ItemShape { Box, Barrel, Bell, Porthole, Bar, Amphora, Flat, Blob, Idol, Bottle, Propeller, Cage, Scooter, Canister, Sextant, Recorder, FlarePack, Harpoon, Sonar }

    [Flags]
    public enum ZoneMask
    {
        None = 0,
        Reef = 1 << Zone.Reef,
        Kelp = 1 << Zone.Kelp,
        Wreck = 1 << Zone.Wreck,
        Cliff = 1 << Zone.Cliff,
        Abyss = 1 << Zone.Abyss,
        /// <summary>Only found inside wrecks.</summary>
        InWrecks = 1 << 8,
        /// <summary>Nereid equipment: found inside the abandoned labs.</summary>
        InLabs = 1 << 9,
    }

    /// <summary>
    /// Everything about a kind of item that doesn't change between copies. Salvage is
    /// sold to the Company; tools are bought from it.
    /// </summary>
    public sealed class ItemDef
    {
        public int Index;
        public string Id;
        public string Name;
        public ItemCategory Category;
        public ToolKind Tool;
        public ItemShape Shape;
        public int MinValue;
        public int MaxValue;
        public float WeightKg;
        /// <summary>Rough size in metres (x across, y up, z depth). The item rests on y = 0.</summary>
        public Vector3 Size;
        public Color Color;
        public Color Accent;
        /// <summary>Where it turns up, and how often relative to others there.</summary>
        public ZoneMask Zones;
        public float Rarity = 1f;
        /// <summary>Only found at least this far from the boat (metres): the rewards for going a long way out.</summary>
        public float MinDistance;
        /// <summary>Uses (flares, harpoon shots) a tool holds when full; 1 for everything else.</summary>
        public int MaxCharge = 1;
        /// <summary>Tools that count uses rather than a battery show a number instead of a bar.</summary>
        public bool CountsUses;
        private string[] _countNames;

        /// <summary>"Flares ×2" etc., cached so the HUD never allocates.</summary>
        public string NameWithCount(int n)
        {
            if (!CountsUses) return Name;
            _countNames ??= new string[MaxCharge + 1];
            n = Math.Clamp(n, 0, MaxCharge);
            return _countNames[n] ??= $"{Name} ×{n}";
        }

        public bool IsSalvage => Category == ItemCategory.Salvage;
        public float HalfHeight => Size.Y * 0.5f;
    }

    /// <summary>
    /// The item tables. Values climb with depth; so does weight, mostly. Edit freely:
    /// nothing else hard-codes these numbers.
    /// </summary>
    public static class ItemCatalog
    {
        public static readonly ItemDef[] All =
        {
            // ---- Shallow reef: light, cheap, plentiful ----
            S("sunglasses", "Designer Sunglasses", ItemShape.Flat, 8, 22, 0.3f, new Vector3(0.16f, 0.05f, 0.06f), new Color(30, 30, 34), new Color(200, 170, 60), ZoneMask.Reef, 1.2f),
            S("phone", "Waterlogged Phone", ItemShape.Flat, 15, 40, 0.4f, new Vector3(0.09f, 0.02f, 0.17f), new Color(40, 44, 52), new Color(90, 140, 200), ZoneMask.Reef | ZoneMask.Kelp, 1f),
            S("conch", "Perfect Conch", ItemShape.Blob, 12, 30, 1.2f, new Vector3(0.3f, 0.2f, 0.22f), new Color(236, 190, 160), new Color(250, 220, 200), ZoneMask.Reef, 1f),
            S("dive_watch", "Dive Watch", ItemShape.Porthole, 30, 65, 0.3f, new Vector3(0.09f, 0.03f, 0.09f), new Color(180, 184, 190), new Color(30, 60, 120), ZoneMask.Reef | ZoneMask.Kelp, 0.6f),

            // ---- Kelp forest ----
            S("lobster_trap", "Lobster Trap", ItemShape.Cage, 40, 80, 8f, new Vector3(0.8f, 0.45f, 0.55f), new Color(140, 104, 62), new Color(220, 80, 40), ZoneMask.Kelp, 1f),
            S("amphora", "Amphora", ItemShape.Amphora, 55, 120, 6f, new Vector3(0.36f, 0.75f, 0.36f), new Color(176, 98, 58), new Color(70, 40, 30), ZoneMask.Kelp | ZoneMask.Wreck, 0.8f),
            S("outboard_prop", "Outboard Propeller", ItemShape.Propeller, 35, 70, 7f, new Vector3(0.6f, 0.15f, 0.6f), new Color(160, 160, 150), new Color(90, 90, 86), ZoneMask.Kelp | ZoneMask.Reef, 0.8f),
            S("bottle_message", "Message in a Bottle", ItemShape.Bottle, 20, 95, 1f, new Vector3(0.1f, 0.34f, 0.1f), new Color(70, 140, 100), new Color(232, 222, 190), ZoneMask.Kelp | ZoneMask.Reef, 0.7f),

            // ---- Wreck plain (mostly inside the wrecks) ----
            S("porthole", "Brass Porthole", ItemShape.Porthole, 80, 150, 9f, new Vector3(0.55f, 0.12f, 0.55f), new Color(184, 140, 60), new Color(90, 130, 150), ZoneMask.Wreck | ZoneMask.InWrecks, 1f),
            S("ship_bell", "Ship's Bell", ItemShape.Bell, 150, 260, 18f, new Vector3(0.5f, 0.6f, 0.5f), new Color(196, 150, 64), new Color(120, 90, 40), ZoneMask.InWrecks, 0.6f),
            S("cash_box", "Cash Box", ItemShape.Box, 90, 200, 5f, new Vector3(0.4f, 0.2f, 0.3f), new Color(60, 80, 70), new Color(200, 170, 60), ZoneMask.InWrecks, 0.9f),
            S("rum_crate", "Crate of Rum", ItemShape.Box, 60, 125, 12f, new Vector3(0.6f, 0.45f, 0.45f), new Color(128, 92, 52), new Color(60, 40, 24), ZoneMask.Wreck | ZoneMask.InWrecks, 1f),
            S("sextant", "Captain's Sextant", ItemShape.Sextant, 120, 185, 3f, new Vector3(0.3f, 0.3f, 0.1f), new Color(190, 150, 70), new Color(60, 60, 60), ZoneMask.InWrecks, 0.7f),

            // ---- The drop and the abyss: heavy money ----
            S("gold_bar", "Gold Bar", ItemShape.Bar, 250, 400, 12f, new Vector3(0.28f, 0.09f, 0.13f), new Color(236, 190, 60), new Color(255, 230, 120), ZoneMask.Cliff | ZoneMask.Abyss, 0.9f),
            S("flight_recorder", "Flight Recorder", ItemShape.Recorder, 300, 450, 10f, new Vector3(0.45f, 0.3f, 0.3f), new Color(240, 110, 30), new Color(30, 30, 30), ZoneMask.Abyss | ZoneMask.Cliff, 0.6f),
            S("idol", "Ancient Idol", ItemShape.Idol, 200, 480, 7f, new Vector3(0.25f, 0.55f, 0.25f), new Color(70, 110, 90), new Color(200, 60, 60), ZoneMask.Abyss, 0.7f),
            S("sealed_case", "Pressure-Sealed Case", ItemShape.Box, 200, 320, 8f, new Vector3(0.55f, 0.22f, 0.38f), new Color(150, 156, 164), new Color(244, 196, 48), ZoneMask.Cliff | ZoneMask.Abyss, 1f),
            S("pearl", "Abyssal Pearl", ItemShape.Blob, 350, 600, 2f, new Vector3(0.2f, 0.2f, 0.2f), new Color(220, 226, 236), new Color(180, 200, 240), ZoneMask.Abyss, 0.4f),
            // ---- Only far from the boat: a Nereid sample pod jettisoned in the evacuation, its beacon still pinging ----
            S("cargo_pod", "Nereid Sample Pod", ItemShape.Box, 320, 520, 16f, new Vector3(0.75f, 0.45f, 0.5f), new Color(244, 196, 48), new Color(40, 42, 48), ZoneMask.None, 0f),
            S("old_barrel", "Barrel of Something", ItemShape.Barrel, 70, 160, 22f, new Vector3(0.55f, 0.8f, 0.55f), new Color(90, 96, 60), new Color(200, 180, 40), ZoneMask.Wreck | ZoneMask.Cliff, 0.6f),

            // ---- More of everything (v0.18) ----
            S("snorkel_mask", "Lost Snorkel Mask", ItemShape.Flat, 6, 18, 0.4f, new Vector3(0.18f, 0.08f, 0.12f), new Color(40, 150, 190), new Color(220, 230, 235), ZoneMask.Reef, 1.1f),
            S("toy_robot", "Wind-up Toy Robot", ItemShape.Idol, 18, 45, 0.8f, new Vector3(0.14f, 0.26f, 0.12f), new Color(170, 176, 186), new Color(210, 50, 40), ZoneMask.Reef | ZoneMask.Kelp, 0.7f),
            S("flintlock", "Coral-Crusted Pistol", ItemShape.Bar, 70, 150, 2.5f, new Vector3(0.34f, 0.08f, 0.12f), new Color(110, 86, 70), new Color(214, 120, 120), ZoneMask.Kelp | ZoneMask.Wreck, 0.6f),
            S("brass_helmet", "Brass Diving Helmet", ItemShape.Bell, 170, 290, 16f, new Vector3(0.45f, 0.5f, 0.45f), new Color(200, 150, 70), new Color(120, 150, 160), ZoneMask.InWrecks, 0.55f),
            S("jewellery_box", "Jewellery Box", ItemShape.Box, 140, 250, 3f, new Vector3(0.3f, 0.16f, 0.22f), new Color(110, 40, 50), new Color(230, 200, 90), ZoneMask.InWrecks, 0.6f),
            S("statuette", "Bronze Statuette", ItemShape.Idol, 180, 310, 9f, new Vector3(0.2f, 0.5f, 0.2f), new Color(120, 96, 58), new Color(70, 150, 120), ZoneMask.Cliff | ZoneMask.Wreck, 0.6f),
            S("sat_fragment", "Satellite Fragment", ItemShape.Propeller, 260, 430, 14f, new Vector3(0.8f, 0.12f, 0.6f), new Color(200, 204, 210), new Color(50, 70, 160), ZoneMask.Cliff | ZoneMask.Abyss, 0.6f),
            // ---- Only a long way from the boat ----
            S("hard_drive", "Unmarked Hard Drive", ItemShape.Flat, 260, 420, 0.6f, new Vector3(0.15f, 0.03f, 0.11f), new Color(36, 38, 44), new Color(200, 40, 40), ZoneMask.Kelp | ZoneMask.Wreck | ZoneMask.Cliff | ZoneMask.Abyss | ZoneMask.InWrecks, 0.5f, 220f),
            S("meteorite", "Meteorite", ItemShape.Blob, 400, 720, 20f, new Vector3(0.4f, 0.32f, 0.36f), new Color(56, 50, 48), new Color(160, 220, 255), ZoneMask.Reef | ZoneMask.Kelp | ZoneMask.Wreck | ZoneMask.Cliff | ZoneMask.Abyss, 0.35f, 300f),
            S("crown", "Drowned Crown", ItemShape.Cage, 600, 950, 4f, new Vector3(0.26f, 0.18f, 0.26f), new Color(236, 196, 70), new Color(200, 30, 60), ZoneMask.InWrecks | ZoneMask.Abyss, 0.3f, 380f),

            // ---- Nereid Biogenics: left behind in the labs when the programme was abandoned ----
            S("specimen_jar", "Nereid Specimen Jar", ItemShape.Bottle, 90, 170, 2.5f, new Vector3(0.18f, 0.38f, 0.18f), new Color(120, 200, 180), new Color(230, 236, 240), ZoneMask.InLabs, 1.2f),
            S("data_core", "Nereid Data Core", ItemShape.Recorder, 150, 260, 3f, new Vector3(0.32f, 0.16f, 0.22f), new Color(40, 46, 58), new Color(70, 220, 210), ZoneMask.InLabs, 1f),
            S("sample_case", "Sealed Sample Case", ItemShape.Box, 140, 240, 7f, new Vector3(0.55f, 0.24f, 0.36f), new Color(214, 220, 226), new Color(40, 170, 170), ZoneMask.InLabs, 0.9f),
            S("prototype_regulator", "Prototype Regulator", ItemShape.Sonar, 120, 220, 3.5f, new Vector3(0.26f, 0.2f, 0.2f), new Color(200, 204, 210), new Color(30, 140, 160), ZoneMask.InLabs, 0.8f),
            S("mutagen_vial", "Mutagen Vial Rack", ItemShape.Canister, 200, 340, 1.5f, new Vector3(0.14f, 0.32f, 0.14f), new Color(160, 60, 200), new Color(220, 230, 236), ZoneMask.InLabs, 0.6f),
            S("nereid_badge", "Staff ID Badge", ItemShape.Flat, 40, 90, 0.2f, new Vector3(0.09f, 0.02f, 0.13f), new Color(236, 240, 244), new Color(30, 150, 160), ZoneMask.InLabs, 1.1f),
            S("lab_notebook", "Waterlogged Lab Notebook", ItemShape.Flat, 60, 120, 0.8f, new Vector3(0.2f, 0.04f, 0.26f), new Color(40, 90, 100), new Color(220, 214, 196), ZoneMask.InLabs, 1f),
            S("lantern_core", "LANTERN Photophore Core", ItemShape.Blob, 260, 420, 4f, new Vector3(0.26f, 0.26f, 0.26f), new Color(90, 240, 230), new Color(30, 60, 70), ZoneMask.InLabs, 0.45f, 160f),

            // ---- Tools (built at the field station) ----
            T("canister", "Spare O2 Canister", ToolKind.Canister, ItemShape.Canister, 2f, new Vector3(0.14f, 0.45f, 0.14f), new Color(244, 196, 48), new Color(40, 40, 40)),
            T("scooter", "DPV Scooter", ToolKind.Scooter, ItemShape.Scooter, 9f, new Vector3(0.9f, 0.3f, 0.3f), new Color(244, 196, 48), new Color(40, 40, 44)),
            T("basket", "Winch Basket", ToolKind.Basket, ItemShape.Cage, 4f, new Vector3(1.1f, 0.7f, 0.8f), new Color(244, 196, 48), new Color(60, 60, 60)),
            T("flares", "Flares", ToolKind.Flare, ItemShape.FlarePack, 1f, new Vector3(0.3f, 0.12f, 0.16f), new Color(200, 44, 34), new Color(244, 196, 48), 3, true),
            T("noise_maker", "Noise-maker", ToolKind.NoiseMaker, ItemShape.Canister, 1.5f, new Vector3(0.14f, 0.3f, 0.14f), new Color(60, 62, 70), new Color(244, 196, 48)),
            T("harpoon", "Stun Harpoon", ToolKind.Harpoon, ItemShape.Harpoon, 5f, new Vector3(1.2f, 0.18f, 0.14f), new Color(244, 196, 48), new Color(58, 62, 68), 3, true),
            T("sonar", "Sonar Pinger", ToolKind.Sonar, ItemShape.Sonar, 2.5f, new Vector3(0.3f, 0.22f, 0.22f), new Color(244, 196, 48), new Color(40, 140, 120)),
        };

        static ItemCatalog()
        {
            for (int i = 0; i < All.Length; i++) All[i].Index = i;
        }

        /// <summary>The lost cargo pods placed far out (see <c>ItemManager</c>).</summary>
        public static ItemDef CargoPod => _cargo ??= Get("cargo_pod");
        private static ItemDef _cargo;

        public static ItemDef Get(string id)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].Id == id) return All[i];
            throw new ArgumentException("Unknown item " + id);
        }

        private static ItemDef S(string id, string name, ItemShape shape, int min, int max, float kg, Vector3 size, Color c, Color accent, ZoneMask zones, float rarity, float minDistance = 0f) =>
            new ItemDef { Id = id, Name = name, Category = ItemCategory.Salvage, Shape = shape, MinValue = min, MaxValue = max, WeightKg = kg, Size = size, Color = c, Accent = accent, Zones = zones, Rarity = rarity, MinDistance = minDistance };

        private static ItemDef T(string id, string name, ToolKind tool, ItemShape shape, float kg, Vector3 size, Color c, Color accent, int maxCharge = 1, bool countsUses = false) =>
            new ItemDef { Id = id, Name = name, Category = ItemCategory.Tool, Tool = tool, Shape = shape, WeightKg = kg, Size = size, Color = c, Accent = accent, MaxCharge = maxCharge, CountsUses = countsUses };
    }
}
