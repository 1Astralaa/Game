using System;

namespace DeepContract.Game.World
{
    /// <summary>
    /// Small deterministic random generator (xorshift32, seeded through SplitMix).
    /// Every co-op peer builds the identical world from the host's seed, so all
    /// procedural generation must use this, never System.Random or time.
    /// </summary>
    public struct SeededRandom
    {
        private uint _state;

        public SeededRandom(int seed)
        {
            // SplitMix-style scramble so nearby seeds give unrelated sequences.
            ulong z = (ulong)(uint)seed + 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            _state = (uint)z | 1u;
        }

        /// <summary>A stream for a sub-system, e.g. one per world chunk.</summary>
        public static SeededRandom For(int seed, int a, int b = 0, int c = 0) => new SeededRandom(Noise.HashInt(a, b, c, seed));

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>Integer in [min, max).</summary>
        public int RangeInt(int min, int max) => min + (int)(NextUInt() % (uint)Math.Max(1, max - min));

        public bool Chance(float probability) => NextFloat() < probability;

        /// <summary>Random angle in radians.</summary>
        public float Angle() => NextFloat() * MathF.PI * 2f;
    }

    /// <summary>Deterministic hash-based value noise and fractal sums of it.</summary>
    public static class Noise
    {
        public static int HashInt(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 0x27D4EB2Du;
                h ^= (uint)x * 0x85EBCA6Bu;
                h = (h << 13) | (h >> 19);
                h ^= (uint)y * 0xC2B2AE35u;
                h = (h << 11) | (h >> 21);
                h ^= (uint)z * 0x165667B1u;
                h ^= h >> 16;
                h *= 0x7FEB352Du;
                h ^= h >> 15;
                h *= 0x846CA68Bu;
                h ^= h >> 16;
                return (int)h;
            }
        }

        /// <summary>Hash to a float in [0, 1).</summary>
        public static float Hash01(int x, int y, int seed) => ((uint)HashInt(x, y, 0, seed) >> 8) * (1f / 16777216f);

        /// <summary>Smooth 2D value noise in [0, 1].</summary>
        public static float Value(float x, float y, int seed)
        {
            int x0 = (int)MathF.Floor(x);
            int y0 = (int)MathF.Floor(y);
            float fx = x - x0;
            float fy = y - y0;
            float u = fx * fx * (3f - 2f * fx);
            float v = fy * fy * (3f - 2f * fy);
            float a = Hash01(x0, y0, seed);
            float b = Hash01(x0 + 1, y0, seed);
            float c = Hash01(x0, y0 + 1, seed);
            float d = Hash01(x0 + 1, y0 + 1, seed);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }

        /// <summary>Fractal Brownian motion: several octaves of value noise, result in [0, 1].</summary>
        public static float Fbm(float x, float y, int seed, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value(x, y, seed + i * 1013) * amp;
                norm += amp;
                amp *= 0.5f;
                x = x * 2.03f + 17.1f;
                y = y * 2.03f - 9.7f;
            }
            return sum / norm;
        }

        /// <summary>Ridged noise (sharp crests), result in [0, 1].</summary>
        public static float Ridged(float x, float y, int seed, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = 1f - MathF.Abs(Value(x, y, seed + i * 7919) * 2f - 1f);
                sum += n * n * amp;
                norm += amp;
                amp *= 0.5f;
                x = x * 2.1f + 5.3f;
                y = y * 2.1f + 11.9f;
            }
            return sum / norm;
        }
    }
}
