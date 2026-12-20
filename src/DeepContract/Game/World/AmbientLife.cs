using System;
using Microsoft.Xna.Framework;

namespace DeepContract.Game.World
{
    /// <summary>
    /// The harmless life that makes the sea feel alive: schools of reef fish that scatter
    /// when you swim at them, sea turtles cruising past, a pod of dolphins that sometimes
    /// porpoises by on the surface, gulls circling the boat and flocks crossing the sky.
    /// None of it can hurt you or be scanned; it only lives near the camera, spawning in
    /// out of view and fading out of mind once you've left it behind. Drawn by AmbientRenderer.
    /// </summary>
    public sealed class AmbientLife
    {
        public const int MaxSchools = 7, FishPerSchool = 18, FishKinds = 4;
        public const int Turtles = 2, PodSize = 4, Gulls = 6, FlockSize = 5;

        public sealed class School
        {
            public bool Active;
            public int Kind;
            public Vector3 Center, Heading = Vector3.UnitX;
            public float Speed, Turn, Panic;
            public readonly Vector3[] Pos = new Vector3[FishPerSchool];
            public readonly Vector3[] Vel = new Vector3[FishPerSchool];
            public readonly Vector3[] Offset = new Vector3[FishPerSchool];
            public readonly float[] Phase = new float[FishPerSchool];
        }

        public struct Turtle
        {
            public bool Active;
            public Vector3 Pos, Heading;
            public float Turn, Phase, Climb;
        }

        public struct Dolphin
        {
            public Vector3 Pos, Forward;
            public float Phase;
            public Vector3 Offset;
        }

        public struct Gull
        {
            public Vector3 Pos, Forward;
            public float Wing, Roll;
            // Circling: about a point near the boat.
            public Vector3 Centre;
            public float Radius, Height, Angle, AngSpeed, FlapUntil, NextFlap;
        }

        public readonly School[] Schools = new School[MaxSchools];
        public readonly Turtle[] TurtleList = new Turtle[Turtles];
        public readonly Dolphin[] Pod = new Dolphin[PodSize];
        public bool PodActive;
        public readonly Gull[] GullList = new Gull[Gulls];
        public readonly Gull[] Flock = new Gull[FlockSize];
        public bool FlockActive;

        public int ActiveSchools = MaxSchools;

        private SeededRandom _rng;
        private Vector3 _podCentre, _podHeading;
        private float _podLife, _podCooldown = 8f;
        private Vector3 _flockPos, _flockVel;
        private float _flockCooldown = 5f;
        private bool _gullsPlaced;

        public AmbientLife(int seed)
        {
            _rng = new SeededRandom(seed ^ 0x0A31B1);
            for (int i = 0; i < MaxSchools; i++) Schools[i] = new School();
        }

        /// <summary>Moves everything on. <paramref name="eye"/> is the camera, <paramref name="diver"/> what fish flee from.</summary>
        public void Update(float dt, float time, Vector3 eye, Vector3 diver, Vector3 boat, Seabed seabed)
        {
            if (dt <= 0f) return;
            dt = MathF.Min(dt, 0.1f);
            for (int i = 0; i < MaxSchools; i++)
            {
                School s = Schools[i];
                if (i >= ActiveSchools) { s.Active = false; continue; }
                if (!s.Active || Flat(s.Center - eye) > 80f * 80f) SpawnSchool(s, eye, seabed, first: !s.Active);
                UpdateSchool(s, dt, time, diver, seabed);
            }
            for (int i = 0; i < Turtles; i++) UpdateTurtle(ref TurtleList[i], dt, eye, seabed);
            UpdatePod(dt, time, eye);
            UpdateGulls(dt, time, boat);
            UpdateFlock(dt, time, eye);
        }

        private static float Flat(Vector3 d) => d.X * d.X + d.Z * d.Z;

        /// <summary>Testing aid: where the schools, turtles and dolphins are.</summary>
        public string Describe()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var s in Schools) if (s.Active) sb.Append(System.FormattableString.Invariant($"school,{s.Kind},{s.Center.X:0.0},{s.Center.Y:0.0},{s.Center.Z:0.0};"));
            foreach (var t in TurtleList) if (t.Active) sb.Append(System.FormattableString.Invariant($"turtle,{t.Pos.X:0.0},{t.Pos.Y:0.0},{t.Pos.Z:0.0};"));
            if (PodActive) sb.Append(System.FormattableString.Invariant($"pod,{Pod[0].Pos.X:0.0},{Pod[0].Pos.Y:0.0},{Pod[0].Pos.Z:0.0};"));
            return sb.ToString();
        }

        // ---------- Fish ----------

        private void SpawnSchool(School s, Vector3 eye, Seabed seabed, bool first)
        {
            for (int tries = 0; tries < 6; tries++)
            {
                float a = _rng.Angle(), r = _rng.Range(first ? 8f : 28f, first ? 40f : 50f);
                float x = eye.X + MathF.Cos(a) * r, z = eye.Z + MathF.Sin(a) * r;
                float ground = seabed.HeightAt(x, z);
                if (ground > -5f) continue;
                float y = _rng.Range(ground + 2f, MathF.Min(-2.5f, ground + 14f));
                s.Active = true;
                s.Kind = _rng.RangeInt(0, FishKinds);
                s.Center = new Vector3(x, y, z);
                float h = _rng.Angle();
                s.Heading = new Vector3(MathF.Cos(h), 0f, MathF.Sin(h));
                s.Speed = _rng.Range(0.8f, 1.4f);
                s.Panic = 0f;
                float spread = s.Kind == 0 ? 2.8f : 2f;
                for (int f = 0; f < FishPerSchool; f++)
                {
                    s.Offset[f] = new Vector3(_rng.Range(-spread, spread), _rng.Range(-0.8f, 0.8f), _rng.Range(-spread, spread));
                    s.Pos[f] = s.Center + s.Offset[f];
                    s.Vel[f] = s.Heading * s.Speed;
                    s.Phase[f] = _rng.Range(0f, 10f);
                }
                return;
            }
            s.Active = false;
        }

        private void UpdateSchool(School s, float dt, float time, Vector3 diver, Seabed seabed)
        {
            if (!s.Active) return;
            // Scatter from a diver who swims right at them.
            Vector3 away = s.Center - diver;
            if (away.LengthSquared() < 7f * 7f && diver.Y < -0.5f)
            {
                away.Y *= 0.3f;
                if (away.LengthSquared() > 1e-4f) s.Heading = Vector3.Normalize(Vector3.Lerp(s.Heading, Vector3.Normalize(away), 1f - MathF.Exp(-4f * dt)));
                s.Panic = 1.6f;
            }
            s.Panic = MathF.Max(0f, s.Panic - dt);
            float speed = s.Panic > 0f ? 3.4f : s.Speed;

            // Wander, and keep between the seabed and the surface.
            s.Turn = MathHelper.Clamp(s.Turn + _rng.Range(-0.6f, 0.6f) * dt, -0.35f, 0.35f);
            float c = MathF.Cos(s.Turn * dt), sn = MathF.Sin(s.Turn * dt);
            s.Heading = new Vector3(s.Heading.X * c - s.Heading.Z * sn, s.Heading.Y, s.Heading.X * sn + s.Heading.Z * c);
            float ground = seabed.HeightAt(s.Center.X, s.Center.Z);
            if (s.Center.Y < ground + 1.8f) s.Heading.Y += 1.2f * dt;
            else if (s.Center.Y > -2.2f) s.Heading.Y -= 1.2f * dt;
            else s.Heading.Y *= 1f - dt;
            s.Heading.Y = MathHelper.Clamp(s.Heading.Y, -0.4f, 0.4f);
            s.Heading = Vector3.Normalize(s.Heading);
            s.Center += s.Heading * speed * dt;

            float yaw = MathF.Atan2(s.Heading.Z, s.Heading.X);
            float cy = MathF.Cos(yaw), sy = MathF.Sin(yaw);
            float pull = s.Panic > 0f ? 3f : 1.4f;
            for (int f = 0; f < FishPerSchool; f++)
            {
                Vector3 o = s.Offset[f];
                float ph = s.Phase[f];
                Vector3 target = s.Center + new Vector3(o.X * cy - o.Z * sy, o.Y, o.X * sy + o.Z * cy)
                                 + new Vector3(MathF.Sin(time * 0.7f + ph), MathF.Sin(time * 0.9f + ph * 1.3f) * 0.4f, MathF.Cos(time * 0.6f + ph * 0.7f)) * 0.35f;
                Vector3 want = (target - s.Pos[f]) * pull + s.Heading * speed;
                s.Vel[f] = Vector3.Lerp(s.Vel[f], want, 1f - MathF.Exp(-3f * dt));
                s.Pos[f] += s.Vel[f] * dt;
                float g = seabed.HeightAt(s.Pos[f].X, s.Pos[f].Z) + 0.3f;
                if (s.Pos[f].Y < g) s.Pos[f].Y = g;
                if (s.Pos[f].Y > -0.6f) s.Pos[f].Y = -0.6f;
            }
        }

        // ---------- Turtles ----------

        private void UpdateTurtle(ref Turtle t, float dt, Vector3 eye, Seabed seabed)
        {
            if (!t.Active || Flat(t.Pos - eye) > 90f * 90f)
            {
                float a = _rng.Angle(), r = _rng.Range(t.Active ? 45f : 15f, 70f);
                float x = eye.X + MathF.Cos(a) * r, z = eye.Z + MathF.Sin(a) * r;
                float g0 = seabed.HeightAt(x, z);
                if (g0 > -4f) { t.Active = false; return; }
                t.Active = true;
                t.Pos = new Vector3(x, _rng.Range(g0 + 2f, MathF.Min(-2f, g0 + 10f)), z);
                float h = _rng.Angle();
                t.Heading = new Vector3(MathF.Cos(h), 0f, MathF.Sin(h));
                t.Phase = _rng.Range(0f, 6f);
            }
            t.Turn = MathHelper.Clamp(t.Turn + _rng.Range(-0.3f, 0.3f) * dt, -0.15f, 0.15f);
            float c = MathF.Cos(t.Turn * dt), s = MathF.Sin(t.Turn * dt);
            t.Heading = new Vector3(t.Heading.X * c - t.Heading.Z * s, 0f, t.Heading.X * s + t.Heading.Z * c);
            // Now and then it rises to breathe, then glides back down.
            float ground = seabed.HeightAt(t.Pos.X, t.Pos.Z);
            if (t.Climb == 0f) t.Climb = _rng.Chance(0.5f) ? 1f : -1f;
            if (t.Pos.Y > -1.2f) t.Climb = -1f;
            if (t.Pos.Y < ground + 2f) t.Climb = 1f;
            if (_rng.Chance(0.05f * dt)) t.Climb = -t.Climb;
            t.Pos += (t.Heading * 0.75f + new Vector3(0f, t.Climb * 0.18f, 0f)) * dt;
            t.Phase += dt * 1.6f;
        }

        // ---------- Dolphins ----------

        private void UpdatePod(float dt, float time, Vector3 eye)
        {
            if (!PodActive)
            {
                _podCooldown -= dt;
                if (_podCooldown > 0f) return;
                // Somewhere off to the side, heading so it passes by.
                float a = _rng.Angle(), r = _rng.Range(45f, 85f);
                _podCentre = new Vector3(eye.X + MathF.Cos(a) * r, 0f, eye.Z + MathF.Sin(a) * r);
                float h = a + MathF.PI * 0.5f * (_rng.Chance(0.5f) ? 1f : -1f) + _rng.Range(-0.4f, 0.4f);
                _podHeading = new Vector3(MathF.Cos(h), 0f, MathF.Sin(h));
                _podLife = _rng.Range(25f, 40f);
                for (int i = 0; i < PodSize; i++)
                {
                    Pod[i].Offset = new Vector3(-i * 2.6f + _rng.Range(-0.5f, 0.5f), 0f, (i % 2 == 0 ? 1f : -1f) * _rng.Range(0.8f, 2.2f));
                    Pod[i].Phase = _rng.Range(0f, 1f);
                }
                PodActive = true;
            }
            _podLife -= dt;
            _podCentre += _podHeading * 6.5f * dt;
            if (_podLife <= 0f || Flat(_podCentre - eye) > 170f * 170f)
            {
                PodActive = false;
                _podCooldown = _rng.Range(20f, 55f);
                return;
            }
            Vector3 side = new Vector3(-_podHeading.Z, 0f, _podHeading.X);
            for (int i = 0; i < PodSize; i++)
            {
                ref Dolphin d = ref Pod[i];
                // A porpoising arc: a third of each cycle in the air, the rest just under.
                float u = (time * 0.5f + d.Phase) % 1f;
                float y, pitch;
                if (u < 0.32f)
                {
                    float k = u / 0.32f;
                    y = MathF.Sin(MathF.PI * k) * 1.3f - 0.25f;
                    pitch = MathF.Cos(MathF.PI * k) * 0.65f;
                }
                else
                {
                    float k = (u - 0.32f) / 0.68f;
                    y = -0.25f - MathF.Sin(MathF.PI * k) * 1.5f;
                    pitch = -MathF.Cos(MathF.PI * k) * 0.45f;
                }
                d.Pos = _podCentre + _podHeading * d.Offset.X + side * d.Offset.Z + new Vector3(0f, y, 0f);
                d.Forward = Vector3.Normalize(_podHeading * MathF.Cos(pitch) + Vector3.UnitY * MathF.Sin(pitch));
            }
        }

        // ---------- Birds ----------

        private void UpdateGulls(float dt, float time, Vector3 boat)
        {
            if (!_gullsPlaced)
            {
                _gullsPlaced = true;
                for (int i = 0; i < Gulls; i++)
                {
                    ref Gull g = ref GullList[i];
                    g.Centre = new Vector3(_rng.Range(-14f, 14f), 0f, _rng.Range(-10f, 10f));
                    g.Radius = _rng.Range(9f, 26f);
                    g.Height = _rng.Range(11f, 24f);
                    g.Angle = _rng.Angle();
                    g.AngSpeed = _rng.Range(0.25f, 0.5f) * (_rng.Chance(0.5f) ? 1f : -1f);
                    g.NextFlap = _rng.Range(0f, 5f);
                }
            }
            for (int i = 0; i < Gulls; i++)
            {
                ref Gull g = ref GullList[i];
                g.Angle += g.AngSpeed * dt;
                Vector3 c = boat + g.Centre;
                g.Pos = c + new Vector3(MathF.Cos(g.Angle) * g.Radius, g.Height + MathF.Sin(time * 0.3f + i) * 1.5f, MathF.Sin(g.Angle) * g.Radius);
                g.Forward = Vector3.Normalize(new Vector3(-MathF.Sin(g.Angle), 0f, MathF.Cos(g.Angle)) * MathF.Sign(g.AngSpeed));
                g.Roll = -MathF.Sign(g.AngSpeed) * 0.35f;
                Flap(ref g, time, i);
            }
        }

        private void UpdateFlock(float dt, float time, Vector3 eye)
        {
            if (!FlockActive)
            {
                _flockCooldown -= dt;
                if (_flockCooldown > 0f) return;
                float a = _rng.Angle(), r = _rng.Range(120f, 170f);
                _flockPos = new Vector3(eye.X + MathF.Cos(a) * r, _rng.Range(35f, 55f), eye.Z + MathF.Sin(a) * r);
                // Across the sky rather than straight overhead.
                float h = a + MathF.PI + _rng.Range(-0.7f, 0.7f);
                _flockVel = new Vector3(MathF.Cos(h), 0f, MathF.Sin(h)) * 9f;
                for (int i = 0; i < FlockSize; i++)
                {
                    Flock[i].NextFlap = _rng.Range(0f, 1f);
                    Flock[i].Angle = _rng.Range(0f, 6f);
                }
                FlockActive = true;
            }
            _flockPos += _flockVel * dt;
            if (Flat(_flockPos - eye) > 230f * 230f)
            {
                FlockActive = false;
                _flockCooldown = _rng.Range(20f, 60f);
                return;
            }
            Vector3 fwd = Vector3.Normalize(_flockVel), side = new Vector3(-fwd.Z, 0f, fwd.X);
            for (int i = 0; i < FlockSize; i++)
            {
                ref Gull g = ref Flock[i];
                // A loose V.
                int rank = (i + 1) / 2;
                float s = i == 0 ? 0f : (i % 2 == 0 ? 1f : -1f);
                g.Pos = _flockPos - fwd * rank * 2.4f + side * s * rank * 2.2f + new Vector3(0f, MathF.Sin(time * 0.8f + g.Angle) * 0.6f, 0f);
                g.Forward = fwd;
                g.Roll = 0f;
                g.Wing = MathF.Sin(time * 7f + g.Angle) * 0.55f;
            }
        }

        private void Flap(ref Gull g, float time, int i)
        {
            if (time > g.NextFlap)
            {
                g.FlapUntil = time + _rng.Range(1f, 2.2f);
                g.NextFlap = g.FlapUntil + _rng.Range(3f, 8f);
            }
            g.Wing = time < g.FlapUntil ? MathF.Sin(time * 9f + i) * 0.6f : 0.12f + MathF.Sin(time * 0.7f + i) * 0.04f;
        }
    }
}
