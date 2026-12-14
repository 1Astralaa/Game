using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// A glowing jellyfish, drifting in loose groups over the kelp and the wreck plain. Brush its
    /// trailing threads and they sting (air bleeds away while you're tangled in them). They drift
    /// slowly towards torchlight, so a group can close in on a diver who keeps their torch on them.
    /// </summary>
    public sealed class DriftBell : Creature
    {
        private const float StingRadius = 1.5f;

        private Vector3 _goal;
        private float _pulse;
        private float _stinging;

        public DriftBell(Vector3 home, int seed) : base(CreatureCatalog.DriftBell, home, seed)
        {
            _goal = home;
            _pulse = Rng.Range(0f, 6f);
            SetState(CreatureState.Patrol);
        }

        /// <summary>The threads hang below the bell: that's where it stings.</summary>
        public override Vector3 HitCenter => Position + new Vector3(0f, -0.5f, 0f);

        protected override void Think(float dt)
        {
            // Drawn to torchlight shining on it.
            Prey lit = null;
            float best = 0.1f;
            foreach (var p in W.Prey)
            {
                float l = TorchOnMe(p, 14f);
                if (l > best) { best = l; lit = p; }
            }

            if (lit != null)
            {
                SetState(CreatureState.Investigate);
                MoveTo(lit.TorchPos, Def.ChaseSpeed, dt, 1f);
            }
            else
            {
                if (State != CreatureState.Patrol && State != CreatureState.Attack) SetState(CreatureState.Patrol);
                if (Vector3.Distance(Position, _goal) < 1f || StateTime > 25f)
                {
                    _goal = WanderPoint(10f, 4f, 11f);
                    SetState(CreatureState.Patrol);
                }
                MoveTo(_goal, Def.PatrolSpeed, dt, 2f);
            }

            // A pulse of the bell pushes it up; between pulses it sinks a little.
            Velocity.Y += (MathF.Max(0f, MathF.Sin(_pulse)) * 0.5f - 0.12f) * dt;

            // Sting anyone in the threads.
            bool stung = false;
            foreach (var p in W.Prey)
            {
                if (!p.Alive || p.Surfaced) continue;
                if (Vector3.Distance(p.Position, HitCenter) > StingRadius) continue;
                p.Effects.Drain(this, Def.AirDamage * dt);
                p.Effects.Scare(0.06f * dt);
                stung = true;
            }
            _stinging = stung ? 0.4f : MathF.Max(0f, _stinging - dt);
            if (stung && State != CreatureState.Attack) SetState(CreatureState.Attack);
            else if (!stung && State == CreatureState.Attack && _stinging <= 0f) SetState(CreatureState.Patrol);
        }

        protected override void Animate(float dt) => _pulse += dt * (State == CreatureState.Investigate ? 2.4f : 1.5f);

        public override void Draw(ICreaturePainter p, float time)
        {
            float squeeze = MathF.Max(0f, MathF.Sin(_pulse));
            float glow = State == CreatureState.Stunned ? 0.15f : 0.45f + 0.35f * squeeze + (State == CreatureState.Attack ? 0.4f : 0f);
            Vector3 colour = new Vector3(0.75f, 0.35f, 0.9f) * glow;
            Matrix bell = Matrix.CreateScale(1f + squeeze * 0.12f, 1f - squeeze * 0.15f, 1f + squeeze * 0.12f) * Matrix.CreateTranslation(Position);
            p.Part(CreaturePart.BellCap, bell, colour);
            for (int i = 0; i < 5; i++)
            {
                float a = i * MathF.PI * 2f / 5f + 0.3f;
                float sway = MathF.Sin(time * 1.3f + i * 1.7f) * 0.25f + Velocity.X * -0.1f;
                Matrix t = Matrix.CreateRotationX(sway) * Matrix.CreateRotationZ(MathF.Cos(time + i) * 0.2f)
                         * Matrix.CreateRotationY(a) * Matrix.CreateTranslation(MathF.Cos(a) * 0.3f, -0.05f, MathF.Sin(a) * 0.3f)
                         * Matrix.CreateTranslation(Position);
                p.Part(CreaturePart.BellThread, t, colour * 0.22f);
            }
        }
    }
}
