namespace DeepContract.Game.Oxygen
{
    /// <summary>
    /// Every number that decides how fast air goes, in one place.
    /// Drain is in "tank seconds per real second": 1 means a 120 s tank lasts 120 s.
    /// </summary>
    public static class OxygenTuning
    {
        // Breathing rate by effort.
        public const float IdleDrain = 0.75f;
        public const float SwimDrain = 1.0f;
        public const float SprintDrain = 1.9f;

        /// <summary>Extra air per metre of depth (denser gas): x1.5 at 75 m, x2 at 150 m.</summary>
        public const float DepthDrainPerMetre = 1f / 150f;
        /// <summary>Extra air per kilogram carried (Milestone 4 loot): x2 at 60 kg.</summary>
        public const float WeightDrainPerKg = 1f / 60f;
        /// <summary>A terrified diver gulps air: up to x1.6.</summary>
        public const float FearDrain = 0.6f;

        /// <summary>Head out of the water: refill this many tank seconds per second.</summary>
        public const float SurfaceRefillRate = 22f;
        /// <summary>Breathing from a vent at full flow.</summary>
        public const float VentRefillRate = 10f;

        /// <summary>How long you can hold your breath once the tank is empty.</summary>
        public const float BreathHoldSeconds = 10f;
        /// <summary>Breath hold recovers this fast once there's air again.</summary>
        public const float BreathHoldRecovery = 3f;

        /// <summary>Tank fraction at which warnings start.</summary>
        public const float LowFraction = 0.25f;
        public const float CriticalFraction = 0.1f;

        /// <summary>Suit stress gained per second per metre beyond the depth rating (1 = crushed).</summary>
        public const float StressPerMetre = 1f / 600f;
        public const float StressRecovery = 0.08f;

        // Fear: rises in deep darkness without a torch, and from scares.
        public const float FearRise = 0.05f;
        public const float FearFall = 0.08f;
    }
}
