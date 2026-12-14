using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// A swarm of small silver fish on the reef and in the kelp. Drawn to torchlight and
    /// noise; once it reaches you it swirls around your head nibbling the hoses, which
    /// bleeds air. Turn the torch off and keep still and it loses interest. Flares and
    /// loud noises scatter it.
    /// </summary>
    public sealed class ReefShiver : Creature
    {
        public const int FishCount = 22;
        private const float AttackLimit = 5f;

        private readonly Vector3[] _fish = new Vector3[FishCount];
        private readonly Vector3[] _fishVel = new Vector3[FishCount];
        private readonly Vector3[] _offsets = new Vector3[FishCount];
        private Vector3 _wander;
        private Vector3 _threat;
        private float _attackTime;
        private float _lostTime;

        public ReefShiver(Vector3 home, int seed) : base(CreatureCatalog.ReefShiver, home, seed)
        {
            for (int i = 0; i < FishCount; i++)
            {
                // A shell around the centre, so an attacking swarm circles your head rather than your eyeballs.
                Vector3 o = new Vector3(Rng.Range(-1f, 1f), Rng.Range(-0.5f, 0.5f), Rng.Range(-1f, 1f));
                if (o.LengthSquared() < 1e-3f) o = Vector3.UnitX;
                _offsets[i] = Vector3.Normalize(o) * Rng.Range(0.75f, 1f);
                _fish[i] = home + _offsets[i] * 1.5f;
            }
            _wander = home;
            SetState(CreatureState.Patrol);
        }

        protected override void Think(float dt)
        {
            // Bright light or a big bang nearby: scatter.
            float flare = FlareOnMe(out Vector3 flarePos);
            float bang = W.Noise.Loudest(Position, Def.HearingRange, out Vector3 bangPos);
            if (State != CreatureState.Flee && (flare > 0.1f || bang > 2.5f))
            {
                _threat = flare > 0.1f ? flarePos : bangPos;
                Cooldown = 10f;
                SetState(CreatureState.Flee);
            }

            switch (State)
            {
                case CreatureState.Idle:
                case CreatureState.Patrol:
                {
                    if (Vector3.Distance(Position, _wander) < 2f || StateTime > 14f)
                    {
                        _wander = WanderPoint(22f, 1.5f, 6f);
                        SetState(CreatureState.Patrol);
                    }
                    MoveTo(_wander, Def.PatrolSpeed, dt, 3f);
                    if (Cooldown > 0f) break;
                    Prey p = NearestPrey(Def.SightRange);
                    if (p != null && (CanSee(p) && p.TorchPower > 0.3f || Hears(p)))
                    {
                        Target = p;
                        _lostTime = 0f;
                        SetState(CreatureState.Investigate);
                    }
                    break;
                }

                case CreatureState.Investigate:
                {
                    if (!Valid(Target)) { SetState(CreatureState.Patrol); break; }
                    bool sensed = (CanSee(Target) && Target.TorchPower > 0.3f) || Hears(Target)
                                  || Vector3.Distance(Target.Position, Position) < 4f;
                    _lostTime = sensed ? 0f : _lostTime + dt;
                    if (sensed) LastKnown = Target.Position;
                    // Lost you, or chased for long enough: bored, and it won't come back for a while.
                    if (_lostTime > 3f || StateTime > 20f) { Cooldown = 30f; Target = null; SetState(CreatureState.Patrol); break; }
                    MoveTo(LastKnown, Def.ChaseSpeed, dt, 1f);
                    if (Vector3.Distance(Target.Position, Position) < 3f)
                    {
                        _attackTime = 0f;
                        SetState(CreatureState.Attack);
                    }
                    break;
                }

                case CreatureState.Attack:
                {
                    if (!Valid(Target)) { SetState(CreatureState.Patrol); break; }
                    float dist = Vector3.Distance(Target.Position, Position);
                    MoveTo(Target.Position, Def.ChaseSpeed * 1.4f, dt, 0.8f);
                    if (dist < 3f)
                    {
                        Target.Effects.Drain(this, Def.AirDamage * dt);
                        Target.Effects.Scare(0.08f * dt);
                        _attackTime += dt;
                    }
                    if (_attackTime > AttackLimit)
                    {
                        // Sated, for now.
                        _threat = Target.Position;
                        Cooldown = 75f;
                        _wander = WanderPoint(22f, 1.5f, 6f);
                        SetState(CreatureState.Flee);
                    }
                    else if (dist > 7f) { Cooldown = 30f; Target = null; SetState(CreatureState.Patrol); }
                    break;
                }

                case CreatureState.Flee:
                    MoveAwayFrom(_threat, Def.ChaseSpeed * 1.2f, dt);
                    if (StateTime > 7f) { Target = null; SetState(CreatureState.Patrol); }
                    break;

                default:
                    SetState(CreatureState.Patrol);
                    break;
            }
        }

        private static bool Valid(Prey p) => p != null && p.Alive && !p.Surfaced;

        protected override void OnStunned()
        {
            // A harpoon through a swarm just scatters it.
            for (int i = 0; i < FishCount; i++) _fishVel[i] += _offsets[i] * 6f;
        }

        protected override void Animate(float dt)
        {
            bool attacking = State == CreatureState.Attack && Target != null;
            Vector3 centre = attacking ? Target.Position : Position;
            float radius = attacking ? 1.5f : State == CreatureState.Flee || State == CreatureState.Stunned ? 3.5f : 1.8f;
            float t = W.Time;
            for (int i = 0; i < FishCount; i++)
            {
                Vector3 o = _offsets[i];
                float a = t * (attacking ? 2.4f : 0.7f) + i * 0.9f;
                Vector3 orbit = new Vector3(MathF.Cos(a) * o.X - MathF.Sin(a) * o.Z, o.Y + MathF.Sin(a * 1.3f) * 0.2f, MathF.Sin(a) * o.X + MathF.Cos(a) * o.Z);
                Vector3 want = centre + orbit * radius;
                Vector3 desired = (want - _fish[i]) * 3f + Velocity;
                _fishVel[i] = Vector3.Lerp(_fishVel[i], desired, 1f - MathF.Exp(-4f * dt));
                _fish[i] += _fishVel[i] * dt;
            }
        }

        public override void Draw(ICreaturePainter p, float time)
        {
            for (int i = 0; i < FishCount; i++)
            {
                Vector3 v = _fishVel[i];
                if (v.LengthSquared() < 0.01f) v = Forward;
                float wiggle = MathF.Sin(time * 14f + i) * 0.25f;
                p.Part(CreaturePart.ShiverFish, Matrix.CreateRotationY(wiggle) * Basis(_fish[i], v, 0.8f + (i % 3) * 0.15f), new Vector3(0.05f, 0.07f, 0.08f));
            }
        }
    }
}
