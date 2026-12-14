using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DeepContract.Game.World;

namespace DeepContract.Game.Oxygen
{
    /// <summary>
    /// A crack in the seabed leaking a column of breathable bubbles. Each vent holds a
    /// limited reserve that slowly builds back up, so popular vents sputter out.
    /// Lures look like vents but give no air: they're bait (the Lanternjaw moves in
    /// with Milestone 5). Their tell: the bubbles rise too slowly and too evenly, and
    /// they glow faintly in the dark, where real bubbles only show in your torch.
    /// </summary>
    public sealed class AirVent
    {
        public Vector3 Position;   // where the bubbles leave the seabed
        public float Height;       // how far up the column reaches (m)
        public float Reserve;      // tank seconds left in it
        public float MaxReserve;
        public bool IsLure;
        /// <summary>0..1 how hard it's bubbling (drives the visuals).</summary>
        public float Flow = 1f;
        /// <summary>Which slot of the bubble renderer it's drawn in (-1: too far away to draw).</summary>
        public int RenderSlot = -1;

        /// <summary>Radius around the column you have to be inside to breathe from it.</summary>
        public const float BreatheRadius = 1.5f;
    }

    /// <summary>All the vents of a dive site found so far, and breathing from them.</summary>
    public sealed class AirVents
    {
        /// <summary>Chance per sample point that a vent is there, by zone (Reef, Kelp, Wreck, Cliff, Abyss).</summary>
        private static readonly float[] Density = { 0.29f, 0.38f, 0.46f, 0.68f, 0.5f };
        private const int SamplesPerRegion = 14;
        /// <summary>Lures only appear below this depth.</summary>
        private const float LureMinDepth = 70f;
        private const float LureChance = 0.45f;
        private const float RegenPerSecond = 0.35f;

        public readonly List<AirVent> Vents = new List<AirVent>();

        /// <summary>Vent the diver is breathing from this frame (or touching, for a lure), else null.</summary>
        public AirVent Current { get; private set; }

        public void Clear()
        {
            Vents.Clear();
            Current = null;
        }

        /// <summary>
        /// Plans the vents of one region (the same for every peer with the same seed),
        /// adds them to the list and returns them.
        /// </summary>
        public List<AirVent> AddRegion(int seed, int rx, int rz, Seabed seabed, Func<Vector3, float, bool> inWreck)
        {
            var added = new List<AirVent>(8);
            var rng = SeededRandom.For(seed ^ 0x0A1B2, rx, rz, 3);
            float x0 = rx * WorldLayout.RegionSize, z0 = rz * WorldLayout.RegionSize;
            for (int n = 0; n < SamplesPerRegion; n++)
            {
                float x = x0 + rng.Range(4f, WorldLayout.RegionSize - 4f);
                float z = z0 + rng.Range(4f, WorldLayout.RegionSize - 4f);
                float roll = rng.NextFloat();
                float lureRoll = rng.NextFloat();
                float reserve = rng.Range(25f, 70f);
                if (roll > Density[(int)WorldLayout.ZoneAt(x, z)]) continue;
                // Keep away from the boat, from wrecks and from each other.
                if (MathF.Abs(x) < 14f && MathF.Abs(z) < 10f) continue;
                if (TooClose(added, x, z, 22f)) continue;
                float ground = seabed.HeightAt(x, z);
                if (inWreck(new Vector3(x, ground, z), 3f)) continue;
                var v = new AirVent
                {
                    Position = new Vector3(x, ground + 0.75f, z),
                    IsLure = -ground > LureMinDepth && lureRoll < LureChance,
                };
                v.Height = MathF.Min(-v.Position.Y - 0.3f, 45f);
                v.MaxReserve = v.IsLure ? 1f : reserve;
                v.Reserve = v.MaxReserve;
                added.Add(v);
            }
            Vents.AddRange(added);
            return added;
        }

        private static bool TooClose(List<AirVent> list, float x, float z, float minDist)
        {
            for (int i = 0; i < list.Count; i++)
            {
                float dx = list[i].Position.X - x, dz = list[i].Position.Z - z;
                if (dx * dx + dz * dz < minDist * minDist) return true;
            }
            return false;
        }

        /// <summary>A new day: every vent full again.</summary>
        public void RefillAll()
        {
            foreach (var v in Vents)
            {
                if (v.IsLure) continue;
                v.Reserve = v.MaxReserve;
                v.Flow = 1f;
            }
        }

        /// <summary>Refills reserves and returns the vent the diver is inside, if any.</summary>
        public AirVent Update(float dt, Vector3 diver)
        {
            Current = null;
            for (int i = 0; i < Vents.Count; i++)
            {
                AirVent v = Vents[i];
                if (!v.IsLure)
                {
                    v.Reserve = MathF.Min(v.MaxReserve, v.Reserve + RegenPerSecond * dt);
                    // Sputters as it runs dry, recovers as it refills.
                    v.Flow = WorldLayout.SmoothStep(0f, 12f, v.Reserve);
                }
                if (Inside(v, diver)) Current = v;
            }
            return Current;
        }

        private static bool Inside(AirVent v, Vector3 p)
        {
            float dx = p.X - v.Position.X, dz = p.Z - v.Position.Z;
            if (dx * dx + dz * dz > AirVent.BreatheRadius * AirVent.BreatheRadius) return false;
            return p.Y > v.Position.Y - 1f && p.Y < v.Position.Y + v.Height;
        }

        /// <summary>
        /// Air on offer from the current vent (tank seconds per second), and takes
        /// what the diver actually needs out of its reserve.
        /// </summary>
        public float Breathe(float dt, float spaceInTank)
        {
            AirVent v = Current;
            if (v == null || v.IsLure || v.Flow <= 0.01f) return 0f;
            float rate = OxygenTuning.VentRefillRate * v.Flow;
            float take = MathF.Min(MathF.Min(rate * dt, spaceInTank), v.Reserve);
            v.Reserve -= take;
            return rate;
        }
    }
}
