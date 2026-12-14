using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// A long, see-through eel from the deep water past the wrecks. It's blind: torchlight and
    /// flares mean nothing to it, but it hears very well. Swimming makes noise, sprinting a lot,
    /// keeping still none, so freeze when you see its faint glowing spine, and let it drift past.
    /// A noise-maker draws it off.
    /// </summary>
    public sealed class GlassEel : Creature
    {
        public const int Joints = 11;
        private const float Spacing = 0.34f;

        private readonly SpineChain _spine;
        private Vector3 _goal;
        private Vector3 _threat;
        private float _lost;
        private float _wave;

        public GlassEel(Vector3 home, int seed) : base(CreatureCatalog.GlassEel, home, seed)
        {
            _spine = new SpineChain(Joints, Spacing, home, -Vector3.UnitX);
            _goal = home;
            SetState(CreatureState.Patrol);
        }

        public Vector3[] Spine => _spine.Joints;
        public override Vector3 HitCenter => Position;

        protected override void Think(float dt)
        {
            switch (State)
            {
                case CreatureState.Idle:
                case CreatureState.Patrol:
                {
                    if (Vector3.Distance(Position, _goal) < 2f || StateTime > 16f)
                    {
                        _goal = WanderPoint(40f, 5f, 14f);
                        SetState(CreatureState.Patrol);
                    }
                    MoveTo(_goal, Def.PatrolSpeed, dt, 3f);
                    if (Cooldown > 0f) break;
                    if (Listen()) break;
                    // A loud noise somewhere (a sonar ping, a noise-maker, a harpoon): go and look.
                    if (W.Noise.Loudest(Position, Def.HearingRange, out Vector3 at) > 0.5f)
                    {
                        LastKnown = at;
                        SetState(CreatureState.Investigate);
                    }
                    break;
                }

                case CreatureState.Investigate:
                    MoveTo(LastKnown, Def.PatrolSpeed * 1.8f, dt, 1.5f);
                    if (Listen()) break;
                    if (W.Noise.Loudest(Position, Def.HearingRange, out Vector3 louder) > 0.5f) LastKnown = louder;
                    if (Vector3.Distance(Position, LastKnown) < 2f || StateTime > 12f) SetState(CreatureState.Patrol);
                    break;

                case CreatureState.Chase:
                {
                    if (Target == null || !Target.Alive || Target.Surfaced) { Target = null; SetState(CreatureState.Patrol); break; }
                    float dist = Vector3.Distance(Target.Position, Position);
                    bool heard = Hears(Target) || dist < 1.8f;
                    _lost = heard ? 0f : _lost + dt;
                    if (heard) LastKnown = Target.Position;
                    // You went quiet: it loses you and casts about where it last heard you.
                    if (_lost > 2.5f || StateTime > 25f) { Target = null; Cooldown = 6f; SetState(CreatureState.Investigate); break; }
                    MoveTo(LastKnown, Def.ChaseSpeed, dt, 0.4f);
                    if (dist < 1.4f && Cooldown <= 0f)
                    {
                        Vector3 dir = dist > 0.01f ? (Target.Position - Position) / dist : Vector3.Up;
                        Target.Effects.Hit(this, Def.AirDamage, dir * 3.5f);
                        _threat = Target.Position;
                        Cooldown = 10f;
                        SetState(CreatureState.Flee);
                    }
                    break;
                }

                case CreatureState.Flee:
                    MoveAwayFrom(_threat, Def.ChaseSpeed * 0.8f, dt);
                    if (StateTime > 3f) SetState(Target != null ? CreatureState.Chase : CreatureState.Patrol);
                    break;

                default:
                    SetState(CreatureState.Patrol);
                    break;
            }
        }

        /// <summary>Hears a diver moving nearby: go after them.</summary>
        private bool Listen()
        {
            foreach (var p in W.Prey)
            {
                if (!Hears(p)) continue;
                Target = p;
                LastKnown = p.Position;
                _lost = 0f;
                p.Effects.Scare(0.3f);
                SetState(CreatureState.Chase);
                return true;
            }
            return false;
        }

        protected override void OnStunned() => Cooldown = MathF.Max(Cooldown, 8f);

        protected override void Animate(float dt)
        {
            _wave += dt * (2f + Velocity.Length() * 1.6f);
            _spine.Follow(Position);
            // A gentle S-curve down the body as it swims.
            Vector3 side = Vector3.Cross(Forward, Vector3.Up);
            if (side.LengthSquared() > 1e-4f)
            {
                side.Normalize();
                Vector3[] j = _spine.Joints;
                for (int i = 2; i < j.Length; i++) j[i] += side * (MathF.Sin(_wave - i * 0.7f) * 0.02f * i * dt * 30f);
            }
        }

        public override void Draw(ICreaturePainter p, float time)
        {
            Vector3[] j = _spine.Joints;
            Vector3 glow = new Vector3(0.12f, 0.2f, 0.24f) * (0.8f + 0.2f * MathF.Sin(time * 2f + Position.Z));
            bool hunting = State == CreatureState.Chase;
            p.Part(CreaturePart.EelHead, Basis(j[0], Forward), hunting ? glow * 2.2f : glow);
            for (int i = 1; i < j.Length; i++)
            {
                Vector3 d = j[i - 1] - j[i];
                float taper = 1f - i / (float)(j.Length + 2);
                p.Part(CreaturePart.EelSegment, Matrix.CreateScale(1f, taper, taper) * Basis(j[i], d), glow * taper);
            }
        }
    }
}
