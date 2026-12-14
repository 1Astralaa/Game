using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.Oxygen;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// Lies half-buried beside a lure vent whose glowing "bubbles" are its bait. Swim
    /// into the column and it lunges and bites a hole in your air supply, then sulks
    /// back to its lair. Flares drive it off; the harpoon stuns it.
    /// </summary>
    public sealed class Lanternjaw : Creature
    {
        protected override bool MovesHome => false;

        private const float StrikeRadius = 2.8f;
        private const float LungeSpeed = 9f;
        private const float LeashRange = 28f;

        private readonly AirVent _lure;
        private readonly Vector3 _lair;
        private readonly Vector3 _lairFacing;
        private float _jaw;
        private float _tailPhase;

        public Lanternjaw(AirVent lure, Vector3 lair, int seed)
            : base(CreatureCatalog.Lanternjaw, lair, seed)
        {
            _lure = lure;
            _lair = lair;
            _lairFacing = Vector3.Normalize(new Vector3(lure.Position.X - lair.X, 0f, lure.Position.Z - lair.Z) + new Vector3(0.0001f, 0f, 0f));
            Forward = _lairFacing;
            SetState(CreatureState.Idle);
        }

        public override Vector3 HitCenter => Position + new Vector3(0f, 0.5f, 0f);
        /// <summary>Lurking, it's just another rock to the sonar.</summary>
        public override bool Detectable => State != CreatureState.Idle;

        protected override void Think(float dt)
        {
            if (FlareOnMe(out _) > 0.2f && State != CreatureState.Flee && State != CreatureState.Idle)
            {
                SetState(CreatureState.Flee);
                Cooldown = 10f;
            }

            switch (State)
            {
                case CreatureState.Idle:
                {
                    // Settle back into the lair, facing the lure.
                    MoveTo(_lair, 1f, dt, 1f);
                    Forward = Vector3.Normalize(Vector3.Lerp(Forward, _lairFacing, 1f - MathF.Exp(-2f * dt)));
                    if (Cooldown > 0f) break;
                    Prey p = NearestPrey(16f);
                    if (p != null && InStrikeZone(p))
                    {
                        Target = p;
                        p.Effects.Scare(0.5f);
                        SetState(CreatureState.Attack);
                    }
                    break;
                }

                case CreatureState.Attack:
                {
                    if (Target == null || !Target.Alive) { SetState(CreatureState.Flee); break; }
                    MoveTo(Target.Position, LungeSpeed, dt, 0.3f);
                    if (TryBite()) break;
                    if (StateTime > 2.2f) SetState(CreatureState.Chase);
                    break;
                }

                case CreatureState.Chase:
                {
                    if (Target == null || !Target.Alive || Target.Surfaced || StateTime > 7f
                        || Vector3.Distance(Target.Position, _lair) > LeashRange)
                    {
                        SetState(CreatureState.Flee);
                        break;
                    }
                    if (CanSee(Target) || Hears(Target)) LastKnown = Target.Position;
                    MoveTo(LastKnown, Def.ChaseSpeed, dt, 0.5f);
                    TryBite();
                    break;
                }

                case CreatureState.Flee:
                    MoveTo(_lair, Def.PatrolSpeed * 1.5f, dt, 1.5f);
                    if (Vector3.Distance(Position, _lair) < 0.8f && StateTime > 1.5f)
                    {
                        if (Cooldown < 6f) Cooldown = 6f;
                        SetState(CreatureState.Idle);
                    }
                    break;

                default:
                    SetState(CreatureState.Flee);
                    break;
            }
        }

        private bool InStrikeZone(Prey p)
        {
            Vector3 v = _lure.Position;
            float dx = p.Position.X - v.X, dz = p.Position.Z - v.Z;
            bool inColumn = dx * dx + dz * dz < StrikeRadius * StrikeRadius
                            && p.Position.Y > v.Y - 1.5f && p.Position.Y < v.Y + MathF.Min(_lure.Height, 14f);
            return inColumn || Vector3.Distance(p.Position, HitCenter) < 3.2f;
        }

        private bool TryBite()
        {
            if (Target == null || Cooldown > 0f) return false;
            Vector3 d = Target.Position - HitCenter;
            float dist = d.Length();
            if (dist > 1.7f) return false;
            Vector3 dir = dist > 0.01f ? d / dist : Vector3.Up;
            Target.Effects.Hit(this, Def.AirDamage, dir * 4f + Vector3.Up * 1.5f);
            Cooldown = 14f;
            SetState(CreatureState.Flee);
            return true;
        }

        protected override void OnStunned() => Cooldown = MathF.Max(Cooldown, 8f);

        protected override void Animate(float dt)
        {
            float open = State == CreatureState.Attack ? 1f
                : State == CreatureState.Chase ? 0.5f + 0.5f * MathF.Sin(StateTime * 9f)
                : State == CreatureState.Stunned ? 0.6f : 0.08f;
            _jaw += (open - _jaw) * (1f - MathF.Exp(-10f * dt));
            _tailPhase += dt * (1.5f + Velocity.Length() * 2f);
        }

        public override void Draw(ICreaturePainter p, float time)
        {
            Vector3 fwd = Forward;
            Matrix body = Basis(Position + new Vector3(0f, 0.35f, 0f), fwd);
            p.Part(CreaturePart.JawBody, body, Vector3.Zero);
            p.Part(CreaturePart.JawTail, Matrix.CreateRotationY(MathF.Sin(_tailPhase) * 0.45f) * Matrix.CreateTranslation(-1.1f, 0f, 0f) * body, Vector3.Zero);
            Matrix head = Matrix.CreateTranslation(0.9f, 0.05f, 0f) * body;
            p.Part(CreaturePart.JawHead, head, Vector3.Zero);
            p.Part(CreaturePart.JawLower, Matrix.CreateRotationZ(-_jaw * 0.75f) * head, Vector3.Zero);
            p.Part(CreaturePart.Eye, Matrix.CreateScale(0.6f) * Matrix.CreateTranslation(0.55f, 0.42f, 0.42f) * head, new Vector3(0.9f, 0.85f, 0.4f));
            p.Part(CreaturePart.Eye, Matrix.CreateScale(0.6f) * Matrix.CreateTranslation(0.55f, 0.42f, -0.42f) * head, new Vector3(0.9f, 0.85f, 0.4f));
            // The lure: a stalk curling up and forward with a glowing bulb.
            float glow = 0.6f + 0.15f * MathF.Sin(time * 1.3f);
            p.Part(CreaturePart.LureBulb, Matrix.CreateRotationZ(MathF.Sin(time * 0.9f) * 0.1f) * Matrix.CreateTranslation(0.5f, 0.55f, 0f) * head,
                new Vector3(0.55f, 0.85f, 0.8f) * glow);
        }
    }
}
