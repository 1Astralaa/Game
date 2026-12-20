using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Rendering;
using DeepContract.Game.Rendering.Shaders;

namespace DeepContract.Game.Creatures
{
    /// <summary>
    /// Draws creatures (part by part, through the world shader), burning flares, ticking
    /// noise-makers and the line of the last harpoon shot.
    /// </summary>
    public sealed class CreatureRenderer : ICreaturePainter, IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly WorldEffect _effect;
        private readonly Mesh[] _parts;
        private readonly Mesh _flare;
        private readonly Mesh _noiseMaker;
        private readonly Mesh _line;

        public int CreaturesDrawn { get; private set; }

        public CreatureRenderer(GraphicsDevice device, WorldEffect effect, Mesh line)
        {
            _device = device;
            _effect = effect;
            _parts = CreatureMeshes.BuildAll(device);
            _flare = CreatureMeshes.BuildFlare(device);
            _noiseMaker = CreatureMeshes.BuildNoiseMaker(device);
            _line = line;
        }

        // The mutated strain of the creature being drawn: scaled about its position, tinted and glowing.
        private float _strainScale = 1f;
        private Vector3 _strainPivot, _strainGlow;

        public void Part(CreaturePart part, Matrix world, Vector3 emissive)
        {
            if (_strainScale != 1f)
                world = world * Matrix.CreateTranslation(-_strainPivot) * Matrix.CreateScale(_strainScale) * Matrix.CreateTranslation(_strainPivot);
            _effect.SetEmissive(emissive + _strainGlow);
            _effect.World = world;
            _effect.Apply();
            _parts[(int)part].Draw(_device);
        }

        public void Draw(CreatureDirector director, FrameEnvironment env, BoundingFrustum frustum, float maxDist)
        {
            int drawn = 0;
            float maxSq = maxDist * maxDist;
            var all = director.All;
            for (int i = 0; i < all.Count; i++)
            {
                Creature c = all[i];
                float radius = c is Leviathan l ? l.BodyLength * 0.6f : c is KelpStrangler ? 6f : c is ReefShiver ? 5f : c is GlassEel ? 5f : 3f;
                Vector3 centre = c is Leviathan lv ? lv.Spine[Leviathan.Segments / 2] : c.Position;
                if (Vector3.DistanceSquared(centre, env.CamPos) > (maxDist + radius) * (maxDist + radius)) continue;
                if (!frustum.Intersects(new BoundingSphere(centre, radius))) continue;
                StrainDef strain = Strains.Get(c.Strain);
                _strainScale = strain.Scale;
                _strainPivot = c.Position;
                _strainGlow = strain.Glow * (0.85f + 0.15f * MathF.Sin(env.Time * 2.3f + i));
                _effect.SetTint(strain.Tint, 0f);
                c.Draw(this, env.Time);
                drawn++;
            }
            _strainScale = 1f;
            _strainGlow = Vector3.Zero;
            _effect.SetTint(Vector3.One, 0f);
            CreaturesDrawn = drawn;

            var d = director.Distractions;
            for (int i = 0; i < d.Flares.Length; i++)
            {
                ref var f = ref d.Flares[i];
                if (!f.Active || Vector3.DistanceSquared(f.Position, env.CamPos) > maxSq) continue;
                _effect.SetEmissive(new Vector3(2.2f, 1.2f, 1.0f) * f.Intensity);
                _effect.World = Matrix.CreateRotationZ(1.2f) * Matrix.CreateRotationY(i * 1.7f) * Matrix.CreateTranslation(f.Position);
                _effect.Apply();
                _flare.Draw(_device);
            }
            for (int i = 0; i < d.NoiseMakers.Length; i++)
            {
                ref var n = ref d.NoiseMakers[i];
                if (!n.Active || Vector3.DistanceSquared(n.Position, env.CamPos) > maxSq) continue;
                float blink = n.PulseTimer < 0.1f ? 0.8f : 0f;
                _effect.SetEmissive(new Vector3(blink, blink * 0.8f, 0.1f));
                float jiggle = MathF.Sin(env.Time * 40f) * 0.05f;
                _effect.World = Matrix.CreateRotationZ(jiggle) * Matrix.CreateTranslation(n.Position);
                _effect.Apply();
                _noiseMaker.Draw(_device);
            }

            // The harpoon's tether, briefly.
            float age = env.Time - director.ShotTime;
            if (age >= 0f && age < 0.35f)
            {
                Vector3 from = director.ShotFrom - new Vector3(0f, 0.25f, 0f), to = director.ShotTo;
                Vector3 dir = to - from;
                float len = dir.Length();
                if (len > 0.1f)
                {
                    _effect.SetEmissive(new Vector3(0.8f, 0.8f, 0.6f) * (1f - age / 0.35f));
                    _effect.World = Matrix.CreateScale(0.6f, len, 0.6f) * UpTo(dir / len) * Matrix.CreateTranslation(from);
                    _effect.Apply();
                    _line.Draw(_device);
                }
            }
            _effect.SetEmissive(Vector3.Zero);
            _effect.World = Matrix.Identity;
        }

        /// <summary>Draws the other divers in a co-op crew (with their suit stripe colour and head lamp).</summary>
        public void DrawMates(MateView[] mates, FrameEnvironment env, BoundingFrustum frustum, float maxDist)
        {
            if (mates == null) return;
            float maxSq = maxDist * maxDist;
            for (int i = 0; i < mates.Length; i++)
            {
                ref MateView m = ref mates[i];
                if (!m.Visible || Vector3.DistanceSquared(m.Position, env.CamPos) > maxSq) continue;
                if (!frustum.Intersects(new BoundingSphere(m.Position, 1.8f))) continue;
                Matrix body;
                if (m.Standing)
                {
                    // Upright on deck (leaning with it as the boat rolls): head just below eye
                    // height, feet on the deck, facing where they look.
                    Vector3 up = m.Up.LengthSquared() > 0.5f ? m.Up : Vector3.Up;
                    Vector3 face = new Vector3(MathF.Sin(m.Yaw), 0f, -MathF.Cos(m.Yaw));
                    face = Vector3.Normalize(face - up * Vector3.Dot(face, up));
                    Matrix stand = Matrix.Identity;
                    stand.Right = up;
                    stand.Up = -face;
                    stand.Backward = Vector3.Cross(up, -face);
                    stand.Translation = m.Position - up * 0.3f;
                    Part(CreaturePart.DiverStand, stand, Vector3.Zero);
                    Part(CreaturePart.DiverStripe, Matrix.CreateTranslation(0.1f, 0.11f, 0f) * stand, m.Color * 0.55f);
                    Part(CreaturePart.DiverLamp, Matrix.CreateTranslation(-0.1f, -0.33f, 0f) * stand,
                        m.Torch > 0.05f ? new Vector3(1.6f, 1.5f, 1.2f) * m.Torch : Vector3.Zero);
                    continue;
                }
                body = Creature.Basis(m.Position, Rendering.Camera.DirectionFrom(m.Yaw, m.Pitch * 0.6f));
                Part(CreaturePart.DiverBody, body, Vector3.Zero);
                Part(CreaturePart.DiverStripe, body, m.Color * 0.55f);
                Part(CreaturePart.DiverLamp, body, m.Torch > 0.05f ? new Vector3(1.6f, 1.5f, 1.2f) * m.Torch : Vector3.Zero);
                float kick = env.Time * (3f + MathF.Min(m.Swim, 4f) * 2f);
                float amp = 0.15f + MathF.Min(m.Swim, 4f) * 0.08f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Matrix fin = Matrix.CreateRotationZ(MathF.Sin(kick + side) * amp) * Matrix.CreateTranslation(-1.5f, -0.14f, side * 0.11f) * body;
                    Part(CreaturePart.DiverFin, fin, Vector3.Zero);
                }
            }
            _effect.SetEmissive(Vector3.Zero);
            _effect.World = Matrix.Identity;
        }

        /// <summary>Rotation taking +Y onto <paramref name="dir"/>.</summary>
        private static Matrix UpTo(Vector3 dir)
        {
            Vector3 axis = Vector3.Cross(Vector3.Up, dir);
            float axisLen = axis.Length();
            if (axisLen < 1e-4f) return dir.Y > 0f ? Matrix.Identity : Matrix.CreateRotationX(MathF.PI);
            return Matrix.CreateFromAxisAngle(axis / axisLen, MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Up, dir), -1f, 1f)));
        }

        public void Dispose()
        {
            foreach (var m in _parts) m.Dispose();
            _flare.Dispose();
            _noiseMaker.Dispose();
        }
    }
}
