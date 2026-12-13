using System;
using DeepContract.Game.Loot;

namespace DeepContract.Game.Company
{
    /// <summary>
    /// What the Company wants from you this time: a salvage quota to meet within a few
    /// days, plus specific target items worth a bonus. Each contract you survive is
    /// followed by a harder one at a new dive site.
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
        /// <summary>Paid (and counted towards the quota) when the targets are all handed in.</summary>
        public int TargetBonus;

        public bool QuotaMet => Deposited >= Quota;
        public bool TargetsDone => TargetsDeposited >= TargetsRequired;
        /// <summary>1 on the first day of the contract.</summary>
        public int Day => DaysTotal - DaysLeft + 1;

        /// <summary>Targets get deeper and rarer as you go.</summary>
        private static readonly string[] Targets = { "ship_bell", "sextant", "gold_bar", "flight_recorder", "idol", "pearl" };

        public const int DaysPerContract = 3;

        /// <summary>The terms of contract <paramref name="number"/> (1-based). Quotas grow ~45% each time.</summary>
        public static Contract For(int number)
        {
            number = Math.Max(1, number);
            float quota = 600f * MathF.Pow(1.45f, number - 1);
            return new Contract
            {
                Number = number,
                Quota = (int)MathF.Round(quota / 50f) * 50,
                DaysTotal = DaysPerContract,
                DaysLeft = DaysPerContract,
                Target = ItemCatalog.Get(Targets[Math.Min(number - 1, Targets.Length - 1)]),
                TargetsRequired = number >= 3 ? 2 : 1,
                TargetBonus = 150 + 75 * (number - 1),
            };
        }

        public static Contract First() => For(1);
    }
}
