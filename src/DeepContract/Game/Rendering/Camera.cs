using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.Rendering
{
    /// <summary>
    /// Simple perspective camera defined by a position plus yaw/pitch angles.
    /// Milestone 2 drives it from the swimming controller.
    /// </summary>
    public sealed class Camera
    {
        public Vector3 Position;
        /// <summary>Rotation around the world Y axis, radians.</summary>
        public float Yaw;
        /// <summary>Up/down look angle, radians (clamped to just under ±90°).</summary>
        public float Pitch;

        public float FieldOfView = MathHelper.ToRadians(70f);
        public float NearPlane = 0.1f;
        public float FarPlane = 300f;

        public Matrix View { get; private set; }
        public Matrix Projection { get; private set; }

        public Vector3 Forward
        {
            get
            {
                float cp = MathF.Cos(Pitch);
                return new Vector3(MathF.Sin(Yaw) * cp, MathF.Sin(Pitch), -MathF.Cos(Yaw) * cp);
            }
        }

        public void Update(float aspectRatio)
        {
            const float limit = MathHelper.PiOver2 - 0.01f;
            Pitch = MathHelper.Clamp(Pitch, -limit, limit);
            View = Matrix.CreateLookAt(Position, Position + Forward, Vector3.Up);
            Projection = Matrix.CreatePerspectiveFieldOfView(FieldOfView, Math.Max(aspectRatio, 0.01f), NearPlane, FarPlane);
        }
    }
}
