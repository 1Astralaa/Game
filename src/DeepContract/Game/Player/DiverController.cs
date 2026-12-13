using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.Input;
using DeepContract.Game.Rendering;
using DeepContract.Game.World;

namespace DeepContract.Game.Player
{
    /// <summary>
    /// First-person swimming. Movement eases towards a target velocity (water drag, so
    /// you glide to a stop), with a slight buoyant drift and a gentle current. Swims
    /// where you look. At the surface the diver floats with their head just above the
    /// waves. Collides with the seabed, rocks and the boat hull.
    /// </summary>
    public sealed class DiverController
    {
        public const float Radius = 0.45f;
        private const float SwimSpeed = 3.0f;
        private const float SprintSpeed = 5.4f;
        private const float AccelRate = 2.3f;   // how fast velocity reaches the target when swimming
        private const float GlideRate = 1.0f;   // how fast it bleeds off when not
        private const float FloatHeight = 0.45f; // eye height above the waves when floating
        private const float MaxAboveWater = 0.7f;

        public Vector3 Position;
        public Vector3 Velocity;
        public float Yaw;
        public float Pitch;

        /// <summary>Head above the water line.</summary>
        public bool Surfaced { get; private set; }
        /// <summary>Metres below the surface (0 when surfaced).</summary>
        public float Depth => MathF.Max(0f, -Position.Y);
        public float Speed => Velocity.Length();
        /// <summary>True while sprint-swimming (uses almost twice the air).</summary>
        public bool Sprinting { get; private set; }

        /// <summary>Kilograms carried: slows you down and drags you towards the seabed.</summary>
        public float CarriedKg;
        /// <summary>True while a scooter is pulling you along this frame.</summary>
        public bool ScooterThrust;
        public const float ScooterSpeed = 7f;
        /// <summary>Swim speed multiplier from carried weight (1 = unladen).</summary>
        public float LoadFactor => 1f / (1f + CarriedKg / 40f);
        /// <summary>Set while something has hold of you: you're hauled towards this point.</summary>
        public Vector3? GrabAnchor;
        /// <summary>Camera shake strength (0..1), e.g. something huge swimming past.</summary>
        public float Shake;
        private float _swimPhase;
        private float _roll;
        private float _shakeTime;

        public void Spawn(Vector3 position, float yaw)
        {
            Position = position;
            Velocity = Vector3.Zero;
            Yaw = yaw;
            Pitch = 0f;
            GrabAnchor = null;
            Shake = 0f;
        }

        public void Update(float dt, float time, InputManager input, GameWorld world)
        {
            // --- Look ---
            Yaw += input.Look.X;
            Pitch = MathHelper.Clamp(Pitch + input.Look.Y, -1.53f, 1.53f);

            // --- Swim intent ---
            Vector3 forward = Camera.DirectionFrom(Yaw, Pitch);
            Vector3 right = new Vector3(MathF.Cos(Yaw), 0f, MathF.Sin(Yaw));
            Vector3 wish = forward * input.Move.Z + right * input.Move.X + Vector3.Up * input.Move.Y;
            if (wish.LengthSquared() > 1f) wish.Normalize();
            bool swimming = wish.LengthSquared() > 0.01f;
            Sprinting = swimming && input.Sprint;

            float waterY = WaterSurface.HeightAt(Position.X, Position.Z, time);
            Surfaced = Position.Y > waterY - 0.25f;

            Vector3 target = wish * ((Sprinting ? SprintSpeed : SwimSpeed) * LoadFactor);
            if (ScooterThrust)
            {
                // The scooter drags you where you look; your own kicking just steers.
                target = forward * (ScooterSpeed * (0.6f + 0.4f * LoadFactor)) + right * (input.Move.X * 1.5f);
                swimming = true;
                Sprinting = false;
            }
            // Heavy loads pull you down unless you swim up.
            if (!Surfaced) target.Y -= CarriedKg * 0.012f;
            // Slow ocean current and a little buoyancy when not steering vertically.
            target += new Vector3(MathF.Sin(time * 0.11f) * 0.08f, 0f, MathF.Cos(time * 0.13f) * 0.06f);
            if (MathF.Abs(input.Move.Y) < 0.1f && !Surfaced)
                target.Y += 0.12f;

            if (GrabAnchor.HasValue)
            {
                // Held: your kicking barely matters; you're reeled in, slowly.
                Vector3 toAnchor = GrabAnchor.Value - Position;
                float dist = toAnchor.Length();
                target = target * 0.15f + (dist > 0.9f ? toAnchor / dist * MathF.Min(1.6f, dist) : Vector3.Zero);
                swimming = true;
                Sprinting = false;
            }

            float rate = swimming ? AccelRate : GlideRate;
            Velocity = Vector3.Lerp(Velocity, target, 1f - MathF.Exp(-rate * dt));

            // --- Surface behaviour: float with the head out of the water ---
            // Buoyancy pushes up towards the floating height from below; gravity pulls
            // back down from above it. Equilibrium is exactly the floating height, so the
            // head bobs on the waves instead of sitting at the waterline.
            float floatY = waterY + FloatHeight;
            if (Position.Y < floatY && Position.Y > waterY - 1.2f && input.Move.Y > -0.1f)
                Velocity.Y += ((floatY - Position.Y) * 9f - Velocity.Y * 3f) * dt;
            if (Position.Y > floatY)
                Velocity.Y -= (9f + Velocity.Y * 2f) * dt;

            Position += Velocity * dt;

            // --- Collisions ---
            if (Position.Y > waterY + MaxAboveWater)
            {
                Position.Y = waterY + MaxAboveWater;
                if (Velocity.Y > 0f) Velocity.Y = 0f;
            }

            float floor = world.Seabed.HeightAt(Position.X, Position.Z) + Radius + 0.25f;
            if (Position.Y < floor)
            {
                Position.Y = floor;
                if (Velocity.Y < 0f) Velocity.Y = 0f;
            }

            world.Colliders.Resolve(ref Position, Radius, ref Velocity);
            world.Boat.Resolve(ref Position, Radius, ref Velocity);

            const float margin = 4f;
            Position.X = MathHelper.Clamp(Position.X, WorldLayout.MinX + margin, WorldLayout.MaxX - margin);
            Position.Z = MathHelper.Clamp(Position.Z, WorldLayout.MinZ + margin, WorldLayout.MaxZ - margin);

            // --- Swim sway for the camera ---
            float speed = Velocity.Length();
            _swimPhase += dt * (1.2f + speed * 0.9f);
            float targetRoll = -input.Move.X * 0.05f + MathF.Sin(_swimPhase * 0.5f) * 0.01f * MathF.Min(speed, 3f);
            _roll += (targetRoll - _roll) * (1f - MathF.Exp(-4f * dt));
            _shakeTime += dt;
        }

        /// <summary>Places the camera at the diver's eyes with a little swimming bob.</summary>
        public void ApplyToCamera(Camera camera)
        {
            float speed = MathF.Min(Velocity.Length(), 4f);
            camera.Position = Position + new Vector3(0f, MathF.Sin(_swimPhase) * 0.025f * speed, 0f);
            float k = Shake * Shake;
            camera.Yaw = Yaw + MathF.Sin(_shakeTime * 23f) * 0.012f * k;
            camera.Pitch = Pitch + MathF.Sin(_shakeTime * 31f + 1.7f) * 0.01f * k;
            camera.Roll = _roll + MathF.Sin(_shakeTime * 17f + 0.4f) * 0.03f * k;
            camera.Position += new Vector3(MathF.Sin(_shakeTime * 13f), MathF.Sin(_shakeTime * 19f + 2f), 0f) * (0.06f * k);
        }
    }
}
