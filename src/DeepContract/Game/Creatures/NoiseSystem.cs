using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// Short-lived sounds in the water (a dropped item, a harpoon shot, a sonar ping, a
    /// noise-maker) that creatures can hear. Divers' own swimming noise is on
    /// <see cref="Prey.Noise"/>. Fixed pool: no allocation.
    /// </summary>
    public sealed class NoiseSystem
    {
        private struct Noise
        {
            public Vector3 Position;
            public float Loudness;
            public float TimeLeft;
        }

        private readonly Noise[] _noises = new Noise[24];

        public void Emit(Vector3 position, float loudness, float duration = 0.6f)
        {
            int slot = 0;
            float weakest = float.MaxValue;
            for (int i = 0; i < _noises.Length; i++)
            {
                if (_noises[i].TimeLeft <= 0f) { slot = i; break; }
                if (_noises[i].Loudness < weakest) { weakest = _noises[i].Loudness; slot = i; }
            }
            _noises[slot] = new Noise { Position = position, Loudness = loudness, TimeLeft = duration };
        }

        public void Update(float dt)
        {
            for (int i = 0; i < _noises.Length; i++)
                if (_noises[i].TimeLeft > 0f) _noises[i].TimeLeft -= dt;
        }

        /// <summary>The loudest noise this listener can hear, as "how far inside hearing range" (>1 = heard).</summary>
        public float Loudest(Vector3 listener, float hearingRange, out Vector3 source)
        {
            float best = 0f;
            source = default;
            for (int i = 0; i < _noises.Length; i++)
            {
                if (_noises[i].TimeLeft <= 0f) continue;
                float d = Vector3.Distance(listener, _noises[i].Position);
                float k = _noises[i].Loudness * hearingRange / MathF.Max(d, 0.5f);
                if (k > best) { best = k; source = _noises[i].Position; }
            }
            return best;
        }

        public void Clear()
        {
            for (int i = 0; i < _noises.Length; i++) _noises[i].TimeLeft = 0f;
        }
    }
}
