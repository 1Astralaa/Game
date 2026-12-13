using DeepContract.Game.Loot;

namespace DeepContract.Game.Company
{
    /// <summary>
    /// What the Company wants from you this time: a salvage quota to meet within a few
    /// days, plus a specific target item worth a bonus. Days and the end-of-contract
    /// review arrive with the full loop (Milestone 6).
    /// </summary>
    public sealed class Contract
    {
        public int Number = 1;
        public int Quota;
        public int DaysTotal;
        public int DaysLeft;
        /// <summary>Value of salvage handed in so far.</summary>
        public int Deposited;

        public ItemDef Target;
        public int TargetsRequired = 1;
        public int TargetsDeposited;
        /// <summary>Paid (and counted towards the quota) when the target is handed in.</summary>
        public int TargetBonus;

        public bool QuotaMet => Deposited >= Quota;
        public bool TargetsDone => TargetsDeposited >= TargetsRequired;

        public static Contract First() => new Contract
        {
            Number = 1,
            Quota = 600,
            DaysTotal = 3,
            DaysLeft = 3,
            Target = ItemCatalog.Get("ship_bell"),
            TargetsRequired = 1,
            TargetBonus = 150,
        };
    }
}
