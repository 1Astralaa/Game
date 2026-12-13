using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.World;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// Thrown flares (bright red light most creatures can't stand) and noise-makers
    /// (a ticking beacon that pulls hunters towards it). Fixed pools.
    /// </summary>
    public sealed class Distractions
    {
        public const float FlareSeconds = 30f;
        public const float FlareRadius = 14f;
        public const float NoiseMakerSeconds = 15f;
        public const float NoiseMakerLoudness = 1.8f;

        public struct Flare
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float TimeLeft;
            public bool Active => TimeLeft > 0f;
            /// <summary>Light output 0..1 (sputters at the end).</summary>
            public float Intensity => TimeLeft <= 0f ? 0f : MathF.Min(1f, TimeLeft / 3f) * (0.9f + 0.1f * MathF.Sin(TimeLeft * 23f));
        }

        public struct NoiseMaker
        {
            public Vector3 Position;
            public float FallSpeed;
            public float TimeLeft;
            public float PulseTimer;
            public bool Active => TimeLeft > 0f;
        }

        public readonly Flare[] Flares = new Flare[6];
        public readonly NoiseMaker[] NoiseMakers = new NoiseMaker[4];

        public void ThrowFlare(Vector3 from, Vector3 velocity)
        {
            int slot = Oldest(Flares);
            Flares[slot] = new Flare { Position = from, Velocity = velocity, TimeLeft = FlareSeconds };
            Audio.Sfx.PlayAt(Audio.SfxId.Flare, from, 1f, 50f);
        }

        public void DropNoiseMaker(Vector3 at)
        {
            int slot = 0;
            for (int i = 0; i < NoiseMakers.Length; i++)
                if (NoiseMakers[i].TimeLeft < NoiseMakers[slot].TimeLeft) slot = i;
            NoiseMakers[slot] = new NoiseMaker { Position = at, TimeLeft = NoiseMakerSeconds };
            Audio.Sfx.PlayAt(Audio.SfxId.NoiseMaker, at, 1f, 70f);
        }

        private static int Oldest(Flare[] arr)
        {
            int slot = 0;
            for (int i = 0; i < arr.Length; i++)
                if (arr[i].TimeLeft < arr[slot].TimeLeft) slot = i;
            return slot;
        }

        public void Update(float dt, Seabed seabed, NoiseSystem noise)
        {
            for (int i = 0; i < Flares.Length; i++)
            {
                ref Flare f = ref Flares[i];
                if (!f.Active) continue;
                f.TimeLeft -= dt;
                // Drifts to a stop and sinks slowly.
                f.Velocity *= MathF.Exp(-1.6f * dt);
                f.Velocity.Y -= 0.5f * dt;
                f.Position += f.Velocity * dt;
                float floor = seabed.HeightAt(f.Position.X, f.Position.Z) + 0.1f;
                if (f.Position.Y < floor) { f.Position.Y = floor; f.Velocity = Vector3.Zero; }
                if (f.Position.Y > -0.3f) f.Position.Y = -0.3f;
            }
            for (int i = 0; i < NoiseMakers.Length; i++)
            {
                ref NoiseMaker n = ref NoiseMakers[i];
                if (!n.Active) continue;
                n.TimeLeft -= dt;
                n.FallSpeed = MathF.Max(-1.5f, n.FallSpeed - 2f * dt);
                n.Position.Y += n.FallSpeed * dt;
                float floor = seabed.HeightAt(n.Position.X, n.Position.Z) + 0.1f;
                if (n.Position.Y < floor) { n.Position.Y = floor; n.FallSpeed = 0f; }
                n.PulseTimer -= dt;
                if (n.PulseTimer <= 0f)
                {
                    n.PulseTimer = 0.5f;
                    noise.Emit(n.Position, NoiseMakerLoudness, 0.55f);
                }
            }
        }

        /// <summary>Strongest flare light at a point (0 = none), and where it comes from.</summary>
        public float FlareAt(Vector3 p, out Vector3 flarePos)
        {
            float best = 0f;
            flarePos = default;
            for (int i = 0; i < Flares.Length; i++)
            {
                if (!Flares[i].Active) continue;
                float d = Vector3.Distance(p, Flares[i].Position);
                if (d > FlareRadius) continue;
                float k = (1f - d / FlareRadius) * Flares[i].Intensity;
                if (k > best) { best = k; flarePos = Flares[i].Position; }
            }
            return best;
        }

        /// <summary>The active flare that lights the scene most for this camera (for the shaders).</summary>
        public int BrightestFor(Vector3 camera)
        {
            int best = -1;
            float bestScore = 0f;
            for (int i = 0; i < Flares.Length; i++)
            {
                if (!Flares[i].Active) continue;
                float d = Vector3.Distance(camera, Flares[i].Position);
                float score = Flares[i].Intensity / (1f + d * 0.05f);
                if (score > bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        public void Clear()
        {
            for (int i = 0; i < Flares.Length; i++) Flares[i].TimeLeft = 0f;
            for (int i = 0; i < NoiseMakers.Length; i++) NoiseMakers[i].TimeLeft = 0f;
        }
    }
}
