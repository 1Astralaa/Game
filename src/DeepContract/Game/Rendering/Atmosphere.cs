using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.World;

namespace DeepContract.Game.Rendering
{
    /// <summary>
    /// Turns "where is the camera" into how the water looks: fog colour and density,
    /// light falloff, light shafts and the torch. Shallow water is bright teal with
    /// sun shafts; by the abyss it's near-black and only the torch shows anything.
    /// </summary>
    public sealed class Atmosphere
    {
        // Depth keys (metres) and the water colour looking up at that depth.
        private static readonly float[] DepthKeys = { 0f, 20f, 50f, 100f, 160f };
        private static readonly Vector3[] FogKeys =
        {
            new Vector3(44, 142, 162) / 255f,
            new Vector3(22, 92, 118) / 255f,
            new Vector3(8, 42, 62) / 255f,
            new Vector3(3, 14, 24) / 255f,
            new Vector3(1, 3, 7) / 255f,
        };
        // How far you can see (metres) without a torch.
        private static readonly float[] VisibilityKeys = { 75f, 55f, 36f, 24f, 18f };

        private static readonly Vector3 SunDir = Vector3.Normalize(new Vector3(-0.32f, -1f, -0.22f));

        /// <summary>Distance at which unlit geometry is fully fogged this frame.</summary>
        public float Visibility { get; private set; }

        /// <summary>The colour distance fades things to above water (the sky at the horizon).</summary>
        public static readonly Vector3 Haze = new Vector3(178, 206, 222) / 255f;

        public void Compute(FrameEnvironment env, Camera camera, float time, float torchPower, Vector3 torchDir)
        {
            env.CamPos = camera.Position;
            env.CamForward = camera.Forward;
            env.CamRight = camera.Right;
            env.CamUp = camera.Up;
            env.ViewProj = camera.View * camera.Projection;
            env.Time = time;

            float waterY = WaterSurface.HeightAt(camera.Position.X, camera.Position.Z, time);
            env.Underwater = camera.Position.Y < waterY;
            float depth = MathF.Max(0f, -camera.Position.Y);

            env.SunDir = SunDir;
            env.DepthLight = new Vector4(26f, 42f, 0.018f, 0f);
            env.Caustics = new Vector4(0.6f, 0.38f, 1.2f, 0f);
            env.SkyZenith = new Vector3(64, 124, 196) / 255f;
            env.SkyHorizon = Haze;
            env.SeaColor = new Vector3(18, 66, 92) / 255f;

            if (env.Underwater)
            {
                Vector3 fog = Sample(FogKeys, depth);
                env.FogUp = fog;
                env.FogDown = fog * 0.42f;
                Visibility = Sample(VisibilityKeys, depth);
                env.FogDensity = 1.75f / Visibility;
                env.FogMax = 1f;
                env.SunColor = new Vector3(0.95f, 0.97f, 0.9f);
                env.Ambient = new Vector3(0.42f, 0.54f, 0.6f);
                env.SurfaceUnderColor = fog * 0.75f;
                env.SurfaceWindowColor = Vector3.Lerp(new Vector3(0.75f, 0.92f, 0.95f), fog, MathHelper.Clamp(depth / 60f, 0f, 1f));
                env.ShaftIntensity = 0.17f * (1f - WorldLayout.SmoothStep(5f, 45f, depth));
                env.ShaftColor = new Vector3(0.72f, 0.94f, 1f);
                env.SnowBrightness = 0.9f;
            }
            else
            {
                Vector3 haze = env.SkyHorizon;
                env.FogUp = haze;
                env.FogDown = haze;
                Visibility = 450f;
                env.FogDensity = 1f / 420f;
                env.FogMax = 0.85f;
                env.SunColor = new Vector3(1f, 0.97f, 0.9f);
                env.Ambient = new Vector3(0.5f, 0.56f, 0.62f);
                env.SurfaceUnderColor = new Vector3(0.1f, 0.35f, 0.42f);
                env.SurfaceWindowColor = new Vector3(0.7f, 0.9f, 0.95f);
                env.ShaftIntensity = 0f;
                env.ShaftColor = Vector3.Zero;
                env.SnowBrightness = 0f;
            }

            // Torch on a helmet mount: just right of and below the eyes.
            env.TorchPos = camera.Position + camera.Right * 0.18f - camera.Up * 0.12f;
            env.TorchDir = torchDir;
            env.TorchColor = new Vector3(1f, 0.93f, 0.78f);
            env.TorchCone = new Vector4(MathF.Cos(MathHelper.ToRadians(25f)), MathF.Cos(MathHelper.ToRadians(11f)), 32f, 1.7f * torchPower);
        }

        private static Vector3 Sample(Vector3[] keys, float depth)
        {
            for (int i = 0; i < DepthKeys.Length - 1; i++)
            {
                if (depth <= DepthKeys[i + 1])
                {
                    float t = (depth - DepthKeys[i]) / (DepthKeys[i + 1] - DepthKeys[i]);
                    return Vector3.Lerp(keys[i], keys[i + 1], t);
                }
            }
            return keys[^1];
        }

        private static float Sample(float[] keys, float depth)
        {
            for (int i = 0; i < DepthKeys.Length - 1; i++)
            {
                if (depth <= DepthKeys[i + 1])
                {
                    float t = (depth - DepthKeys[i]) / (DepthKeys[i + 1] - DepthKeys[i]);
                    return MathHelper.Lerp(keys[i], keys[i + 1], t);
                }
            }
            return keys[^1];
        }
    }
}
