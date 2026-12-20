using System.Collections.Generic;

namespace DeepContract.Game.Core
{
    /// <summary>
    /// What Nereid's archive logged for one delivery of finds (at the stern hatch, or by the
    /// winch basket): shown on the HUD as an itemised slip with research before and after.
    /// </summary>
    public sealed class Receipt
    {
        public string Title = "";
        /// <summary>Who handed it in (co-op), or empty.</summary>
        public string By = "";
        public readonly List<(string Name, int Value)> Lines = new List<(string, int)>();
        /// <summary>Survey-order rewards this delivery completed.</summary>
        public int TargetBonus;
        /// <summary>Research points before and after.</summary>
        public int Before, After;

        public int Total
        {
            get
            {
                int t = TargetBonus;
                foreach (var l in Lines) t += l.Value;
                return t;
            }
        }
    }
}
