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

        /// <summary>Radius around the column you have to be inside to breathe from it.</summary>
        public const float BreatheRadius = 1.5f;
    }

    /// <summary>All the vents of a dive site, and breathing from them.</summary>
    public sealed class AirVents
    {
        /// <summary>Vents per zone (Reef, Kelp, Wreck, Cliff, Abyss).</summary>
        private static readonly int[] PerZone = { 3, 5, 6, 3, 6 };
        /// <summary>Lures only appear below this depth.</summary>
        private const float LureMinDepth = 70f;
        private const float LureChance = 0.4f;
        private const float RegenPerSecond = 0.35f;

        public readonly List<AirVent> Vents = new List<AirVent>();

        /// <summary>Vent the diver is breathing from this frame (or touching, for a lure), else null.</summary>
        public AirVent Current { get; private set; }

        public void Generate(int seed, Seabed seabed, List<Wreck> wrecks)
        {
            Vents.Clear();
            var rng = new SeededRandom(seed ^ 0x0A1B2);
            float[] starts = { -40f, WorldLayout.KelpStartX, WorldLayout.WreckStartX, WorldLayout.CliffStartX, WorldLayout.AbyssStartX };
            float[] ends = { WorldLayout.KelpStartX, WorldLayout.WreckStartX, WorldLayout.CliffStartX, WorldLayout.AbyssStartX, WorldLayout.MaxX - 12f };
            for (int z = 0; z < PerZone.Length; z++)
            {
                for (int n = 0; n < PerZone[z]; n++)
                {
                    float x = 0f, zz = 0f;
                    // Keep away from the boat and from other vents.
                    for (int attempt = 0; attempt < 12; attempt++)
                    {
                        x = rng.Range(starts[z] + 4f, ends[z] - 4f);
                        zz = rng.Range(-76f, 76f);
                        if (MathF.Abs(x) < 14f && MathF.Abs(zz) < 10f) continue;
                        bool inWreck = false;
                        for (int w = 0; w < wrecks.Count; w++)
                            if (wrecks[w].Contains(new Vector3(x, seabed.HeightAt(x, zz), zz), 3f)) inWreck = true;
                        if (!inWreck && !TooClose(x, zz, 22f)) break;
                    }
                    float ground = seabed.HeightAt(x, zz);
                    var v = new AirVent
                    {
                        Position = new Vector3(x, ground + 0.75f, zz),
                        IsLure = -ground > LureMinDepth && rng.Chance(LureChance),
                    };
                    v.Height = MathF.Min(-v.Position.Y - 0.3f, 45f);
                    v.MaxReserve = v.IsLure ? 1f : rng.Range(25f, 70f);
                    v.Reserve = v.MaxReserve;
                    Vents.Add(v);
                }
            }
        }

        private bool TooClose(float x, float z, float minDist)
        {
            for (int i = 0; i < Vents.Count; i++)
            {
                float dx = Vents[i].Position.X - x, dz = Vents[i].Position.Z - z;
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
