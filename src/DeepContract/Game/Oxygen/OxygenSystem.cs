using System;

namespace DeepContract.Game.Oxygen
{
    public enum DeathCause { None, Drowned, Crushed, Eaten, LeftBehind }

    /// <summary>What's happening to the diver this frame, as far as their lungs care.</summary>
    public struct BreathingContext
    {
        public bool Surfaced;
        public float Depth;
        public bool Swimming;
        public bool Sprinting;
        /// <summary>Kilograms carried (0 until loot arrives in Milestone 4).</summary>
        public float CarriedKg;
        /// <summary>0 = well lit, 1 = pitch black (deep with no torch).</summary>
        public float Darkness;
        /// <summary>Tank seconds per second available from a vent right now.</summary>
        public float VentRate;
    }

    /// <summary>
    /// The diver's air, breath hold, fear and suit pressure. Pure simulation: no
    /// rendering or UI, so the host can run it for every diver in co-op.
    /// </summary>
    public sealed class OxygenSystem
    {
        public DiveGear Gear { get; private set; } = DiveGear.Standard();

        /// <summary>Tank seconds left.</summary>
        public float Oxygen;
        public float Capacity => Gear.TankSeconds;
        public float Fraction => Capacity > 0f ? Oxygen / Capacity : 0f;
        /// <summary>Tank seconds used per second right now (after all multipliers).</summary>
        public float DrainRate { get; private set; }
        /// <summary>Net tank seconds gained per second while refilling (0 when not).</summary>
        public float RefillRate { get; private set; }
        /// <summary>Seconds of held breath left once the tank is empty.</summary>
        public float BreathHold { get; private set; } = OxygenTuning.BreathHoldSeconds;
        public bool OutOfAir => Oxygen <= 0f;
        /// <summary>0..1. Rises in deep darkness, when air is low, and from scares.</summary>
        public float Fear { get; private set; }
        /// <summary>0..1 suit stress from going deeper than the rating; 1 is fatal.</summary>
        public float PressureStress { get; private set; }
        public DeathCause Death { get; private set; }
        public bool Dead => Death != DeathCause.None;

        public void Reset(DiveGear gear)
        {
            Gear = gear;
            Oxygen = gear.TankSeconds;
            BreathHold = OxygenTuning.BreathHoldSeconds;
            Fear = 0f;
            PressureStress = 0f;
            Death = DeathCause.None;
            DrainRate = 0f;
            RefillRate = 0f;
        }

        /// <summary>A sudden fright (a lure, a creature). Adds to fear.</summary>
        public void Scare(float amount) => Fear = MathF.Min(1f, Fear + amount);

        /// <summary>Swaps in upgraded gear mid-run without refilling the tank.</summary>
        public void SetGear(DiveGear gear)
        {
            Gear = gear;
            Oxygen = MathF.Min(Oxygen, Capacity);
        }

        /// <summary>Cracks a spare canister into the tank.</summary>
        /// <summary>Air knocked or squeezed out of the tank (a creature attack). Can empty it.</summary>
        public void Damage(float seconds)
        {
            if (Dead || seconds <= 0f) return;
            Oxygen = MathF.Max(0f, Oxygen - seconds);
        }

        /// <summary>Something ended the dive outright.</summary>
        public void Kill(DeathCause cause)
        {
            if (Dead) return;
            Death = cause;
        }

        public void AddAir(float seconds)
        {
            if (Dead) return;
            Oxygen = MathF.Min(Capacity, Oxygen + seconds);
        }

        public void Update(float dt, in BreathingContext ctx)
        {
            if (Dead) return;

            // --- Fear ---
            float targetFear = ctx.Darkness * 0.55f;
            if (Fraction < OxygenTuning.LowFraction) targetFear += 0.25f;
            if (OutOfAir) targetFear += 0.4f;
            targetFear = MathF.Min(targetFear, 1f);
            Fear = Fear < targetFear
                ? MathF.Min(targetFear, Fear + OxygenTuning.FearRise * dt)
                : MathF.Max(targetFear, Fear - OxygenTuning.FearFall * dt);

            // --- Air use ---
            float effort = ctx.Sprinting ? OxygenTuning.SprintDrain : ctx.Swimming ? OxygenTuning.SwimDrain : OxygenTuning.IdleDrain;
            DrainRate = ctx.Surfaced ? 0f : effort
                * (1f + ctx.Depth * OxygenTuning.DepthDrainPerMetre)
                * (1f + ctx.CarriedKg * OxygenTuning.WeightDrainPerKg)
                * (1f + Fear * OxygenTuning.FearDrain)
                * Gear.BreathingEfficiency;

            float gain = ctx.Surfaced ? OxygenTuning.SurfaceRefillRate : ctx.VentRate;
            RefillRate = gain > 0f && Oxygen < Capacity ? gain - DrainRate : 0f;
            Oxygen = Math.Clamp(Oxygen + (gain - DrainRate) * dt, 0f, Capacity);

            // --- Holding your breath ---
            if (OutOfAir)
            {
                BreathHold -= dt * (ctx.Sprinting ? 2f : 1f);
                if (BreathHold <= 0f)
                {
                    BreathHold = 0f;
                    Death = DeathCause.Drowned;
                    return;
                }
            }
            else
            {
                BreathHold = MathF.Min(OxygenTuning.BreathHoldSeconds, BreathHold + OxygenTuning.BreathHoldRecovery * dt);
            }

            // --- Pressure ---
            float over = ctx.Depth - Gear.DepthRating;
            if (over > 0f)
            {
                PressureStress += over * OxygenTuning.StressPerMetre * dt;
                if (PressureStress >= 1f)
                {
                    PressureStress = 1f;
                    Death = DeathCause.Crushed;
                }
            }
            else
            {
                PressureStress = MathF.Max(0f, PressureStress - OxygenTuning.StressRecovery * dt);
            }
        }

        /// <summary>A rough heart rate for the HUD: effort and fear push it up.</summary>
        public float Pulse(bool sprinting) => 68f + Fear * 70f + (sprinting ? 22f : 0f) + (OutOfAir ? 25f : 0f);
    }
}
