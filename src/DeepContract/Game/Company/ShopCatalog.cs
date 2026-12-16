using DeepContract.Game.Oxygen;

namespace DeepContract.Game.Company
{
    public enum ShopKind
    {
        /// <summary>Bought once; changes your gear for the rest of the run.</summary>
        Upgrade,
        /// <summary>An item put in your hands (needs a free slot).</summary>
        Item,
    }

    /// <summary>Something the boat terminal sells.</summary>
    public sealed class ShopItem
    {
        public string Id;
        public string Name;
        public string Blurb;
        public int Price;
        public ShopKind Kind;
        /// <summary>Upgrade that must be owned first (or null).</summary>
        public string Requires;
        /// <summary>Item handed over (for <see cref="ShopKind.Item"/>).</summary>
        public string ItemId;
        /// <summary>How an upgrade changes the diver's gear.</summary>
        public System.Action<DiveGear> Apply;
        /// <summary>"Needs Large Tank" etc., built once.</summary>
        public string NeedsText;
    }

    /// <summary>The terminal's stock list. Prices and effects all live here.</summary>
    public static class ShopCatalog
    {
        public static readonly ShopItem[] All =
        {
            new ShopItem { Id = "torch", Name = "Dive Torch", Kind = ShopKind.Upgrade, Price = 80,
                Blurb = "A head torch (F). Lights the dark, and lets everything down there see you. Battery charges at the boat.", Apply = g => g.HasTorch = true },
            new ShopItem { Id = "tank_large", Name = "Large Tank", Kind = ShopKind.Upgrade, Price = 300,
                Blurb = "180 s of air instead of 120.", Apply = g => g.TankSeconds = System.MathF.Max(g.TankSeconds, 180f) },
            new ShopItem { Id = "tank_deep", Name = "Deep-Sea Tank", Kind = ShopKind.Upgrade, Price = 700, Requires = "tank_large",
                Blurb = "240 s of air. For divers with ambition and no family.", Apply = g => g.TankSeconds = System.MathF.Max(g.TankSeconds, 240f) },
            new ShopItem { Id = "rebreather", Name = "Rebreather", Kind = ShopKind.Upgrade, Price = 550,
                Blurb = "Recycles your exhaled air: everything uses 35% less.", Apply = g => g.BreathingEfficiency *= 0.65f },
            new ShopItem { Id = "suit", Name = "Reinforced Suit", Kind = ShopKind.Upgrade, Price = 450,
                Blurb = "Rated to 175 m. The abyss floor is about 160 m.", Apply = g => g.DepthRating = System.MathF.Max(g.DepthRating, 175f) },
            new ShopItem { Id = "battery", Name = "Lithium Torch Cell", Kind = ShopKind.Upgrade, Price = 150, Requires = "torch",
                Blurb = "Torch lasts 10 minutes instead of 5.", Apply = g => g.TorchBatterySeconds = System.MathF.Max(g.TorchBatterySeconds, 600f) },
            new ShopItem { Id = "basket", Name = "Winch Basket", Kind = ShopKind.Upgrade, Price = 250,
                Blurb = "Hangs off the A-frame at the stern. Take it down, fill it, send it up. Paid on arrival." },
            new ShopItem { Id = "belt", Name = "Tool Belt", Kind = ShopKind.Upgrade, Price = 120,
                Blurb = "An extra slot at your side for tools (key 5). Keeps your hands free for salvage. The whole crew gets one." },
            new ShopItem { Id = "belt2", Name = "Tool Belt II", Kind = ShopKind.Upgrade, Price = 260, Requires = "belt",
                Blurb = "A second tool slot on the belt (key 6). More pouches, same dignity." },
            new ShopItem { Id = "canister", Name = "Spare O2 Canister", Kind = ShopKind.Item, ItemId = "canister", Price = 60,
                Blurb = "+45 s of air. Use it from your hands. Single use, like you." },
            new ShopItem { Id = "flares", Name = "Flares (3)", Kind = ShopKind.Item, ItemId = "flares", Price = 35,
                Blurb = "Throw with Use. 30 s of red light. Scares most things. Not the big one." },
            new ShopItem { Id = "noise_maker", Name = "Noise-maker", Kind = ShopKind.Item, ItemId = "noise_maker", Price = 45,
                Blurb = "Throw it away from you; it clanks for 15 s. Things that hunt by ear will go and look." },
            new ShopItem { Id = "sonar", Name = "Sonar Pinger", Kind = ShopKind.Item, ItemId = "sonar", Price = 150,
                Blurb = "Shows salvage, vents and creatures within 60 m for a few seconds. Very loud." },
            new ShopItem { Id = "harpoon", Name = "Stun Harpoon", Kind = ShopKind.Item, ItemId = "harpoon", Price = 300,
                Blurb = "3 shots, 14 m, stuns for 6 s. Recharges at the boat. Some things don't stun." },
            new ShopItem { Id = "scooter", Name = "DPV Scooter", Kind = ShopKind.Item, ItemId = "scooter", Price = 400,
                Blurb = "Hold Use to be dragged along at 7 m/s. 90 s battery, charges at the boat." },
        };

        static ShopCatalog()
        {
            foreach (var s in All)
                if (s.Requires != null) s.NeedsText = "Needs " + All[IndexOf(s.Requires)].Name;
        }

        public static int IndexOf(string id)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].Id == id) return i;
            return -1;
        }
    }
}
