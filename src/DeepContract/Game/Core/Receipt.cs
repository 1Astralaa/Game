using System.Collections.Generic;

namespace DeepContract.Game.Core
{
    /// <summary>
    /// What the Company paid for one delivery (at the hatch, or by the winch basket):
    /// shown on the HUD as an itemised receipt with the quota before and after.
    /// </summary>
    public sealed class Receipt
    {
        public string Title = "";
        /// <summary>Who handed it in (co-op), or empty.</summary>
        public string By = "";
        public readonly List<(string Name, int Value)> Lines = new List<(string, int)>();
        /// <summary>The contract target's bonus, if this delivery completed it.</summary>
        public int TargetBonus;
        public int Before, After, Quota;

        public int Total
        {
            get
            {
                int t = TargetBonus;
                foreach (var l in Lines) t += l.Value;
                return t;
            }
        }

        public bool MetNow => Before < Quota && After >= Quota;
    }
}
