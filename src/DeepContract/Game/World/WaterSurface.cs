using System;

namespace DeepContract.Game.World
{
    /// <summary>
    /// The sea surface sits at y = 0 with gentle waves. This C# version must match
    /// <c>waveHeight</c> in <see cref="Rendering.Shaders.SurfaceEffect"/> so floating
    /// things line up with what's drawn.
    /// </summary>
    public static class WaterSurface
    {
        public const float WaveAmplitude = 0.28f;

        public static float HeightAt(float x, float z, float time)
        {
            return WaveAmplitude * (MathF.Sin(x * 0.35f + time * 1.1f) * 0.5f
                                  + MathF.Sin(z * 0.27f - time * 0.9f) * 0.35f
                                  + MathF.Sin((x + z) * 0.6f + time * 1.7f) * 0.15f
                                  + MathF.Sin(x * 0.11f - z * 0.07f + time * 0.55f) * 0.6f
                                  + MathF.Sin(z * 0.13f + x * 0.05f + time * 0.7f) * 0.3f);
        }
    }
}
