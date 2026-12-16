using DeepContract.Game.Oxygen;

namespace DeepContract.Game.Company
{
    /// <summary>Everything about the current run that outlives a single dive: money, upgrades, the contract.</summary>
    public sealed class RunState
    {
        public const int StartingCredits = 150;

        public int Credits = StartingCredits;
        public Contract Contract = Contract.First();
        /// <summary>Upgrades owned, indexed like <see cref="ShopCatalog.All"/>.</summary>
        public readonly bool[] Owned = new bool[ShopCatalog.All.Length];
        /// <summary>Lifetime earnings this run (for the review later).</summary>
        public int TotalEarned;

        // ---- Run statistics (shown on reviews and saved with best runs) ----
        /// <summary>Seed of the current contract's dive site.</summary>
        public int SiteSeed;
        public int ContractsCompleted;
        public int DaysDived;
        public int Deaths;
        public float Deepest;
        /// <summary><see cref="TotalEarned"/> when today's shift started.</summary>
        public int EarnedAtDayStart;
        public string StartedOn = "";
        /// <summary>Which of tomorrow's <see cref="Course"/> options the boat will sail to.</summary>
        public int CourseChoice;

        /// <summary>A fresh run: contract #1, starting money, no upgrades.</summary>
        public void Reset(int siteSeed)
        {
            Credits = StartingCredits;
            Contract = Contract.For(1);
            System.Array.Clear(Owned);
            TotalEarned = 0;
            SiteSeed = siteSeed;
            ContractsCompleted = DaysDived = Deaths = 0;
            Deepest = 0f;
            EarnedAtDayStart = 0;
            StartedOn = System.DateTime.Now.ToString("yyyy-MM-dd");
        }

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
            if (Credits < s.Price) return "Can't afford";
            if (s.Kind == ShopKind.Item && !handsFree) return "Hands full";
            return null;
        }

        /// <summary>Pays for salvage handed in. Returns the bonus paid, if this completed the target.</summary>
        public int Deposit(Loot.WorldItem item)
        {
            int bonus = 0;
            Credits += item.Value;
            TotalEarned += item.Value;
            Contract.Deposited += item.Value;
            if (item.Def == Contract.Target && !Contract.TargetsDone)
            {
                Contract.TargetsDeposited++;
                if (Contract.TargetsDone)
                {
                    bonus = Contract.TargetBonus;
                    Credits += bonus;
                    TotalEarned += bonus;
                    Contract.Deposited += bonus;
                }
            }
            return bonus;
        }
    }
}
