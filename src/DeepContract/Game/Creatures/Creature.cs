using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.World;

namespace DeepContract.Game.Creatures
{
    /// <summary>Everything a creature can sense or affect this frame.</summary>
    public sealed class CreatureWorld
    {
        public GameWorld World;
        public NoiseSystem Noise;
        public Distractions Distractions;
        public Prey[] Prey;
        public float Time;
        /// <summary>The start-of-shift grace period: nothing hunts (see <see cref="CreatureDirector.GraceSeconds"/>).</summary>
        public bool Calm;
    }

    /// <summary>Meshes a creature is drawn from (see <see cref="CreatureMeshes"/>).</summary>
    public enum CreaturePart
    {
        JawHead, JawLower, JawBody, JawTail, LureBulb,
        ShiverFish,
        StranglerBulb, StranglerTendril,
        CrawlerBody, CrawlerHead, CrawlerLeg,
        LeviHead, LeviJaw, LeviSegment, LeviFin, LeviTail,
        Eye,
        // Other divers (co-op).
        DiverBody, DiverFin, DiverStripe, DiverLamp,
        RayBody, RayWing,
        EelHead, EelSegment,
        BellCap, BellThread,
        // A crewmate standing on deck (arms down, fins on the feet).
        DiverStand,
        ClamShell, ClamLure,
        WatcherBody, WatcherFace, WatcherLimb,
    }

    /// <summary>Draws creature parts; implemented by the renderer.</summary>
    public interface ICreaturePainter
    {
        void Part(CreaturePart part, Matrix world, Vector3 emissive);
    }

    /// <summary>
    /// Shared creature behaviour: a state machine (<see cref="CreatureState"/>), senses
    /// (a sight cone that depends on light, hearing, torch and flare light on itself),
    /// steering that stays off the seabed and inside the site, and stun handling.
    /// Each kind decides what to do with these in <see cref="Think"/>.
    /// </summary>
    public abstract class Creature
    {
        public readonly CreatureDef Def;
        public Vector3 Position;
        public Vector3 Velocity;
        public Vector3 Forward = Vector3.UnitX;
        public Vector3 Home;
        /// <summary>0 for the ordinary animal, else a mutated Nereid strain (see <see cref="Strains"/>).</summary>
        public byte Strain;
        public CreatureState State { get; private set; } = CreatureState.Idle;
        public float StateTime { get; private set; }
        public float StunTime { get; private set; }
        /// <summary>Who it's after (or null).</summary>
        public Prey Target;
        public Vector3 LastKnown;

        protected CreatureWorld W;
        protected float Cooldown;
        protected SeededRandom Rng;
        private CreatureState _beforeStun;

        protected Creature(CreatureDef def, Vector3 home, int seed)
        {
            Def = def;
            Home = home;
            Position = home;
            Rng = new SeededRandom(seed);
        }

        /// <summary>Where the harpoon has to hit.</summary>
        public virtual Vector3 HitCenter => Position;
        /// <summary>For the sonar: worth showing at all?</summary>
        public virtual bool Detectable => true;

        public void Update(float dt, CreatureWorld w)
        {
            W = w;
            StateTime += dt;
            Cooldown = MathF.Max(0f, Cooldown - dt);
            if (StunTime > 0f)
            {
                StunTime -= dt;
                Velocity *= MathF.Exp(-3f * dt);
                Velocity.Y -= 0.3f * dt;
                Integrate(dt);
                if (StunTime <= 0f) SetState(_beforeStun == CreatureState.Attack ? CreatureState.Flee : _beforeStun);
                Animate(dt);
                return;
            }
            if (Calm(dt)) return;
            if (LeaveBoat(dt)) return;
            Think(dt);
            Integrate(dt);
            Animate(dt);
        }

        // ---------- House rules: the grace period and the boat ----------

        /// <summary>Creatures that wander off their spot (stranglers are rooted).</summary>
        protected virtual bool Roams => true;
        /// <summary>After being sent away from the boat, wander from there (false: it has a lair or wreck to go back to).</summary>
        protected virtual bool MovesHome => true;

        /// <summary>How close to the boat counts as hanging around it, and how long that may last.</summary>
        public const float BoatRadius = 32f;
        public const float BoatLimit = 120f;
        private const float BoatLeaveTo = 60f;
        private float _nearBoat;
        private bool _leaving;

        /// <summary>Seconds this one has spent near the boat without leaving (for tests).</summary>
        public float NearBoatSeconds => _nearBoat;

        /// <summary>Forget whoever it was after and go back to its own business.</summary>
        public virtual void GiveUp()
        {
            Target = null;
            SetState(CreatureState.Patrol);
        }

        /// <summary>During the grace period nothing hunts: drop any chase.</summary>
        private bool Calm(float dt)
        {
            if (!W.Calm || Target == null) return false;
            GiveUp();
            return false;
        }

        /// <summary>
        /// Nothing camps the boat: after <see cref="BoatLimit"/> seconds within
        /// <see cref="BoatRadius"/> of it, a creature gives up and swims well away,
        /// and makes its home out there.
        /// </summary>
        private bool LeaveBoat(float dt)
        {
            if (!Roams) return false;
            Vector3 boat = W.World.Boat.Position;
            float dx = Position.X - boat.X, dz = Position.Z - boat.Z;
            float dist = MathF.Sqrt(dx * dx + dz * dz);
            if (_leaving)
            {
                if (dist > BoatLeaveTo)
                {
                    _leaving = false;
                    _nearBoat = 0f;
                    if (MovesHome) Home = Position;
                    Cooldown = MathF.Max(Cooldown, 20f);
                    SetState(CreatureState.Patrol);
                    return false;
                }
                Target = null;
                SetState(CreatureState.Flee);
                MoveAwayFrom(boat, MathF.Max(Def.PatrolSpeed * 1.5f, Def.ChaseSpeed * 0.7f), dt);
                Integrate(dt);
                Animate(dt);
                return true;
            }
            _nearBoat = dist < BoatRadius ? _nearBoat + dt : MathF.Max(0f, _nearBoat - dt * 0.5f);
            if (_nearBoat < BoatLimit) return false;
            GiveUp();
            _leaving = true;
            return true;
        }

        // ---------- Co-op puppets ----------
        // On a crew member's machine creatures don't think: they follow the host's
        // snapshots (position, velocity, facing, state, target) and only animate.

        private Vector3 _netPos, _netVel, _netFwd = Vector3.UnitX;
        private bool _hasNet;

        public void ApplyNet(Vector3 pos, Vector3 vel, Vector3 fwd, CreatureState state, Prey target, float a, float b)
        {
            if (!_hasNet || Vector3.DistanceSquared(pos, Position) > 100f) Position = pos;
            _hasNet = true;
            _netPos = pos;
            _netVel = vel;
            if (fwd.LengthSquared() > 0.01f) _netFwd = fwd;
            if (state != State) SetState(state);
            Target = target;
            SetNetExtra(a, b);
        }

        public void UpdatePuppet(float dt, CreatureWorld w)
        {
            W = w;
            StateTime += dt;
            _netPos += _netVel * dt;
            Position = Vector3.Lerp(Position, _netPos, 1f - MathF.Exp(-8f * dt));
            Velocity = _netVel;
            Forward = Vector3.Normalize(Vector3.Lerp(Forward, _netFwd, 1f - MathF.Exp(-8f * dt)));
            Animate(dt);
        }

        /// <summary>Co-op: the host stopped sending this one (it dozed off), so stop extrapolating.</summary>
        public void HoldPuppet()
        {
            _netVel = Vector3.Zero;
            Velocity = Vector3.Zero;
        }

        /// <summary>Kind-specific state a puppet needs to draw itself (e.g. a tendril's reach).</summary>
        public virtual void GetNetExtra(out float a, out float b) { a = 0f; b = 0f; }
        protected virtual void SetNetExtra(float a, float b) { }

        protected abstract void Think(float dt);
        protected virtual void Animate(float dt) { }
        public abstract void Draw(ICreaturePainter painter, float time);

        protected void SetState(CreatureState s)
        {
            if (State == s) return;
            State = s;
            StateTime = 0f;
        }

        /// <summary>Hit by the stun harpoon. Returns false if it doesn't care.</summary>
        public virtual bool Stun(float seconds)
        {
            if (Def.StunImmune) return false;
            if (State != CreatureState.Stunned) _beforeStun = State;
            StunTime = seconds;
            SetState(CreatureState.Stunned);
            OnStunned();
            return true;
        }

        protected virtual void OnStunned() { }

        // ---------- Senses ----------

        /// <summary>The closest living, underwater diver within range (or null).</summary>
        protected Prey NearestPrey(float maxDist)
        {
            Prey best = null;
            float bestD = maxDist;
            foreach (var p in W.Prey)
            {
                if (!p.Alive || p.Surfaced) continue;
                float d = Vector3.Distance(p.Position, Position);
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        /// <summary>
        /// Can it see this diver? A lit torch makes you visible from the full sight range;
        /// in the dark only from <see cref="CreatureDef.DarkSight"/> of it.
        /// </summary>
        protected bool CanSee(Prey p)
        {
            if (p == null || !p.Alive || p.Surfaced) return false;
            Vector3 d = p.Position - Position;
            float dist = d.Length();
            float range = Def.SightRange * (p.TorchPower > 0.3f ? 1f : Def.DarkSight);
            if (dist > range) return false;
            if (dist < 2.5f) return true;
            return Vector3.Dot(d / dist, Forward) >= Def.SightCos;
        }

        /// <summary>Can it hear this diver's own movement?</summary>
        protected bool Hears(Prey p)
        {
            if (p == null || !p.Alive || p.Surfaced) return false;
            float dist = Vector3.Distance(p.Position, Position);
            return p.Noise * Def.HearingRange > dist;
        }

        /// <summary>How strongly a diver's torch beam is shining on this creature (0..1).</summary>
        protected float TorchOnMe(Prey p, float range)
        {
            if (p == null || !p.Alive || p.TorchPower <= 0.05f) return 0f;
            Vector3 d = HitCenter - p.TorchPos;
            float dist = d.Length();
            if (dist > range || dist < 0.01f) return 0f;
            float cos = Vector3.Dot(d / dist, p.TorchDir);
            if (cos < 0.88f) return 0f;
            return p.TorchPower * (1f - dist / range) * MathHelper.Clamp((cos - 0.88f) / 0.06f, 0f, 1f);
        }

        /// <summary>Flare light reaching this creature (0 if it doesn't care about flares).</summary>
        protected float FlareOnMe(out Vector3 flarePos)
        {
            flarePos = default;
            if (Def.FlareImmune) return 0f;
            return W.Distractions.FlareAt(Position, out flarePos);
        }

        // ---------- Movement ----------

        protected void Steer(Vector3 desiredVelocity, float dt)
        {
            Velocity = Vector3.Lerp(Velocity, desiredVelocity, 1f - MathF.Exp(-Def.Agility * dt));
        }

        protected void MoveTo(Vector3 target, float speed, float dt, float slowRadius = 2f)
        {
            Vector3 d = target - Position;
            float dist = d.Length();
            if (dist < 0.01f) { Steer(Vector3.Zero, dt); return; }
            float s = speed * MathF.Min(1f, dist / slowRadius);
            Steer(d / dist * s, dt);
        }

        protected void MoveAwayFrom(Vector3 threat, float speed, float dt)
        {
            Vector3 d = Position - threat;
            d.Y *= 0.3f;
            if (d.LengthSquared() < 1e-4f) d = Vector3.UnitX;
            d.Normalize();
            Steer(d * speed, dt);
        }

        /// <summary>A random point near home to wander to.</summary>
        protected Vector3 WanderPoint(float radius, float minHeight, float maxHeight)
        {
            float a = Rng.Angle(), r = Rng.Range(radius * 0.3f, radius);
            float x = Home.X + MathF.Cos(a) * r, z = Home.Z + MathF.Sin(a) * r;
            float ground = W.World.Seabed.HeightAt(x, z);
            return new Vector3(x, MathF.Min(ground + Rng.Range(minHeight, maxHeight), -2f), z);
        }

        protected virtual void Integrate(float dt)
        {
            Position += Velocity * dt;
            float floor = W.World.Seabed.HeightAt(Position.X, Position.Z) + Def.Clearance;
            if (Position.Y < floor)
            {
                Position.Y = floor;
                if (Velocity.Y < 0f) Velocity.Y = 0f;
            }
            if (Position.Y > -1f) { Position.Y = -1f; if (Velocity.Y > 0f) Velocity.Y = 0f; }

            // Turn to face where it's going.
            float speed = Velocity.Length();
            if (speed > 0.05f)
                Forward = Vector3.Normalize(Vector3.Lerp(Forward, Velocity / speed, 1f - MathF.Exp(-6f * dt)));
        }

        /// <summary>
        /// Builds a transform whose local +X points along <paramref name="fwd"/>, +Y up and
        /// +Z to the side (the convention all creature meshes are built in).
        /// </summary>
        public static Matrix Basis(Vector3 pos, Vector3 fwd, float scale = 1f, float roll = 0f)
        {
            if (fwd.LengthSquared() < 1e-6f) fwd = Vector3.UnitX;
            fwd.Normalize();
            Vector3 up0 = MathF.Abs(fwd.Y) > 0.97f ? Vector3.UnitX : Vector3.UnitY;
            Vector3 side = Vector3.Normalize(Vector3.Cross(fwd, up0));
            Vector3 up = Vector3.Cross(side, fwd);
            if (roll != 0f)
            {
                float c = MathF.Cos(roll), s = MathF.Sin(roll);
                Vector3 up2 = up * c + side * s;
                side = side * c - up * s;
                up = up2;
            }
            var m = Matrix.Identity;
            m.Right = fwd * scale;
            m.Up = up * scale;
            m.Backward = side * scale;
            m.Translation = pos;
            return m;
        }
    }

    /// <summary>
    /// A follow-the-leader chain of joints (eel bodies, tendrils): the head moves and
    /// every joint trails the one in front at a fixed spacing.
    /// </summary>
    public sealed class SpineChain
    {
        public readonly Vector3[] Joints;
        public readonly float Spacing;

        public SpineChain(int joints, float spacing, Vector3 head, Vector3 backwards)
        {
            Joints = new Vector3[joints];
            Spacing = spacing;
            if (backwards.LengthSquared() < 1e-6f) backwards = -Vector3.UnitX;
            backwards.Normalize();
            for (int i = 0; i < joints; i++) Joints[i] = head + backwards * (spacing * i);
        }

        public void Follow(Vector3 head)
        {
            Joints[0] = head;
            for (int i = 1; i < Joints.Length; i++)
            {
                Vector3 d = Joints[i] - Joints[i - 1];
                float len = d.Length();
                if (len > Spacing && len > 1e-5f) Joints[i] = Joints[i - 1] + d / len * Spacing;
            }
        }
    }
}
