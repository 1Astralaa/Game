using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// A broad, sand-coloured ray that lies buried on open seabed with only its eyes showing.
    /// Swim low over it and it bursts up out of the silt and lashes you with its barbed tail
    /// (air lost), then glides off and buries itself somewhere else. Watch for two small
    /// glints on the sand, and swim over open ground a little higher up.
    /// </summary>
    public sealed class SiltRay : Creature
    {
        private const float TriggerRadius = 3.4f;
        private const float TriggerHeight = 3.2f;

        private Vector3 _goal;
        private Vector3 _threat;
        private float _bury = 1f;
        private float _flap;

        public SiltRay(Vector3 home, int seed) : base(CreatureCatalog.SiltRay, home, seed)
        {
            _goal = home;
            Forward = Vector3.Normalize(new Vector3(Rng.Range(-1f, 1f), 0f, Rng.Range(-1f, 1f)) + new Vector3(0.01f, 0f, 0f));
            SetState(CreatureState.Idle);
        }

        public override Vector3 HitCenter => Position + new Vector3(0f, 0.15f, 0f);
        /// <summary>Buried, it's just sand to the sonar.</summary>
        public override bool Detectable => State != CreatureState.Idle;

        protected override void Think(float dt)
        {
            switch (State)
            {
                case CreatureState.Idle:
                {
                    Steer(Vector3.Zero, dt);
                    if (Cooldown > 0f) break;
                    foreach (var p in W.Prey)
                    {
                        if (!p.Alive || p.Surfaced) continue;
                        float dx = p.Position.X - Position.X, dz = p.Position.Z - Position.Z;
                        float dy = p.Position.Y - Position.Y;
                        if (dx * dx + dz * dz < TriggerRadius * TriggerRadius && dy < TriggerHeight && dy > -1f)
                        {
                            Target = p;
                            p.Effects.Scare(0.6f);
                            SetState(CreatureState.Attack);
                            break;
                        }
                    }
                    break;
                }

                case CreatureState.Attack:
                {
                    if (Target == null || !Target.Alive) { Flee(Position); break; }
                    MoveTo(Target.Position, Def.ChaseSpeed, dt, 0.3f);
                    float dist = Vector3.Distance(Target.Position, HitCenter);
                    if (dist < 1.8f)
                    {
                        Vector3 dir = dist > 0.01f ? (Target.Position - HitCenter) / dist : Vector3.Up;
                        Target.Effects.Hit(this, Def.AirDamage, dir * 3f + Vector3.Up * 2f);
                        Flee(Target.Position);
                    }
                    else if (StateTime > 1.6f) Flee(Target.Position);
                    break;
                }

                case CreatureState.Flee:
                    MoveAwayFrom(_threat, Def.PatrolSpeed * 2.2f, dt);
                    if (StateTime > 4f)
                    {
                        _goal = WanderPoint(18f, 0.2f, 0.4f);
                        SetState(CreatureState.Patrol);
                    }
                    break;

                case CreatureState.Patrol:
                case CreatureState.Investigate:
                case CreatureState.Chase:
                    // Glide to a fresh patch of sand and settle into it.
                    MoveTo(_goal, Def.PatrolSpeed, dt, 1.5f);
                    if (Vector3.Distance(Position, _goal) < 0.8f || StateTime > 20f)
                    {
                        Home = Position;
                        Cooldown = MathF.Max(Cooldown, 6f);
                        SetState(CreatureState.Idle);
                    }
                    break;

                default:
                    Flee(Position);
                    break;
            }
        }

        private void Flee(Vector3 from)
        {
            _threat = from;
            Target = null;
            Cooldown = 25f;
            SetState(CreatureState.Flee);
        }

        public override void GiveUp()
        {
            Target = null;
            _goal = WanderPoint(18f, 0.2f, 0.4f);
            SetState(CreatureState.Patrol);
        }

        protected override void OnStunned() => Cooldown = MathF.Max(Cooldown, 12f);

        public override void GetNetExtra(out float a, out float b) { a = _bury; b = 0f; }
        protected override void SetNetExtra(float a, float b) => _bury = a;

        protected override void Animate(float dt)
        {
            float want = State == CreatureState.Idle ? 1f : 0f;
            _bury += (want - _bury) * (1f - MathF.Exp(-(want > _bury ? 0.8f : 9f) * dt));
            float speed = Velocity.Length();
            _flap += dt * (State == CreatureState.Idle ? 0.4f : 2.2f + speed * 0.8f);
        }

        public override void Draw(ICreaturePainter p, float time)
        {
            Vector3 fwd = Forward;
            fwd.Y *= 0.3f;
            // Buried: sunk into the sand, with only the top of the back and the eyes showing.
            Matrix body = Basis(Position + new Vector3(0f, 0.12f - _bury * 0.16f, 0f), fwd, 1.25f);
            p.Part(CreaturePart.RayBody, body, Vector3.Zero);
            float wave = MathF.Sin(_flap * 2.2f) * (0.45f - _bury * 0.42f);
            p.Part(CreaturePart.RayWing, Matrix.CreateRotationX(wave) * body, Vector3.Zero);
            p.Part(CreaturePart.RayWing, Matrix.CreateScale(1f, 1f, -1f) * Matrix.CreateRotationX(-wave) * body, Vector3.Zero);
            Vector3 glint = new Vector3(0.5f, 0.45f, 0.25f) * (0.35f + 0.25f * MathF.Sin(time * 0.7f + Position.X));
            p.Part(CreaturePart.Eye, Matrix.CreateScale(0.4f) * Matrix.CreateTranslation(0.45f, 0.14f, 0.16f) * body, glint);
            p.Part(CreaturePart.Eye, Matrix.CreateScale(0.4f) * Matrix.CreateTranslation(0.45f, 0.14f, -0.16f) * body, glint);
        }
    }
}
