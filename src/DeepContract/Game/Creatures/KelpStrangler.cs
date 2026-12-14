using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// Looks like a dark clump of kelp. Swim too close and a tendril wraps your leg and
    /// hauls you toward its bulb, squeezing air out as it goes. Mash interact to tear
    /// free (or have a teammate do it, or put a harpoon in it).
    /// </summary>
    public sealed class KelpStrangler : Creature
    {
        protected override bool Roams => false;

        public const int TendrilJoints = 10;
        private const float ReachRadius = 3.6f;
        private const float GripRegen = 0.15f;

        private readonly SpineChain _tendril;
        /// <summary>How tightly it's holding on (0..1). Each struggle press takes 12% off.</summary>
        public float Grip { get; private set; }
        private float _reach;   // 0 = coiled at the bulb, 1 = reaching the prey

        public KelpStrangler(Vector3 root, int seed) : base(CreatureCatalog.KelpStrangler, root, seed)
        {
            Position = root;
            _tendril = new SpineChain(TendrilJoints, 0.45f, Bulb, Vector3.Down);
            SetState(CreatureState.Idle);
        }

        /// <summary>The bulb the tendril grows from, a little above the root.</summary>
        public Vector3 Bulb => Home + new Vector3(0f, 1.8f, 0f);
        public override Vector3 HitCenter => Bulb;
        public override bool Detectable => State != CreatureState.Idle;
        public bool Holding => State == CreatureState.Attack && Target != null;

        protected override void Think(float dt)
        {
            Velocity = Vector3.Zero;
            switch (State)
            {
                case CreatureState.Idle:
                {
                    _reach = MathF.Max(0f, _reach - dt * 1.5f);
                    if (Cooldown > 0f) break;
                    foreach (var p in W.Prey)
                    {
                        if (!p.Alive || p.Surfaced || p.GrabbedBy != null) continue;
                        if (Vector3.Distance(p.Position, Bulb) > ReachRadius) continue;
                        // A still, dark diver can slip past; moving or lit ones get grabbed.
                        if (p.Noise < 0.12f && p.TorchPower < 0.3f && Vector3.Distance(p.Position, Bulb) > 2f) continue;
                        Target = p;
                        SetState(CreatureState.Chase); // the tendril shooting out
                        break;
                    }
                    break;
                }

                case CreatureState.Chase:
                    _reach = MathF.Min(1f, _reach + dt * 5f);
                    if (Target == null || !Target.Alive || Target.GrabbedBy != null
                        || Vector3.Distance(Target.Position, Bulb) > ReachRadius + 1.5f)
                    {
                        Retract(4f);
                        break;
                    }
                    if (_reach >= 1f)
                    {
                        Grip = 1f;
                        Target.Effects.Grab(this, Bulb);
                        Target.Effects.Scare(0.6f);
                        SetState(CreatureState.Attack);
                    }
                    break;

                case CreatureState.Attack:
                    if (Target == null || !Target.Alive || Target.GrabbedBy != this) { Retract(8f); break; }
                    Grip = MathF.Min(1f, Grip + GripRegen * dt);
                    Target.Effects.Drain(this, Def.AirDamage * dt);
                    break;

                case CreatureState.Flee:
                    _reach = MathF.Max(0f, _reach - dt * 2f);
                    if (StateTime > 2f) SetState(CreatureState.Idle);
                    break;

                default:
                    Retract(8f);
                    break;
            }
        }

        /// <summary>The held diver struggles (one press of interact).</summary>
        public void Struggle(float amount = 0.12f)
        {
            if (!Holding) return;
            Grip -= amount;
            if (Grip <= 0f) Retract(12f);
        }

        /// <summary>Let go and sulk for a while.</summary>
        public void Retract(float cooldown)
        {
            if (Target != null && Target.GrabbedBy == this) Target.Effects.Release(this);
            Grip = 0f;
            Cooldown = MathF.Max(Cooldown, cooldown);
            SetState(CreatureState.Flee);
            Target = null;
        }

        public override void GiveUp() => Retract(4f);

        public override bool Stun(float seconds)
        {
            Retract(14f);
            return base.Stun(seconds);
        }

        protected override void Integrate(float dt) { Position = Home; }

        public override void GetNetExtra(out float a, out float b) { a = _reach; b = Grip; }
        protected override void SetNetExtra(float a, float b) { _reach = a; Grip = b; }

        protected override void Animate(float dt)
        {
            Vector3 tip;
            float t = W.Time;
            Vector3 idleTip = Bulb + new Vector3(MathF.Sin(t * 0.7f + Home.X) * 0.6f, 2.8f, MathF.Cos(t * 0.6f + Home.Z) * 0.6f);
            if (Target != null && (State == CreatureState.Chase || State == CreatureState.Attack))
                tip = Vector3.Lerp(idleTip, Target.Position - new Vector3(0f, 1.1f, 0f), _reach);
            else
                tip = Vector3.Lerp(idleTip, Bulb, 0.2f);
            // Pull the chain from the tip, then pin the base to the bulb.
            _tendril.Follow(tip);
            Vector3[] j = _tendril.Joints;
            Vector3 offset = Bulb - j[j.Length - 1];
            for (int i = 0; i < j.Length; i++)
                j[i] += offset * (i / (float)(j.Length - 1));
        }

        public override void Draw(ICreaturePainter p, float time)
        {
            float pulse = State == CreatureState.Attack ? 1f + 0.12f * MathF.Sin(time * 8f) : 1f + 0.04f * MathF.Sin(time * 1.2f);
            p.Part(CreaturePart.StranglerBulb, Matrix.CreateScale(pulse) * Matrix.CreateTranslation(Bulb), Vector3.Zero);
            Vector3[] j = _tendril.Joints;
            for (int i = 0; i < j.Length - 1; i++)
            {
                Vector3 a = j[i + 1], b = j[i];
                Vector3 d = b - a;
                float len = d.Length();
                if (len < 0.01f) continue;
                float thick = 0.45f + 0.75f * (i / (float)j.Length);
                Matrix m = Basis(a, d, 1f);
                m = Matrix.CreateScale(len, thick, thick) * m;
                p.Part(CreaturePart.StranglerTendril, m, State == CreatureState.Attack ? new Vector3(0.12f, 0.01f, 0.01f) : Vector3.Zero);
            }
        }
    }
}
