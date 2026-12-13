using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.Rendering
{
    /// <summary>First-person perspective camera: a position plus yaw/pitch angles.</summary>
    public sealed class Camera
    {
        public Vector3 Position;
        /// <summary>Rotation around the world Y axis, radians. 0 looks along -Z.</summary>
        public float Yaw;
        /// <summary>Up/down look angle, radians (clamped to just under ±90°).</summary>
        public float Pitch;
        /// <summary>Small sideways tilt, radians (swimming sway).</summary>
        public float Roll;

        public float FieldOfView = MathHelper.ToRadians(72f);
        public float NearPlane = 0.08f;
        public float FarPlane = 320f;

        public Matrix View { get; private set; }
        public Matrix Projection { get; private set; }
        public Vector3 Forward { get; private set; } = Vector3.Forward;
        public Vector3 Right { get; private set; } = Vector3.Right;
        public Vector3 Up { get; private set; } = Vector3.Up;

        /// <summary>Forward direction for given angles (shared with the swim controller).</summary>
        public static Vector3 DirectionFrom(float yaw, float pitch)
        {
            float cp = MathF.Cos(pitch);
            return new Vector3(MathF.Sin(yaw) * cp, MathF.Sin(pitch), -MathF.Cos(yaw) * cp);
        }

        public void Update(float aspectRatio)
        {
            const float limit = MathHelper.PiOver2 - 0.02f;
            Pitch = MathHelper.Clamp(Pitch, -limit, limit);
            Forward = DirectionFrom(Yaw, Pitch);
            Vector3 flatRight = new Vector3(MathF.Cos(Yaw), 0f, MathF.Sin(Yaw));
            Vector3 up = Vector3.Normalize(Vector3.Cross(flatRight, Forward));
            // Apply roll around the view axis.
            if (Roll != 0f)
            {
                Matrix r = Matrix.CreateFromAxisAngle(Forward, Roll);
                up = Vector3.TransformNormal(up, r);
            }
            Up = up;
            Right = Vector3.Normalize(Vector3.Cross(Forward, Up));
            View = Matrix.CreateLookAt(Position, Position + Forward, Up);
            Projection = Matrix.CreatePerspectiveFieldOfView(FieldOfView, Math.Max(aspectRatio, 0.01f), NearPlane, FarPlane);
        }
    }
}
