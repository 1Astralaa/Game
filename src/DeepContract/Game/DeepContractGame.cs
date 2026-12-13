using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Core;
using DeepContract.Game.Input;
using DeepContract.Game.Player;
using DeepContract.Game.Rendering;
using DeepContract.Game.World;

namespace DeepContract.Game
{
    /// <summary>
    /// The KNI game: owns the world, the diver, input and rendering, and publishes
    /// state for the Blazor UI each frame.
    /// </summary>
    // "Game" alone would resolve to our DeepContract.Game namespace, so qualify the base type.
    public sealed class DeepContractGame : Microsoft.Xna.Framework.Game
    {
        /// <summary>Fixed seed for now; contracts will pick a new one each dive (Milestone 4).</summary>
        private const int DefaultSeed = 20261213;

        private readonly GraphicsDeviceManager _graphics;
        private readonly GameStateService _state;
        private readonly Camera _camera = new Camera();
        private readonly InputManager _input = new InputManager();
        private readonly DiverController _diver = new DiverController();
        private readonly Atmosphere _atmosphere = new Atmosphere();
        private readonly FrameEnvironment _env = new FrameEnvironment();

        private GameWorld _world;
        private WorldRenderer _renderer;
        private float _time;
        private bool _torchOn;
        private Vector3 _torchDir = Vector3.Forward;
        private float _appliedRenderScale = -1f;

        // Debug teleport requested from the browser console (see Index.DebugTeleport).
        private static Vector3? _pendingTeleport;
        private static float _pendingYaw, _pendingPitch;
        private static bool? _pendingTorch;

        /// <summary>Moves the diver (testing aid). Yaw/pitch in degrees; yaw 90 looks along +X (towards the deep).</summary>
        public static void RequestTeleport(Vector3 position, float yawDegrees, float pitchDegrees, bool? torch)
        {
            _pendingTeleport = position;
            _pendingYaw = MathHelper.ToRadians(yawDegrees);
            _pendingPitch = MathHelper.ToRadians(pitchDegrees);
            _pendingTorch = torch;
        }

        // CPU time spent in our Update + Draw (excludes the browser and GPU).
        private long _frameStart;
        private double _cpuAccumMs;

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
            _state.WorldSeed = DefaultSeed;
            _world = new GameWorld(DefaultSeed);
            _world.Build(GraphicsDevice);
            _renderer = new WorldRenderer(GraphicsDevice, DefaultSeed);

            // Start floating off the boat's stern, facing along the hull towards the deep.
            _diver.Spawn(new Vector3(-10.5f, 0.3f, -2.5f), MathHelper.ToRadians(80f));
            _input.SetInitialDevice(_state.Settings.PreferredDevice);
            Console.WriteLine($"World built: {_world.Chunks.Count} chunks, {_world.Colliders.Count} colliders.");
        }

        protected override void UnloadContent()
        {
            _renderer?.Dispose();
            _world?.Dispose();
        }

        protected override void Update(GameTime gameTime)
        {
            // Clamp so a long hitch (tab switch, world generation) can't fling the diver.
            _frameStart = Stopwatch.GetTimestamp();
            float dt = MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.1f);
            _time += dt;
            Settings settings = _state.Settings;

            bool gameplay = !_state.NeedsDeviceChoice;
            if (_input.ActiveDevice == InputDevice.Unknown && settings.PreferredDevice != InputDevice.Unknown)
                _input.SetInitialDevice(settings.PreferredDevice);
            _input.Update(dt, settings, gameplay);

            if (_input.TorchPressed) _torchOn = !_torchOn;
            if (_input.QualityCyclePressed)
            {
                settings.Quality = (QualityLevel)(((int)settings.Quality + 1) % 3);
                _state.SaveSettings();
            }

            if (_pendingTeleport.HasValue)
            {
                _diver.Spawn(_pendingTeleport.Value, _pendingYaw);
                _diver.Pitch = _pendingPitch;
                if (_pendingTorch.HasValue) _torchOn = _pendingTorch.Value;
                _pendingTeleport = null;
            }

            _diver.Update(dt, _time, _input, _world);
            _world.Boat.Update(_time);

            _diver.ApplyToCamera(_camera);
            _camera.Update(GraphicsDevice.Viewport.AspectRatio);
            // The torch lags the view slightly, like a real head-mounted lamp.
            _torchDir = Vector3.Normalize(Vector3.Lerp(_torchDir, _camera.Forward, 1f - MathF.Exp(-14f * dt)));

            ApplyRenderScale(QualityProfile.For(settings.Quality).RenderScale);
            Publish(gameTime);
            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            _camera.Update(GraphicsDevice.Viewport.AspectRatio);
            _atmosphere.Compute(_env, _camera, _time, _torchOn, _torchDir);
            var quality = QualityProfile.For(_state.Settings.Quality);
            _renderer.Draw(_world, _env, _camera, quality, _atmosphere.Visibility);

            _state.IsRunning = true;
            base.Draw(gameTime);
            _cpuAccumMs += Stopwatch.GetElapsedTime(_frameStart).TotalMilliseconds;
        }

        private void ApplyRenderScale(float scale)
        {
            if (scale == _appliedRenderScale) return;
            _appliedRenderScale = scale;
            BrowserInput.SetRenderScale(scale);
        }

        private void Publish(GameTime gameTime)
        {
            _fpsFrames++;
            _fpsTimer += gameTime.ElapsedGameTime.TotalSeconds;
            if (_fpsTimer >= 0.5)
            {
                _state.Fps = (float)(_fpsFrames / _fpsTimer);
                _state.CpuFrameMs = (float)(_cpuAccumMs / _fpsFrames);
                _cpuAccumMs = 0;
                _fpsFrames = 0;
                _fpsTimer = 0;
            }

            _state.Depth = _diver.Depth;
            _state.ZoneName = _diver.Surfaced ? "Surface" : WorldLayout.ZoneName(WorldLayout.ZoneAt(_diver.Position.X));
            _state.Speed = _diver.Speed;
            _state.Surfaced = _diver.Surfaced;
            _state.Sprinting = _diver.Sprinting;
            _state.TorchOn = _torchOn;
            _state.DistanceToBoat = Vector3.Distance(_diver.Position, _world.Boat.Position);
            _state.ActiveDevice = _input.ActiveDevice;
            _state.PointerLocked = _input.PointerLocked;
            _state.ChunksDrawn = _renderer.ChunksDrawn;
        }
    }
}
