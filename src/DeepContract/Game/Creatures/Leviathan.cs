using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.World;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// Something very long that owns the drop-off and the abyss. Nearly blind; it hunts
    /// by sound. Sprinting, scooters, harpoons and sonar pings all bring it in. It can't
    /// be stunned or scared off: go quiet, or throw a noise-maker somewhere else.
    /// </summary>
    public sealed class Leviathan : Creature
    {
        protected override bool Roams => false;

        public const float TerritoryX = 245f;
        public const int Segments = 18;
        private const float SegmentSpacing = 1.7f;
        private const float SwallowRadius = 3f;

        private readonly SpineChain _spine;
        private readonly Vector3[] _waypoints = new Vector3[6];
        private int _waypoint;
        private float _quietTime;
        private float _jaw;

        public Leviathan(Vector3 home, int seed) : base(CreatureCatalog.Leviathan, home, seed)
        {
            _spine = new SpineChain(Segments, SegmentSpacing, home, -Vector3.UnitX);
            SetState(CreatureState.Patrol);
        }

        /// <summary>Out over the drop or the abyss (with some slack either way).</summary>
        public static bool InTerritory(float x, float z, float margin) => WorldLayout.ProfileX(x, z) >= TerritoryX + margin;

        public float BodyLength => Segments * SegmentSpacing;
        public Vector3 Head => Position;
        public Vector3[] Spine => _spine.Joints;

        /// <summary>Distance from a point to the nearest part of its body.</summary>
        public float DistanceTo(Vector3 p)
        {
            float best = float.MaxValue;
            Vector3[] j = _spine.Joints;
            for (int i = 0; i < j.Length; i += 3) best = MathF.Min(best, Vector3.Distance(p, j[i]));
            return best;
        }

        private void PlanRoute()
        {
            // Waypoints around its home, always out over the drop or the abyss.
            for (int i = 0; i < _waypoints.Length; i++)
            {
                float x = Home.X, z = Home.Z;
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    float a = Rng.Angle(), r = Rng.Range(20f, 130f);
                    x = Home.X + MathF.Cos(a) * r;
                    z = Home.Z + MathF.Sin(a) * r;
                    if (InTerritory(x, z, 20f)) break;
                }
                float ground = W.World.Seabed.HeightAt(x, z);
                _waypoints[i] = new Vector3(x, MathF.Min(ground + Rng.Range(10f, 35f), -60f), z);
            }
        }

        protected override void Think(float dt)
        {
            if (_waypoints[0] == Vector3.Zero) PlanRoute();

            // Listening: noises in the water and divers' own movement.
            float heard = W.Noise.Loudest(Position, Def.HearingRange, out Vector3 noiseAt);
            if (!InTerritory(noiseAt.X, noiseAt.Z, -15f)) heard = 0f;
            Prey loudest = null;
            float loudestK = 0f;
            foreach (var p in W.Prey)
            {
                if (!p.Alive || p.Surfaced || !InTerritory(p.Position.X, p.Position.Z, -15f)) continue;
                float d = Vector3.Distance(p.Position, Position);
                float k = p.Noise * Def.HearingRange / MathF.Max(d, 1f);
                if (d < Def.SightRange && p.TorchPower > 0.3f) k = MathF.Max(k, 2f); // bumped into you
                if (k > loudestK) { loudestK = k; loudest = p; }
            }

            switch (State)
            {
                case CreatureState.Idle:
                case CreatureState.Patrol:
                {
                    Vector3 wp = _waypoints[_waypoint];
                    if (Vector3.Distance(Position, wp) < 6f) _waypoint = (_waypoint + 1) % _waypoints.Length;
                    MoveTo(wp, Def.PatrolSpeed, dt, 4f);
                    if (heard > 1f && heard >= loudestK) { LastKnown = noiseAt; Target = null; SetState(CreatureState.Investigate); }
                    else if (loudestK > 1f) { Target = loudest; LastKnown = loudest.Position; SetState(CreatureState.Investigate); }
                    break;
                }

                case CreatureState.Investigate:
                {
                    if (heard > 1f && heard >= loudestK) LastKnown = noiseAt;
                    else if (loudestK > 1f) { Target = loudest; LastKnown = loudest.Position; }
                    MoveTo(LastKnown, 5f, dt, 3f);

                    if (loudest != null && loudestK > 2f && Vector3.Distance(loudest.Position, Position) < 30f)
                    {
                        Target = loudest;
                        _quietTime = 0f;
                        Target.Effects.Scare(0.8f);
                        SetState(CreatureState.Chase);
                    }
                    else if (Vector3.Distance(Position, LastKnown) < 4f && StateTime > 3f && heard < 1f && loudestK < 1f)
                        SetState(CreatureState.Patrol);
                    else if (StateTime > 25f) SetState(CreatureState.Patrol);
                    break;
                }

                case CreatureState.Chase:
                {
                    if (Target == null || !Target.Alive || Target.Surfaced || !InTerritory(Target.Position.X, Target.Position.Z, -25f))
                    {
                        SetState(CreatureState.Patrol);
                        break;
                    }
                    float dist = Vector3.Distance(Target.Position, Position);
                    bool sensed = Target.Noise * Def.HearingRange > dist * 0.7f || dist < Def.SightRange;
                    _quietTime = sensed ? 0f : _quietTime + dt;
                    if (sensed) LastKnown = Target.Position;
                    // A noise-maker is more interesting than a diver who's gone quiet.
                    if (heard > 2.5f && !sensed) { LastKnown = noiseAt; SetState(CreatureState.Investigate); break; }
                    if (_quietTime > 2.5f) { SetState(CreatureState.Investigate); break; }
                    MoveTo(LastKnown, Def.ChaseSpeed, dt, 1f);
                    if (dist < SwallowRadius)
                    {
                        Target.Effects.Swallow(this);
                        Target = null;
                        Cooldown = 10f;
                        SetState(CreatureState.Patrol);
                    }
                    break;
                }

                default:
                    SetState(CreatureState.Patrol);
                    break;
            }
        }

        protected override void Integrate(float dt)
        {
            base.Integrate(dt);
            // Never comes up out of the deep: pushed back out past the edge of its territory.
            float px = WorldLayout.ProfileX(Position.X, Position.Z);
            if (px < TerritoryX - 30f)
            {
                Vector2 d = WorldLayout.DeepDir;
                float push = TerritoryX - 30f - px;
                Position.X += d.X * push;
                Position.Z += d.Y * push;
                float along = Velocity.X * d.X + Velocity.Z * d.Y;
                if (along < 0f) { Velocity.X -= d.X * along; Velocity.Z -= d.Y * along; }
            }
            if (Position.Y > -30f) { Position.Y = -30f; if (Velocity.Y > 0f) Velocity.Y = 0f; }
        }

        protected override void Animate(float dt)
        {
            _spine.Follow(Position);
            float open = State == CreatureState.Chase ? MathHelper.Clamp(1.2f - Vector3.Distance(Target?.Position ?? Position, Position) / 25f, 0.15f, 1f) : 0.1f;
            _jaw += (open - _jaw) * (1f - MathF.Exp(-4f * dt));
        }

        public override void Draw(ICreaturePainter p, float time)
        {
            Vector3[] j = _spine.Joints;
            Vector3 headFwd = j[0] - j[1];
            Matrix head = Basis(j[0], headFwd, 1f);
            p.Part(CreaturePart.LeviHead, head, Vector3.Zero);
            p.Part(CreaturePart.LeviJaw, Matrix.CreateRotationZ(-_jaw * 0.6f) * Matrix.CreateTranslation(-0.6f, -0.4f, 0f) * head, Vector3.Zero);
            Vector3 eye = new Vector3(0.03f, 0.12f, 0.1f);
            p.Part(CreaturePart.Eye, Matrix.CreateTranslation(0.9f, 0.55f, 0.95f) * head, eye);
            p.Part(CreaturePart.Eye, Matrix.CreateTranslation(0.9f, 0.55f, -0.95f) * head, eye);
            for (int i = 1; i < j.Length - 1; i++)
            {
                float taper = 1f - i / (float)j.Length * 0.75f;
                float roll = MathF.Sin(time * 1.5f - i * 0.4f) * 0.15f;
                Matrix seg = Basis(j[i], j[i - 1] - j[i], 1f, roll);
                seg = Matrix.CreateScale(1f, taper, taper) * seg;
                p.Part(CreaturePart.LeviSegment, seg, Vector3.Zero);
                if (i % 3 == 1) p.Part(CreaturePart.LeviFin, seg, Vector3.Zero);
            }
            int last = j.Length - 1;
            p.Part(CreaturePart.LeviTail, Matrix.CreateRotationX(MathF.Sin(time * 2f) * 0.4f) * Basis(j[last], j[last - 1] - j[last], 0.8f), Vector3.Zero);
        }
    }
}
