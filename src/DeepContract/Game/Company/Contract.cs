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

        /// <summary>
        /// The terms of contract <paramref name="number"/> (1-based). Each contract starts again
        /// from $0 handed in, and the quota climbs steadily: $600, $825, $1,075, $1,350, $1,650...
        /// (+$225 for the second, then $25 more on top of that each time).
        /// </summary>
        public static Contract For(int number)
        {
            number = Math.Max(1, number);
            int k = number - 1;
            float quota = 600f + 225f * k + 12.5f * k * (k - 1);
            return new Contract
            {
                Number = number,
                Quota = (int)MathF.Round(quota / 25f) * 25,
                DaysTotal = DaysPerContract,
                DaysLeft = DaysPerContract,
                Target = ItemCatalog.Get(Targets[Math.Min(number - 1, Targets.Length - 1)]),
                TargetsRequired = number >= 3 ? 2 : 1,
                TargetBonus = 150 + 75 * (number - 1),
            };
        }

        /// <summary>Share of anything handed in above the quota that's paid again as an overtime bonus at the review.</summary>
        public const float OvertimeShare = 1f / 3f;

        /// <summary>The overtime bonus for what's been handed in.</summary>
        public int Overtime => Math.Max(0, (int)((Deposited - Quota) * OvertimeShare));

        /// <summary>Paid at the review for each day of the contract left unused (a share of the quota).</summary>
        public const float EarlyShare = 0.15f;

        /// <summary>The early-finish bonus: the contract closes the evening the quota is met.</summary>
        public int EarlyBonus => QuotaMet ? DaysLeft * (int)MathF.Round(Quota * EarlyShare / 25f) * 25 : 0;

        /// <summary>The contract closes at the end of the day: quota met, or out of days.</summary>
        public bool ClosesTonight => QuotaMet || DaysLeft <= 0;

        public static Contract First() => For(1);
    }
}
