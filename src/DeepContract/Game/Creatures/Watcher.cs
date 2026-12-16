using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// A tall, pale, long-armed thing from the deep water past the drop. It only moves while
    /// nobody is looking at it. Keep it in front of you (in your torch beam it holds still from
    /// further away) and back off; turn away and it closes the gap very fast. A flare freezes it
    /// too. Its touch knocks the air out of you, then it backs off into the dark.
    /// </summary>
    public sealed class Watcher : Creature
    {
        private const float HuntRange = 46f;
        private const float LookCos = 0.8f;
        private Vector3 _goal;
        private Vector3 _threat;
        private float _seen;
        private float _sway;

        public Watcher(Vector3 home, int seed) : base(CreatureCatalog.Watcher, home, seed)
        {
            _goal = home;
            SetState(CreatureState.Patrol);
        }

        public override Vector3 HitCenter => Position + new Vector3(0f, 0.4f, 0f);
        /// <summary>Being watched (0..1, smoothed: drives the pose and the network).</summary>
        public bool Watched => _seen > 0.5f;

        /// <summary>Is anyone looking at it right now? (Or is a flare lighting it?)</summary>
        private bool Observed()
        {
            if (FlareOnMe(out _) > 0.2f) return true;
            foreach (var p in W.Prey)
            {
                if (!p.Alive || p.Surfaced) continue;
                Vector3 d = HitCenter - p.Position;
                float dist = d.Length();
                if (dist < 0.01f) return true;
                float range = p.TorchPower > 0.3f ? 55f : 24f;
                if (dist > range) continue;
                if (Vector3.Dot(d / dist, p.TorchDir) > LookCos) return true;
            }
            return false;
        }

        protected override void Think(float dt)
        {
            bool seen = Observed();
            _seen = seen ? 1f : 0f;
            if (seen && State != CreatureState.Flee)
            {
                // Frozen mid-reach.
                Velocity = Vector3.Zero;
                return;
            }

            switch (State)
            {
                case CreatureState.Idle:
                case CreatureState.Patrol:
                {
                    if (Vector3.Distance(Position, _goal) < 2f || StateTime > 20f)
                    {
                        _goal = WanderPoint(30f, 2f, 9f);
                        SetState(CreatureState.Patrol);
                    }
                    MoveTo(_goal, Def.PatrolSpeed, dt, 3f);
                    if (Cooldown > 0f || W.Calm) break;
                    Prey p = NearestPrey(HuntRange);
                    if (p != null) { Target = p; SetState(CreatureState.Chase); }
                    break;
                }

                case CreatureState.Chase:
                {
                    if (Target == null || !Target.Alive || Target.Surfaced || Vector3.Distance(Target.Position, Position) > HuntRange * 1.3f)
                    {
                        GiveUp();
                        break;
                    }
                    MoveTo(Target.Position, Def.ChaseSpeed, dt, 0.5f);
                    float dist = Vector3.Distance(Target.Position, HitCenter);
                    if (dist < 1.6f)
                    {
                        Vector3 dir = dist > 0.01f ? (Target.Position - HitCenter) / dist : Vector3.Up;
                        Target.Effects.Scare(1f);
                        Target.Effects.Hit(this, Def.AirDamage, dir * 4f);
                        _threat = Target.Position;
                        Target = null;
                        Cooldown = 22f;
                        SetState(CreatureState.Flee);
                    }
                    break;
                }

                case CreatureState.Flee:
                    MoveAwayFrom(_threat, Def.ChaseSpeed * 0.6f, dt);
                    if (StateTime > 5f) GiveUp();
                    break;

                default:
                    GiveUp();
                    break;
            }
        }

        public override void GiveUp()
        {
            Target = null;
            _goal = WanderPoint(30f, 2f, 9f);
            SetState(CreatureState.Patrol);
        }

        protected override void OnStunned() => Cooldown = MathF.Max(Cooldown, 15f);

        public override void GetNetExtra(out float a, out float b) { a = _seen; b = 0f; }
        protected override void SetNetExtra(float a, float b) => _seen = a;

        protected override void Animate(float dt)
        {
            if (_seen < 0.5f) _sway += dt * (1f + Velocity.Length() * 0.6f);
        }

        public override void Draw(ICreaturePainter p, float time)
        {
            Vector3 fwd = Forward;
            fwd.Y = 0f;
            if (fwd.LengthSquared() < 1e-4f) fwd = Vector3.UnitX;
            fwd.Normalize();
            // Upright, like something standing in the water; leans into the rush when it moves.
            float lean = MathF.Min(Velocity.Length() * 0.08f, 0.6f);
            Matrix body = Matrix.CreateRotationZ(-lean) * Basis(Position, fwd, 1.25f);
            p.Part(CreaturePart.WatcherBody, body, Vector3.Zero);
            p.Part(CreaturePart.WatcherFace, Matrix.CreateTranslation(0.05f, 1.05f, 0f) * body, new Vector3(0.12f, 0.13f, 0.14f));
            for (int side = -1; side <= 1; side += 2)
            {
                float swing = MathF.Sin(_sway * 1.7f + side) * 0.25f;
                Matrix arm = Matrix.CreateRotationX(side * (0.12f + swing * 0.3f)) * Matrix.CreateRotationZ(-0.35f - lean + swing * 0.4f)
                             * Matrix.CreateTranslation(0f, 0.78f, side * 0.2f) * body;
                p.Part(CreaturePart.WatcherLimb, arm, Vector3.Zero);
            }
        }
    }
}
