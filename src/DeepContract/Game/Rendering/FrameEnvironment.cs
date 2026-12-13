using Microsoft.Xna.Framework;

namespace DeepContract.Game.Rendering
{
    /// <summary>
    /// Everything the shaders need to know about this frame: camera, lighting, fog,
    /// the diver's torch and sky colours. Filled once per frame by
    /// <see cref="Atmosphere"/> and pushed to every effect. A reused class, so no
    /// per-frame allocation.
    /// </summary>
    public sealed class FrameEnvironment
    {
        public Matrix ViewProj;
        public Vector3 CamPos;
        public Vector3 CamRight;
        public Vector3 CamUp;
        public Vector3 CamForward;
        public float Time;

        /// <summary>True when the camera is below the water surface.</summary>
        public bool Underwater;

        // Fog: colour looking up vs looking down, exp² density, and max fog amount.
        public Vector3 FogUp;
        public Vector3 FogDown;
        public float FogDensity;
        public float FogMax = 1f;

        // Sunlight (direction the light travels) and ambient. Both fade with depth in the shader.
        public Vector3 SunDir;
        public Vector3 SunColor;
        public Vector3 Ambient;
        /// <summary>x: sunlight falloff depth (m), y: ambient falloff depth (m), z: minimum ambient, w: unused.</summary>
        public Vector4 DepthLight;

        // Torch spotlight.
        public Vector3 TorchPos;
        public Vector3 TorchDir;
        public Vector3 TorchColor;
        /// <summary>x: cos(outer angle), y: cos(inner angle), z: range (m), w: intensity (0 = off).</summary>
        public Vector4 TorchCone;

        /// <summary>The brightest burning flare: xyz position, w intensity (0 = none).</summary>
        public Vector4 FlarePos;
        /// <summary>Co-op: up to three other divers' torches (position, power) and directions.</summary>
        public readonly Vector4[] MateTorch = new Vector4[3];
        public readonly Vector3[] MateTorchDir = { Vector3.Forward, Vector3.Forward, Vector3.Forward };
        public Vector3 FlareColor = new Vector3(1.5f, 0.22f, 0.12f);

        // Above-water colours.
        public Vector3 SkyZenith;
        public Vector3 SkyHorizon;
        public Vector3 SeaColor;

        // Underside of the surface as seen from below.
        public Vector3 SurfaceUnderColor;
        public Vector3 SurfaceWindowColor;

        /// <summary>x: strength, y: pattern scale, z: speed.</summary>
        public Vector4 Caustics;
        /// <summary>Light shaft intensity (0 hides them).</summary>
        public float ShaftIntensity;
        public Vector3 ShaftColor;
        /// <summary>Marine snow brightness multiplier.</summary>
        public float SnowBrightness;
    }
}
