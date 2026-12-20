using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.World;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// A dog-sized isopod living in the big wrecks. It hates light: shine the torch on it
    /// and it scuttles off. Switch the torch off (or let the battery die) and it follows
    /// you through the dark, and it bites.
    /// </summary>
    public sealed class HullCrawler : Creature
    {
        protected override bool MovesHome => false;

        private const float Leash = 35f;
        private const float LurkDistance = 8f;

        private readonly Wreck _wreck;
        private Vector3 _goal;
        private Vector3 _threat;
        private float _legPhase;
        private float _lostTime;

        public HullCrawler(Wreck wreck, int seed) : base(CreatureCatalog.HullCrawler, Vector3.Zero, seed)
        {
            _wreck = wreck;
            // Start on open floor: the middle of a lab is taken up by its bench.
            Home = wreck.ToWorld(OpenFloorSpot(wreck, seed) + new Vector3(0f, 0.3f, 0f));
            Position = Home;
            _goal = Home;
            SetState(CreatureState.Patrol);
        }

        public override Vector3 HitCenter => Position + new Vector3(0f, 0.2f, 0f);

        protected override void Think(float dt)
        {
            // Light check: a torch beam on it, or a flare nearby.
            float lit = 0f;
            Prey litBy = null;
            foreach (var p in W.Prey)
            {
                float l = TorchOnMe(p, 16f);
                if (l > lit) { lit = l; litBy = p; }
            }
            float flare = FlareOnMe(out Vector3 flarePos);
            if (State != CreatureState.Flee && (lit > 0.15f || flare > 0.15f))
            {
                _threat = flare > 0.15f ? flarePos : litBy.TorchPos;
                SetState(CreatureState.Flee);
            }

            switch (State)
            {
                case CreatureState.Idle:
                case CreatureState.Patrol:
                {
                    if (Vector3.Distance(Position, _goal) < 1f || StateTime > 12f)
                    {
                        _goal = PatrolPoint();
                        SetState(CreatureState.Patrol);
                    }
                    MoveTo(_goal, Def.PatrolSpeed, dt, 1f);
                    Prey p = NearestPrey(Def.SightRange);
                    if (p != null && Vector3.Distance(p.Position, Home) < Leash && (CanSee(p) || Hears(p)))
                    {
                        Target = p;
                        LastKnown = p.Position;
                        _lostTime = 0f;
                        SetState(CreatureState.Investigate);
                    }
                    break;
                }

                case CreatureState.Investigate:
                case CreatureState.Chase:
                {
                    if (Target == null || !Target.Alive || Target.Surfaced || Vector3.Distance(Target.Position, Home) > Leash)
                    {
                        SetState(CreatureState.Patrol);
                        break;
                    }
                    bool sensed = CanSee(Target) || Hears(Target);
                    _lostTime = sensed ? 0f : _lostTime + dt;
                    if (sensed) LastKnown = Target.Position;
                    if (_lostTime > 6f) { SetState(CreatureState.Patrol); break; }

                    bool dark = Target.TorchPower < 0.3f;
                    if (dark)
                    {
                        if (State != CreatureState.Chase) { SetState(CreatureState.Chase); Target.Effects.Scare(0.25f); }
                        MoveTo(LastKnown, Def.ChaseSpeed, dt, 0.5f);
                        TryClaw();
                    }
                    else
                    {
                        // Torch on: keep to the edge of the light and wait.
                        if (State != CreatureState.Investigate) SetState(CreatureState.Investigate);
                        Vector3 away = Position - LastKnown;
                        float d = away.Length();
                        Vector3 lurk = d > 0.1f ? LastKnown + away / d * LurkDistance : Position;
                        MoveTo(lurk, Def.PatrolSpeed * 1.4f, dt, 1.5f);
                    }
                    break;
                }

                case CreatureState.Flee:
                    MoveAwayFrom(_threat, Def.ChaseSpeed * 1.25f, dt);
                    if (StateTime > 3f && lit < 0.05f && flare < 0.05f)
                        SetState(Target != null ? CreatureState.Investigate : CreatureState.Patrol);
                    break;

                default:
                    SetState(CreatureState.Patrol);
                    break;
            }
        }

        private void TryClaw()
        {
            if (Cooldown > 0f || Target == null) return;
            Vector3 d = Target.Position - HitCenter;
            float dist = d.Length();
            if (dist > 1.5f) return;
            Target.Effects.Hit(this, Def.AirDamage, (dist > 0.01f ? d / dist : Vector3.Up) * 3f);
            Cooldown = 2.5f;
        }

        private Vector3 PatrolPoint()
        {
            // Inside the hull most of the time (on the floor, never on a bench or shelf), sometimes around the outside.
            if (_wreck.LootSpots.Count > 0 && Rng.Chance(0.7f))
            {
                Vector3 spot = _wreck.LootSpots[Rng.RangeInt(0, _wreck.LootSpots.Count)];
                if (spot.Y <= Wreck.FloorTop + 0.01f) return _wreck.ToWorld(spot) + new Vector3(0f, 0.3f, 0f);
            }
            return WanderPoint(_wreck.Length * 0.8f, 0.3f, 1.2f);
        }

        /// <summary>A loot spot on the floor (wreck space), or the middle if there's none.</summary>
        private static Vector3 OpenFloorSpot(Wreck w, int seed)
        {
            int n = w.LootSpots.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 s = w.LootSpots[(int)(((long)i + (long)seed * 3L) % n + n) % n];
                if (s.Y <= Wreck.FloorTop + 0.01f) return s;
            }
            return new Vector3(0f, Wreck.FloorTop, w.IsLab ? 1.2f : 0f);
        }

        private const float BodyRadius = 0.42f, HeadRadius = 0.3f;
        private float _blocked;

        protected override void Integrate(float dt)
        {
            base.Integrate(dt);

            // Walls, benches and lockers are solid: push the body and the head back out of them
            // (creatures otherwise swim through scenery), and find somewhere else to go if it's
            // been walking into one for a while.
            var colliders = W.World.Colliders;
            Vector3 before = Position;
            bool hit = colliders.Resolve(ref Position, BodyRadius, ref Velocity);
            Vector3 fwd = Forward; fwd.Y = 0f;
            if (fwd.LengthSquared() > 1e-4f)
            {
                fwd.Normalize();
                Vector3 head = Position + fwd * 0.6f, headBefore = head;
                if (colliders.Resolve(ref head, HeadRadius, ref Velocity)) { Position += head - headBefore; hit = true; }
            }
            _blocked = hit && Vector3.DistanceSquared(before, Position) > 1e-6f ? _blocked + dt : MathF.Max(0f, _blocked - dt);
            if (_blocked > 1.5f && (State == CreatureState.Patrol || State == CreatureState.Idle))
            {
                _goal = PatrolPoint();
                _blocked = 0f;
            }

            // Hug the wreck floor when inside the hull.
            if (_wreck.Contains(Position, 0f))
            {
                float floor = _wreck.ToWorld(new Vector3(0f, Wreck.FloorTop, 0f)).Y + Def.Clearance;
                if (Position.Y < floor) Position.Y = floor;
            }
        }

        protected override void Animate(float dt)
        {
            _legPhase += dt * (2f + Velocity.Length() * 7f);
        }

        public override void Draw(ICreaturePainter p, float time)
        {
            Vector3 fwd = Forward;
            fwd.Y *= 0.3f;
            Matrix body = Basis(Position, fwd);
            p.Part(CreaturePart.CrawlerBody, body, Vector3.Zero);
            p.Part(CreaturePart.CrawlerHead, Matrix.CreateTranslation(0.62f, 0f, 0f) * body, Vector3.Zero);
            Vector3 eyeGlow = State == CreatureState.Chase ? new Vector3(0.6f, 0.15f, 0.05f) : new Vector3(0.25f, 0.08f, 0.03f);
            p.Part(CreaturePart.Eye, Matrix.CreateScale(0.5f) * Matrix.CreateTranslation(0.8f, 0.12f, 0.16f) * body, eyeGlow);
            p.Part(CreaturePart.Eye, Matrix.CreateScale(0.5f) * Matrix.CreateTranslation(0.8f, 0.12f, -0.16f) * body, eyeGlow);
            for (int i = 0; i < 7; i++)
            {
                float x = 0.45f - i * 0.15f;
                float swing = MathF.Sin(_legPhase + i * 0.9f) * 0.35f;
                for (int side = -1; side <= 1; side += 2)
                {
                    // Leg meshes reach out along +Z; turn them round for the left side.
                    Matrix leg = (side < 0 ? Matrix.CreateRotationY(MathF.PI) : Matrix.Identity)
                                 * Matrix.CreateRotationY(swing) * Matrix.CreateTranslation(x, -0.05f, side * 0.3f);
                    p.Part(CreaturePart.CrawlerLeg, leg * body, Vector3.Zero);
                }
            }
        }
    }
}
