namespace DeepContract.Game.Oxygen
{
    /// <summary>
    /// What the diver was issued. Plain data so the shop (Milestone 4) can upgrade it:
    /// bigger tanks, spare canisters, a rebreather, a reinforced suit, a better battery.
    /// </summary>
    public sealed class DiveGear
    {
        /// <summary>Seconds of air in a full tank at a resting, shallow breathing rate.</summary>
        public float TankSeconds = 120f;
        /// <summary>Spare O2 canisters carried (used from the inventory from Milestone 4).</summary>
        public int SpareCanisters;
        /// <summary>Air one spare canister adds.</summary>
        public float CanisterSeconds = 45f;
        /// <summary>Multiplies all air use. 1 = open-circuit tank; a rebreather lowers it.</summary>
        public float BreathingEfficiency = 1f;
        /// <summary>Deepest the suit is rated for. Deeper than this, pressure builds up.</summary>
        public float DepthRating = 120f;
        /// <summary>Seconds of torch light on a full battery.</summary>
        public float TorchBatterySeconds = 300f;

        public static DiveGear Standard() => new DiveGear();
    }
}
