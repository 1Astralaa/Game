using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Core;
using DeepContract.Game.Rendering;

namespace DeepContract.Game
{
    /// <summary>
    /// The KNI game. Milestone 1: proves the rendering pipeline the real game will
    /// use (code-generated flat-shaded geometry, BasicEffect lighting + fog) by
    /// drawing a slowly spinning, faceted cube in murky water.
    /// </summary>
    // "Game" alone would resolve to our DeepContract.Game namespace, so qualify the base type.
    public sealed class DeepContractGame : Microsoft.Xna.Framework.Game
    {
        // Shallow-water blue; also the clear colour so geometry fades into the fog.
        private static readonly Color WaterColor = new Color(18, 72, 96);

        private readonly GraphicsDeviceManager _graphics;
        private readonly GameStateService _state;
        private readonly Camera _camera = new Camera();

        private BasicEffect _effect;
        private Mesh _cube;
        private float _spin;

        // FPS counter: accumulate frames, publish twice a second.
        private int _fpsFrames;
        private double _fpsTimer;

        public DeepContractGame(GameStateService state)
        {
            _state = state;
            _graphics = new GraphicsDeviceManager(this)
            {
                GraphicsProfile = GraphicsProfile.HiDef,
                PreferMultiSampling = false,
                SynchronizeWithVerticalRetrace = true,
            };
            IsFixedTimeStep = false; // the browser's requestAnimationFrame paces us
        }

        protected override void LoadContent()
        {
            _effect = new BasicEffect(GraphicsDevice)
            {
                VertexColorEnabled = true,
                LightingEnabled = true,
                PreferPerPixelLighting = false,
                AmbientLightColor = new Vector3(0.35f, 0.42f, 0.48f),
                FogEnabled = true,
                FogColor = WaterColor.ToVector3(),
                FogStart = 2f,
                FogEnd = 16f,
            };
            // One soft "sunlight from above" light filtered through the water.
            _effect.DirectionalLight0.Enabled = true;
            _effect.DirectionalLight0.Direction = Vector3.Normalize(new Vector3(-0.4f, -1f, -0.3f));
            _effect.DirectionalLight0.DiffuseColor = new Vector3(0.9f, 0.95f, 0.85f);
            _effect.DirectionalLight0.SpecularColor = Vector3.Zero;
            _effect.DirectionalLight1.Enabled = false;
            _effect.DirectionalLight2.Enabled = false;

            // Palette-coloured cube: each face a different colour from the game's palette.
            var builder = new MeshBuilder();
            builder.AddBox(Vector3.Zero, new Vector3(2f), new[]
            {
                new Color(240, 170, 60),  // +X  salvage orange
                new Color(220, 80, 70),   // -X  warning red
                new Color(250, 230, 120), // +Y  Company yellow
                new Color(40, 60, 90),    // -Y  deep navy
                new Color(70, 190, 170),  // +Z  reef teal
                new Color(150, 90, 180),  // -Z  abyss purple
            });
            _cube = builder.Build(GraphicsDevice);

            _camera.Position = new Vector3(0f, 1.2f, 6f);
            _camera.Pitch = -0.18f;
        }

        protected override void UnloadContent()
        {
            _cube?.Dispose();
            _effect?.Dispose();
        }

        protected override void Update(GameTime gameTime)
        {
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
            _spin += dt * 0.6f;

            _fpsFrames++;
            _fpsTimer += gameTime.ElapsedGameTime.TotalSeconds;
            if (_fpsTimer >= 0.5)
            {
                _state.Fps = (float)(_fpsFrames / _fpsTimer);
                _fpsFrames = 0;
                _fpsTimer = 0;
            }

            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.Clear(WaterColor);
            GraphicsDevice.DepthStencilState = DepthStencilState.Default;
            GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
            GraphicsDevice.BlendState = BlendState.Opaque;

            _camera.Update(GraphicsDevice.Viewport.AspectRatio);

            // Gentle bob so it looks like it's floating.
            float bob = MathF.Sin(_spin * 1.7f) * 0.15f;
            _effect.World = Matrix.CreateRotationY(_spin) * Matrix.CreateRotationX(_spin * 0.45f)
                          * Matrix.CreateTranslation(0f, bob, 0f);
            _effect.View = _camera.View;
            _effect.Projection = _camera.Projection;

            foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _cube.Draw(GraphicsDevice);
            }

            _state.IsRunning = true;
            base.Draw(gameTime);
        }
    }
}
