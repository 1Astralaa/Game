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
    ///
    /// On board the boat the diver walks instead: gravity, the deck, steps and rails,
    /// worked out in the boat's own frame so you ride its bob. Walk off the back of the
    /// dive platform to go in; swim into the platform from behind to climb back out.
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

        /// <summary>Standing (or walking, or jumping) on the boat rather than in the sea.</summary>
        public bool OnBoat { get; private set; }
        /// <summary>Eye height above the deck when standing.</summary>
        public const float EyeHeight = 1.62f;
        private const float WalkSpeed = 3.2f;
        private const float RunSpeed = 5.4f;
        private const float JumpSpeed = 4.2f;
        private const float Gravity = 9.8f;
        private const float StepUp = 0.45f;
        private const float WalkRadius = 0.32f;
        private const float ClimbTime = 0.85f;
        /// <summary>Eye position and velocity in the boat's frame while on board.</summary>
        private Vector3 _local, _localVel;
        private bool _grounded;
        /// <summary>Falling through the air after stepping or jumping off the boat.</summary>
        private bool _airborne;
        /// <summary>Climbing the ladder out of the water: progress 0..1 (negative when not climbing).</summary>
        private float _climb = -1f;
        private Vector3 _climbFrom, _climbTo, _climbEdge;
        private float _climbTime = ClimbTime;
        /// <summary>Climbing the ladder out of the water right now.</summary>
        public bool Climbing => _climb >= 0f;
        /// <summary>Distance walked, for footsteps.</summary>
        public float StepDistance { get; private set; }
        /// <summary>True for the frame you landed after a fall or a jump.</summary>
        public bool Landed { get; private set; }
        /// <summary>True for the frame you hit the water after stepping off the boat.</summary>
        public bool Splashed { get; private set; }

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
        /// <summary>Reduced motion: no camera sway, bob, roll or shake, and a steadier head on the surface.</summary>
        public bool ReduceMotion;
        private float _camY = float.NaN, _lastDt;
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
            OnBoat = false;
            _airborne = false;
            _climb = -1f;
        }

        /// <summary>Starts standing on the boat. <paramref name="feetLocal"/> is where your feet are, in boat space.</summary>
        public void SpawnOnBoat(Vector3 feetLocal, float yaw, Boat boat)
        {
            Spawn(Vector3.Transform(feetLocal + new Vector3(0f, EyeHeight, 0f), boat.World), yaw);
            _local = feetLocal + new Vector3(0f, EyeHeight, 0f);
            _localVel = Vector3.Zero;
            OnBoat = true;
            _grounded = true;
            Surfaced = true;
        }

        public void Update(float dt, float time, InputManager input, GameWorld world)
        {
            _lastDt = dt;
            // --- Look ---
            Yaw += input.Look.X;
            Pitch = MathHelper.Clamp(Pitch + input.Look.Y, -1.53f, 1.53f);
            Landed = false;
            Splashed = false;

            if (_climb >= 0f) { UpdateClimb(dt, world.Boat); UpdateSway(dt, input); return; }
            if (OnBoat && GrabAnchor == null) { UpdateWalk(dt, input, world.Boat); UpdateSway(dt, input); return; }

            // --- Swim intent ---
            Vector3 forward = Camera.DirectionFrom(Yaw, Pitch);
            Vector3 right = new Vector3(MathF.Cos(Yaw), 0f, MathF.Sin(Yaw));
            Vector3 wish = forward * input.Move.Z + right * input.Move.X + Vector3.Up * input.Move.Y;
            if (wish.LengthSquared() > 1f) wish.Normalize();
            bool swimming = wish.LengthSquared() > 0.01f;
            Sprinting = swimming && input.Sprint;

            float waterY = WaterSurface.HeightAt(Position.X, Position.Z, time);
            float floatY = waterY + FloatHeight;
            // Surfaced, with some give: a passing wave mustn't flip you under and back out.
            if (Surfaced) { if (Position.Y < waterY - 0.8f) Surfaced = false; }
            else if (Position.Y > waterY - 0.12f) Surfaced = true;
            // At the surface you stay up until you mean to go down: the dive key, or swimming
            // forward while looking well down (or the scooter pointed down, or being dragged).
            bool diving = input.Move.Y < -0.1f || (input.Move.Z > 0.1f && Pitch < -0.45f)
                || (ScooterThrust && Pitch < -0.3f) || GrabAnchor.HasValue;
            bool holdAtSurface = Surfaced && !diving && !_airborne;
            if (holdAtSurface)
            {
                // Swim along the surface: looking up or a little down just steers.
                Vector3 flat = new Vector3(forward.X, 0f, forward.Z);
                if (flat.LengthSquared() > 1e-4f) flat.Normalize();
                wish = flat * input.Move.Z + right * input.Move.X;
                if (wish.LengthSquared() > 1f) wish.Normalize();
                swimming = wish.LengthSquared() > 0.01f;
                Sprinting = swimming && input.Sprint;
            }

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
            if (holdAtSurface)
            {
                // Ride the waves at floating height: eased, so there's no bounce.
                Velocity.Y = MathHelper.Clamp((floatY - Position.Y) * 4f, -2.5f, 2.5f);
            }
            else if (!_airborne && !Surfaced && Velocity.Y > 0f && Position.Y > floatY - 3f)
            {
                // Coming up: slow down over the last few metres and break the surface gently,
                // instead of shooting out of the water and dropping back in.
                Velocity.Y = MathF.Min(Velocity.Y, MathF.Max(0.9f, (floatY - Position.Y) * 1.8f));
            }
            else if (!_airborne && Position.Y > floatY)
            {
                Velocity.Y -= (9f + Velocity.Y * 2f) * dt;
            }

            Position += Velocity * dt;

            // --- Collisions ---
            if (_airborne)
            {
                // Dropping off the boat: fall freely until you hit the water.
                if (Position.Y < waterY + FloatHeight) { _airborne = false; Splashed = true; }
            }
            else if (Position.Y > waterY + MaxAboveWater)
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

            // --- Climbing out: swim into the back of the dive platform, or a side ladder ---
            if (Surfaced && !_airborne && GrabAnchor == null)
            {
                Vector3 l = Vector3.Transform(Position, world.Boat.Inverse);
                Vector3 wishLocal = Vector3.TransformNormal(wish, world.Boat.Inverse);
                if (Boat.TryBoard(l, wishLocal, input.Move.Y > 0.5f, EyeHeight, out Vector3 to, out Vector3 edge))
                {
                    _climbFrom = l;
                    _climbTo = to;
                    _climbEdge = edge;
                    // Taller climbs take longer: about a second onto the platform, 1.6 s up the side.
                    _climbTime = 0.7f + 0.33f * MathF.Max(0f, to.Y - l.Y);
                    _climb = 0f;
                }
            }

            UpdateSway(dt, input);
        }

        private void UpdateSway(float dt, InputManager input)
        {
            // --- Swim sway for the camera ---
            float speed = Velocity.Length();
            _swimPhase += dt * (1.2f + speed * 0.9f);
            float targetRoll = -input.Move.X * 0.05f + MathF.Sin(_swimPhase * 0.5f) * 0.01f * MathF.Min(speed, 3f);
            _roll += (targetRoll - _roll) * (1f - MathF.Exp(-4f * dt));
            _shakeTime += dt;
        }

        /// <summary>Hauling yourself up the ladder onto the dive platform.</summary>
        private void UpdateClimb(float dt, Boat boat)
        {
            _climb = MathF.Min(1f, _climb + dt / _climbTime);
            // Eased in and out, along a curve: up the ladder close to the hull, over the
            // edge, and down onto your feet, with no corners in the path.
            float t = _climb * _climb * _climb * (_climb * (_climb * 6f - 15f) + 10f);
            Vector3 p0 = _climbFrom, p3 = _climbTo, p2 = _climbEdge;
            Vector3 p1 = new Vector3(
                MathHelper.Lerp(p2.X, p0.X, 0.25f),
                MathHelper.Lerp(p0.Y, p2.Y, 0.85f),
                MathHelper.Lerp(p2.Z, p0.Z, 0.25f));
            float u = 1f - t;
            Vector3 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
            // A gentle hand-over-hand rhythm on the way up (none with reduced motion).
            if (!ReduceMotion) p.Y += MathF.Sin(_climb * MathF.PI * 4f) * 0.035f * (1f - _climb);
            Position = Vector3.Transform(p, boat.World);
            Velocity = Vector3.Zero;
            Surfaced = true;
            Sprinting = false;
            if (_climb >= 1f)
            {
                _climb = -1f;
                OnBoat = true;
                _local = _climbTo;
                _localVel = Vector3.Zero;
                _grounded = true;
                Landed = true;
            }
        }

        /// <summary>Walking on the boat, in the boat's frame.</summary>
        private void UpdateWalk(float dt, InputManager input, Boat boat)
        {
            Surfaced = true;
            // Your look direction in the boat's frame (the boat barely turns, but be exact).
            Vector3 fwdW = new Vector3(MathF.Sin(Yaw), 0f, -MathF.Cos(Yaw));
            Vector3 rightW = new Vector3(MathF.Cos(Yaw), 0f, MathF.Sin(Yaw));
            Vector3 fwd = Vector3.TransformNormal(fwdW, boat.Inverse); fwd.Y = 0f;
            Vector3 right = Vector3.TransformNormal(rightW, boat.Inverse); right.Y = 0f;
            Vector3 wish = fwd * input.Move.Z + right * input.Move.X;
            if (wish.LengthSquared() > 1f) wish.Normalize();
            bool moving = wish.LengthSquared() > 0.01f;
            Sprinting = moving && input.Sprint;
            Vector3 target = wish * ((Sprinting ? RunSpeed : WalkSpeed) * LoadFactor);

            float control = _grounded ? 12f : 2f;
            float k = 1f - MathF.Exp(-control * dt);
            _localVel.X = MathHelper.Lerp(_localVel.X, target.X, k);
            _localVel.Z = MathHelper.Lerp(_localVel.Z, target.Z, k);
            if (_grounded && input.Move.Y > 0.5f) { _localVel.Y = JumpSpeed; _grounded = false; }
            _localVel.Y -= Gravity * dt;

            Vector3 before = _local;
            _local += _localVel * dt;

            // Walls: the deckhouse, the container and the rest, then the rails.
            float feet = _local.Y - EyeHeight;
            // Below deck (or on the stairs) the hull is all round you: the walls of the room stop you instead.
            // (Judged from where you were: a step that would leave the room is stopped by its walls below.)
            bool inside = (Boat.InBelowDeck(before.X, before.Z) || Boat.InBelowDeck(_local.X, _local.Z)) && feet < Boat.MainDeck - 0.05f;
            foreach (var box in Boat.DeckObstacles)
            {
                if (feet + 0.15f > box.Max.Y || _local.Y < box.Min.Y) continue;
                if (inside && box.Min.Y < Boat.BelowFloor - 0.5f) continue;
                PushOutXZ(box, ref _local, ref _localVel);
            }
            if (_local.X >= Boat.SternX - 0.05f && feet > Boat.MainDeck - 0.3f)
            {
                // The rails stop you, except at the gates over the side ladders: step through to jump in.
                float limit = Boat.AtGate(_local.X) ? Boat.DeckHalfWidthAt(_local.X) + 2f : Boat.DeckHalfWidthAt(_local.X);
                if (_local.X > 10.2f) { _local.X = 10.2f; _localVel.X = MathF.Min(_localVel.X, 0f); }
                if (_local.Z > limit) { _local.Z = limit; _localVel.Z = MathF.Min(_localVel.Z, 0f); }
                if (_local.Z < -limit) { _local.Z = -limit; _localVel.Z = MathF.Max(_localVel.Z, 0f); }
            }

            // The boat's decks, steps and platform are solid all the way down: you can't walk or jump
            // into the side of a step or the deck edge and drop through it. Slide along it instead.
            feet = _local.Y - EyeHeight;
            float reach = MathF.Max(feet, before.Y - EyeHeight) + StepUp;
            // (Sampled round your body, so your eyes can't end up inside a wall.)
            float eye = MathF.Min(_local.Y, before.Y);
            if (SolidTopNear(_local.X, _local.Z, eye) > reach)
            {
                if (SolidTopNear(before.X, _local.Z, eye) <= reach) { _local.X = before.X; _localVel.X = 0f; }
                else if (SolidTopNear(_local.X, before.Z, eye) <= reach) { _local.Z = before.Z; _localVel.Z = 0f; }
                else { _local.X = before.X; _local.Z = before.Z; _localVel.X = 0f; _localVel.Z = 0f; }
            }

            // Ceilings: the cabin roof, and the deck over the crew room.
            float ceiling = Boat.CeilingAt(_local.X, _local.Z, before.Y);
            if (_local.Y > ceiling - 0.15f)
            {
                _local.Y = ceiling - 0.15f;
                _localVel.Y = MathF.Min(_localVel.Y, 0f);
            }

            // Floor: deck, steps or platform under your feet, or nothing (over the side).
            bool wasGrounded = _grounded;
            if (Boat.FloorAt(_local.X, _local.Z, MathF.Max(feet, before.Y - EyeHeight) + StepUp, out float floor))
            {
                if (feet <= floor + 0.02f && _localVel.Y <= 0f)
                {
                    if (!wasGrounded && _localVel.Y < -3f) Landed = true;
                    _local.Y = floor + EyeHeight;
                    _localVel.Y = 0f;
                    _grounded = true;
                }
                else if (feet > floor + 0.25f) _grounded = false;
                else if (_grounded && _localVel.Y <= 0f)
                {
                    // Walking down a step: stay glued to it.
                    _local.Y = floor + EyeHeight;
                    _localVel.Y = 0f;
                }
            }
            else _grounded = false;

            if (_grounded)
            {
                float d = new Vector2(_local.X - before.X, _local.Z - before.Z).Length();
                StepDistance += d;
            }

            // Safety net: if you still end up inside the boat, put you back on top of it if it's
            // only a little way up, or drop you into the sea. Never keep walking below the boat.
            float top = Boat.SolidTopAt(_local.X, _local.Z, _local.Y);
            feet = _local.Y - EyeHeight;
            if (top > float.MinValue && feet < top - 0.02f && feet > top - 0.6f)
            {
                _local.Y = top + EyeHeight;
                _localVel.Y = MathF.Max(_localVel.Y, 0f);
                feet = top;
                if (_localVel.Y <= 0f) _grounded = true;
            }

            Position = Vector3.Transform(_local, boat.World);
            Velocity = Vector3.TransformNormal(_localVel, boat.World);

            // Nothing under you, or you've slipped under the boat or below the waterline:
            // you've gone over into the sea.
            bool overWater = top == float.MinValue || top < feet - 3f;
            bool under = top > float.MinValue && feet < top - 0.6f;
            if ((!_grounded && overWater) || under || feet < Boat.LowestFloorAt(_local.X, _local.Z) - 0.8f)
            {
                OnBoat = false;
                _grounded = false;
                _airborne = true;
            }
        }

        /// <summary>The highest solid part of the boat round a walking diver's body (boat space).</summary>
        private static float SolidTopNear(float x, float z, float eye)
        {
            const float r = WalkRadius * 0.8f;
            float top = Boat.SolidTopAt(x, z, eye);
            top = MathF.Max(top, Boat.SolidTopAt(x + r, z, eye));
            top = MathF.Max(top, Boat.SolidTopAt(x - r, z, eye));
            top = MathF.Max(top, Boat.SolidTopAt(x, z + r, eye));
            return MathF.Max(top, Boat.SolidTopAt(x, z - r, eye));
        }

        private static void PushOutXZ(BoundingBox box, ref Vector3 p, ref Vector3 v)
        {
            float cx = MathHelper.Clamp(p.X, box.Min.X, box.Max.X), cz = MathHelper.Clamp(p.Z, box.Min.Z, box.Max.Z);
            float dx = p.X - cx, dz = p.Z - cz;
            float d2 = dx * dx + dz * dz;
            if (d2 >= WalkRadius * WalkRadius) return;
            if (d2 > 1e-8f)
            {
                float d = MathF.Sqrt(d2), push = WalkRadius - d;
                float nx = dx / d, nz = dz / d;
                p.X += nx * push; p.Z += nz * push;
                float into = v.X * nx + v.Z * nz;
                if (into < 0f) { v.X -= nx * into; v.Z -= nz * into; }
                return;
            }
            // Inside the box: leave by the nearest side.
            float l = p.X - box.Min.X, r = box.Max.X - p.X, b = p.Z - box.Min.Z, f = box.Max.Z - p.Z;
            float m = MathF.Min(MathF.Min(l, r), MathF.Min(b, f));
            if (m == l) { p.X = box.Min.X - WalkRadius; v.X = MathF.Min(v.X, 0f); }
            else if (m == r) { p.X = box.Max.X + WalkRadius; v.X = MathF.Max(v.X, 0f); }
            else if (m == b) { p.Z = box.Min.Z - WalkRadius; v.Z = MathF.Min(v.Z, 0f); }
            else { p.Z = box.Max.Z + WalkRadius; v.Z = MathF.Max(v.Z, 0f); }
        }

        /// <summary>Places the camera at the diver's eyes with a little swimming bob.</summary>
        public void ApplyToCamera(Camera camera)
        {
            if (ReduceMotion)
            {
                // Floating on the surface the waves lift you: ease the eye height instead of following every wave.
                float y = Position.Y;
                bool floating = Surfaced && !OnBoat && _climb < 0f && !_airborne;
                if (floating && !float.IsNaN(_camY) && MathF.Abs(_camY - y) < 1.5f)
                    y = _camY + (y - _camY) * (1f - MathF.Exp(-1.5f * _lastDt));
                _camY = y;
                camera.Position = new Vector3(Position.X, y, Position.Z);
                camera.Yaw = Yaw;
                camera.Pitch = Pitch;
                camera.Roll = 0f;
                return;
            }
            _camY = float.NaN;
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
