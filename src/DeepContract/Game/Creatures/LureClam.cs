using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// A giant clam the size of a dinghy, half sunk in the seabed with its shell agape. In
    /// its mouth sits a fleshy knob that glints gold, just like salvage catching the light.
    /// Reach in for it and the shell slams shut on you (a lot of air lost), then stays shut
    /// for a while. Real salvage doesn't breathe: watch for the slow pulse of the glint.
    /// </summary>
    public sealed class LureClam : Creature
    {
        private const float SnapRadius = 1.9f;
        private float _gape = 1f;
        private float _breath;

        public LureClam(Vector3 home, int seed) : base(CreatureCatalog.LureClam, home, seed)
        {
            Forward = Vector3.Normalize(new Vector3(Rng.Range(-1f, 1f), 0f, Rng.Range(-1f, 1f)) + new Vector3(0.01f, 0f, 0f));
            _breath = Rng.Range(0f, 6f);
            SetState(CreatureState.Idle);
        }

        protected override bool Roams => false;
        protected override bool MovesHome => false;
        public override Vector3 HitCenter => Position + new Vector3(0f, 0.35f, 0f);
        /// <summary>Open and waiting, it looks like a rock with treasure in it, even to the sonar.</summary>
        public override bool Detectable => _gape < 0.6f;

        protected override void Think(float dt)
        {
            Velocity = Vector3.Zero;
            if (State != CreatureState.Idle) { if (StateTime > 0.5f) SetState(CreatureState.Idle); return; }
            if (Cooldown > 0f || W.Calm) return;
            foreach (var p in W.Prey)
            {
                if (!p.Alive || p.Surfaced) continue;
                Vector3 d = p.Position - HitCenter;
                if (d.LengthSquared() > SnapRadius * SnapRadius) continue;
                Target = p;
                float len = d.Length();
                Vector3 dir = len > 0.01f ? d / len : Vector3.Up;
                p.Effects.Scare(0.8f);
                p.Effects.Hit(this, Def.AirDamage, dir * 2.5f + Vector3.Up * 2.5f);
                Cooldown = 16f;
                SetState(CreatureState.Attack);
                break;
            }
        }

        protected override void Integrate(float dt)
        {
            // Rooted to the spot.
            Position = Home;
            Velocity = Vector3.Zero;
        }

        protected override void OnStunned() => Cooldown = MathF.Max(Cooldown, 20f);

        public override void GiveUp() { Target = null; SetState(CreatureState.Idle); }

        public override void GetNetExtra(out float a, out float b) { a = _gape; b = Cooldown; }
        protected override void SetNetExtra(float a, float b) { _gape = a; Cooldown = b; }

        protected override void Animate(float dt)
        {
            _breath += dt;
            bool open = Cooldown <= 0f && State == CreatureState.Idle && StunTime <= 0f;
            float want = open ? 0.85f + 0.15f * MathF.Sin(_breath * 0.9f) : 0f;
            // Slams shut, eases open.
            _gape += (want - _gape) * (1f - MathF.Exp(-(want < _gape ? 30f : 0.6f) * dt));
        }

        public override void Draw(ICreaturePainter p, float time)
        {
            Vector3 fwd = Forward;
            fwd.Y = 0f;
            Matrix body = Basis(Position + new Vector3(0f, 0.05f, 0f), Vector3.Normalize(fwd), 1.15f);
            float lift = _gape * 0.55f;
            // Hinged at the back (-X): the top shell swings up.
            Matrix hinge = Matrix.CreateTranslation(0.55f, 0f, 0f) * Matrix.CreateRotationZ(lift) * Matrix.CreateTranslation(-0.55f, 0f, 0f);
            p.Part(CreaturePart.ClamShell, Matrix.CreateScale(1f, -1f, 1f) * body, Vector3.Zero);
            p.Part(CreaturePart.ClamShell, hinge * Matrix.CreateTranslation(0f, 0.02f, 0f) * body, Vector3.Zero);
            float pulse = 0.55f + 0.45f * MathF.Sin(_breath * 0.9f);
            Vector3 glow = new Vector3(1.4f, 1.1f, 0.35f) * (0.35f + 0.5f * pulse) * MathF.Min(1f, _gape * 1.6f);
            p.Part(CreaturePart.ClamLure, Matrix.CreateTranslation(0.1f, 0.12f, 0f) * body, glow);
        }
    }
}
