using DeepContract.Game.Oxygen;

namespace DeepContract.Game.Company
{
    /// <summary>
    /// The diver's standing with Nereid Biogenics: research points to spend at the boat's
    /// field station, the gear bought with them (kept from day to day), lifetime records,
    /// and today's survey. Saved in the browser as the diver's profile.
    /// </summary>
    public sealed class RunState
    {
        public const int StartingResearch = 150;

        /// <summary>Research points (RP): earned by uploading scans and logs and cataloguing finds; spent on gear.</summary>
        public int Credits = StartingResearch;
        /// <summary>Today's ocean and its orders.</summary>
        public DailySurvey Survey = DailySurvey.For(DailySurvey.TodayKey());
        /// <summary>Upgrades owned, indexed like <see cref="ShopCatalog.All"/>.</summary>
        public readonly bool[] Owned = new bool[ShopCatalog.All.Length];
        /// <summary>Lifetime research earned.</summary>
        public int TotalEarned;

        // ---- Lifetime records ----
        public int SiteSeed;
        public int DaysDived;
        public int Deaths;
        public float Deepest;
        public int Expeditions;
        public string StartedOn = "";

        /// <summary>A brand-new diver.</summary>
        public void Reset(int siteSeed)
        {
            Credits = StartingResearch;
            System.Array.Clear(Owned);
            TotalEarned = 0;
            SiteSeed = siteSeed;
            DaysDived = Deaths = Expeditions = 0;
            Deepest = 0f;
            StartedOn = DailySurvey.TodayKey();
        }

        /// <summary>How restless the wildlife is: busier the longer you've been diving (1–4).</summary>
        public int Danger => 1 + System.Math.Min(3, DaysDived / 3);

        public bool Owns(string id)
        {
            int i = ShopCatalog.IndexOf(id);
            return i >= 0 && Owned[i];
        }

        /// <summary>The diver's gear with every owned upgrade applied.</summary>
        public DiveGear BuildGear()
        {
            var gear = DiveGear.Standard();
            for (int i = 0; i < ShopCatalog.All.Length; i++)
                if (Owned[i]) ShopCatalog.All[i].Apply?.Invoke(gear);
            return gear;
        }

        /// <summary>Why an item can't be bought right now, or null if it can.</summary>
        public string CannotBuy(int index, bool handsFree)
        {
            ShopItem s = ShopCatalog.All[index];
            if (s.Kind == ShopKind.Upgrade && Owned[index]) return "Owned";
            if (s.Requires != null && !Owns(s.Requires)) return s.NeedsText;
            if (Credits < s.Price) return "Not enough RP";
            if (s.Kind == ShopKind.Item && !handsFree) return "Hands full";
            return null;
        }

        /// <summary>Adds research to the profile (and today's tally).</summary>
        public void Earn(int amount)
        {
            Credits += amount;
            TotalEarned += amount;
            Survey.ResearchToday += amount;
        }

        /// <summary>Catalogues a find handed in at the boat. Returns any order bonus it completed.</summary>
        public int Deposit(Loot.WorldItem item)
        {
            Earn(item.Value);
            if (item.Def == Survey.Target && !Survey.TargetsDone) Survey.TargetsDeposited++;
            return CompleteOrders(null);
        }

        /// <summary>Pays for any survey orders just completed. Returns the total paid.</summary>
        public int CompleteOrders(System.Collections.Generic.List<string> completed)
        {
            int reward = Survey.Refresh(completed);
            if (reward > 0) Earn(reward);
            return reward;
        }
    }
}
