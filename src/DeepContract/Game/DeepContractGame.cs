using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Company;
using DeepContract.Game.Core;
using DeepContract.Game.Input;
using DeepContract.Game.Loot;
using DeepContract.Game.Oxygen;
using DeepContract.Game.Player;
using DeepContract.Game.Rendering;
using DeepContract.Game.World;

namespace DeepContract.Game
{
    /// <summary>
    /// The KNI game: owns the world, the diver, their air and torch, input and
    /// rendering, and publishes state for the Blazor UI each frame.
    /// </summary>
    // "Game" alone would resolve to our DeepContract.Game namespace, so qualify the base type.
    public sealed class DeepContractGame : Microsoft.Xna.Framework.Game
    {
        /// <summary>Fixed seed for now; contracts will pick a new one each dive (Milestone 4).</summary>
        private const int DefaultSeed = 20261213;
        /// <summary>Floating off the boat's stern, facing along the hull towards the deep.</summary>
        private static readonly Vector3 SpawnPoint = new Vector3(-10.5f, 0.3f, -2.5f);
        private static readonly float SpawnYaw = MathHelper.ToRadians(80f);
        /// <summary>Seconds before a death screen accepts "respawn" (so a held key doesn't skip it).</summary>
        private const float RespawnDelay = 1.5f;

        private readonly GraphicsDeviceManager _graphics;
        private readonly GameStateService _state;
        private readonly Camera _camera = new Camera();
        private readonly InputManager _input = new InputManager();
        private readonly DiverController _diver = new DiverController();
        private readonly Atmosphere _atmosphere = new Atmosphere();
        private readonly FrameEnvironment _env = new FrameEnvironment();
        private readonly OxygenSystem _oxygen = new OxygenSystem();
        private readonly Torch _torch = new Torch();
        private readonly SalvageSystem _salvage = new SalvageSystem();

        private GameWorld _world;
        private WorldRenderer _renderer;
        private float _time;
        private Vector3 _torchDir = Vector3.Forward;
        private float _appliedRenderScale = -1f;

        // Debug teleport requested from the browser console (see Index.DebugTeleport).
        private static Vector3? _pendingTeleport;
        private static float _pendingYaw, _pendingPitch;
        private static bool? _pendingTorch;
        private static float? _pendingOxygen;
        private static int? _pendingCredits;

        // Warning latches, so each message shows once per dip below its threshold.
        private bool _warnedLow, _warnedCritical, _warnedEmpty, _warnedPressure, _warnedBattery;
        private bool _wasSurfaced = true;
        private float _surfacedAtFraction = 1f;
        private AirVent _lastVent;
        private float _deadFor;
        private float _diveSeconds;
        private float _maxDepth;
        private int _memoCounter;

        /// <summary>Moves the diver (testing aid). Yaw/pitch in degrees; yaw 90 looks along +X (towards the deep).</summary>
        public static void RequestTeleport(Vector3 position, float yawDegrees, float pitchDegrees, bool? torch)
        {
            _pendingTeleport = position;
            _pendingYaw = MathHelper.ToRadians(yawDegrees);
            _pendingPitch = MathHelper.ToRadians(pitchDegrees);
            _pendingTorch = torch;
        }

        private static GameWorld _current;

        /// <summary>Vent positions for testing ("x, y, z, lure|air, reserve" per line).</summary>
        public static string DescribeVents()
        {
            if (_current == null) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var v in _current.Vents.Vents)
                sb.AppendLine(FormattableString.Invariant($"{v.Position.X:0},{v.Position.Y:0.0},{v.Position.Z:0},{(v.IsLure ? "lure" : "air")},{v.Reserve:0}"));
            return sb.ToString();
        }

        /// <summary>Wreck positions for testing ("name, x, y, z" per line).</summary>
        public static string DescribeWrecks()
        {
            if (_current == null) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var w in _current.Wrecks)
                sb.AppendLine(FormattableString.Invariant($"{w.Name},{w.Position.X:0},{w.Position.Y:0.0},{w.Position.Z:0}"));
            return sb.ToString();
        }

        private static SalvageSystem _currentSalvage;

        /// <summary>Items lying in the world, for testing ("id, name, x, y, z, value" per line).</summary>
        public static string DescribeItems()
        {
            if (_currentSalvage == null) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var it in _currentSalvage.Items.Items)
                if (it.State == ItemState.InWorld)
                    sb.AppendLine(FormattableString.Invariant($"{it.Id},{it.Def.Name},{it.Position.X:0.0},{it.Position.Y:0.0},{it.Position.Z:0.0},{it.Value}"));
            return sb.ToString();
        }

        /// <summary>Adds credits (testing aid).</summary>
        public static void RequestCredits(int amount) => _pendingCredits = amount;

        /// <summary>Sets the tank to this many seconds (testing aid).</summary>
        public static void RequestOxygen(float seconds) => _pendingOxygen = seconds;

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
            _renderer = new WorldRenderer(GraphicsDevice, _world);
            _current = _world;

            _salvage.Init(_state, _oxygen, _torch);
            _currentSalvage = _salvage;
            _salvage.Generate(DefaultSeed, _world);
            _renderer.SetItems(_salvage.Items);
            Respawn();
            _input.SetInitialDevice(_state.Settings.PreferredDevice);
            Console.WriteLine($"World built: {_world.Chunks.Count} chunks, {_world.Colliders.Count} colliders, {_world.Vents.Vents.Count} air vents, {_world.Wrecks.Count} wrecks, {_salvage.Items.Items.Count} items.");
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

            bool alive = !_oxygen.Dead;
            bool terminal = _state.TerminalOpen;
            bool gameplay = !_state.NeedsDeviceChoice && alive && !terminal;
            if (_input.ActiveDevice == InputDevice.Unknown && settings.PreferredDevice != InputDevice.Unknown)
                _input.SetInitialDevice(settings.PreferredDevice);
            _input.Update(dt, settings, gameplay);

            if (!alive)
            {
                _deadFor += dt;
                if (_deadFor > RespawnDelay && (_input.ConfirmPressed || _state.RespawnRequested))
                    Respawn();
            }
            _state.RespawnRequested = false;
            if (terminal) UpdateTerminal();

            if (_input.TorchPressed && !_torch.Toggle())
                _state.ShowToast(Memos.BatteryDead);
            if (_input.QualityCyclePressed)
            {
                settings.Quality = (QualityLevel)(((int)settings.Quality + 1) % 3);
                _state.SaveSettings();
            }

            ApplyDebugRequests();

            _diver.Update(dt, _time, _input, _world);
            _world.Boat.Update(_time);
            UpdateBreathing(dt);
            float distToBoat = Vector3.Distance(_diver.Position, _world.Boat.Position);
            _torch.Update(dt, charging: _diver.Surfaced && distToBoat < 12f);
            if (_torch.Low && _torch.On && !_warnedBattery) { _warnedBattery = true; _state.ShowToast(Memos.BatteryLow); }
            if (!_torch.Low) _warnedBattery = false;

            _diver.ApplyToCamera(_camera);
            _camera.Update(GraphicsDevice.Viewport.AspectRatio);
            // The torch lags the view slightly, like a real head-mounted lamp.
            _torchDir = Vector3.Normalize(Vector3.Lerp(_torchDir, _camera.Forward, 1f - MathF.Exp(-14f * dt)));

            _salvage.Update(dt, gameplay, _input, _diver, _camera, _world);
            _renderer.Highlight = _salvage.TargetItem;

            ApplyRenderScale(QualityProfile.For(settings.Quality).RenderScale);
            Publish(gameTime);
            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            _camera.Update(GraphicsDevice.Viewport.AspectRatio);
            _atmosphere.Compute(_env, _camera, _time, _torch.Power, _torchDir);
            var quality = QualityProfile.For(_state.Settings.Quality);
            _renderer.Draw(_world, _env, _camera, quality, _atmosphere.Visibility);

            _state.IsRunning = true;
            base.Draw(gameTime);
            _cpuAccumMs += Stopwatch.GetElapsedTime(_frameStart).TotalMilliseconds;
        }

        private void Respawn()
        {
            _diver.Spawn(SpawnPoint, SpawnYaw);
            DiveGear gear = _salvage.Run.BuildGear();
            _oxygen.Reset(gear);
            _torch.Reset(gear.TorchBatterySeconds);
            _warnedLow = _warnedCritical = _warnedEmpty = _warnedPressure = _warnedBattery = false;
            _wasSurfaced = true;
            _lastVent = null;
            _deadFor = 0f;
            _diveSeconds = 0f;
            _maxDepth = 0f;
            _state.Dead = false;
            _state.DeathCause = DeathCause.None;
            _state.SalvageLost = 0;
        }

        /// <summary>The boat terminal is open: menu navigation and purchases.</summary>
        private void UpdateTerminal()
        {
            int count = ShopCatalog.All.Length;
            if (_input.MenuUp) _state.TerminalIndex = (_state.TerminalIndex + count - 1) % count;
            if (_input.MenuDown) _state.TerminalIndex = (_state.TerminalIndex + 1) % count;
            int buy = _state.PurchaseRequest;
            _state.PurchaseRequest = -1;
            if (_input.MenuSelect) buy = _state.TerminalIndex;
            if (buy >= 0)
            {
                _state.TerminalIndex = buy;
                _state.TerminalMessage = _salvage.Buy(buy);
            }
            if (_input.MenuClose || _state.TerminalCloseRequested)
                _state.TerminalOpen = false;
            _state.TerminalCloseRequested = false;
        }

        private void ApplyDebugRequests()
        {
            if (_pendingTeleport.HasValue)
            {
                _diver.Spawn(_pendingTeleport.Value, _pendingYaw);
                _diver.Pitch = _pendingPitch;
                if (_pendingTorch.HasValue) _torch.SetOn(_pendingTorch.Value);
                _pendingTeleport = null;
            }
            if (_pendingCredits.HasValue)
            {
                _salvage.Run.Credits += _pendingCredits.Value;
                _pendingCredits = null;
            }
            if (_pendingOxygen.HasValue)
            {
                _oxygen.Oxygen = Math.Clamp(_pendingOxygen.Value, 0f, _oxygen.Capacity);
                _pendingOxygen = null;
            }
        }

        /// <summary>Air, vents, fear, pressure, and the Company's running commentary.</summary>
        private void UpdateBreathing(float dt)
        {
            bool wasDead = _oxygen.Dead;
            float depth = _diver.Depth;
            bool surfaced = _diver.Surfaced;

            AirVent vent = _world.Vents.Update(dt, _diver.Position);
            float ventRate = wasDead ? 0f : _world.Vents.Breathe(dt, _oxygen.Capacity - _oxygen.Oxygen);
            if (vent != _lastVent && vent != null && !wasDead)
            {
                if (vent.IsLure)
                {
                    _oxygen.Scare(0.45f);
                    _state.ShowToast(Memos.Lure, urgent: true);
                }
                else if (ventRate <= 0f) _state.ShowToast(Memos.VentDry);
                else if (_oxygen.Fraction < 0.9f) _state.ShowToast(Memos.VentFound);
            }
            _lastVent = vent;

            // Deep and dark is frightening; a working torch takes most of the edge off.
            float darkness = WorldLayout.SmoothStep(30f, 90f, depth) * (_torch.Power > 0.5f ? 0.25f : 1f);
            var ctx = new BreathingContext
            {
                Surfaced = surfaced,
                Depth = depth,
                Swimming = _input.Move.LengthSquared() > 0.01f && !_diver.ScooterThrust,
                Sprinting = _diver.Sprinting,
                CarriedKg = _diver.CarriedKg,
                Darkness = darkness,
                VentRate = ventRate,
            };
            _oxygen.Update(dt, ctx);

            if (!_oxygen.Dead)
            {
                if (!surfaced) _diveSeconds += dt;
                _maxDepth = MathF.Max(_maxDepth, depth);
            }

            // --- Warnings ---
            float f = _oxygen.Fraction;
            if (f < OxygenTuning.LowFraction && !_warnedLow) { _warnedLow = true; _state.ShowToast(Memos.Pick(Memos.LowOxygen, _memoCounter++)); }
            if (f < OxygenTuning.CriticalFraction && !_warnedCritical) { _warnedCritical = true; _state.ShowToast(Memos.Pick(Memos.CriticalOxygen, _memoCounter++), urgent: true); }
            if (_oxygen.OutOfAir && !_warnedEmpty && !_oxygen.Dead) { _warnedEmpty = true; _state.ShowToast(Memos.OutOfAir, urgent: true); }
            if (f > OxygenTuning.LowFraction + 0.05f) _warnedLow = false;
            if (f > OxygenTuning.CriticalFraction + 0.05f) _warnedCritical = false;
            if (!_oxygen.OutOfAir) _warnedEmpty = false;
            if (depth > _oxygen.Gear.DepthRating && !_warnedPressure) { _warnedPressure = true; _state.ShowToast(Memos.PressureWarning, urgent: true); }
            if (depth < _oxygen.Gear.DepthRating - 5f) _warnedPressure = false;

            if (surfaced && !_wasSurfaced) _surfacedAtFraction = f;
            if (surfaced && _surfacedAtFraction < 0.6f && f >= 0.999f) { _surfacedAtFraction = 1f; _state.ShowToast(Memos.Refilled); }
            _wasSurfaced = surfaced;

            if (_oxygen.Dead && !wasDead)
            {
                _deadFor = 0f;
                _torch.SetOn(false);
                _state.SalvageLost = _salvage.DropAll(_diver.Position);
                _state.TerminalOpen = false;
                _state.DeathMemo = Memos.Pick(_oxygen.Death == DeathCause.Crushed ? Memos.Crushed : Memos.Drowned, _memoCounter++);
                _state.Toast = "";
            }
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

            _state.GameTime = _time;
            _state.Depth = _diver.Depth;
            _state.SeabedDepth = -_world.Seabed.HeightAt(_diver.Position.X, _diver.Position.Z);
            _state.MaxDepth = _maxDepth;
            float heading = MathHelper.ToDegrees(_diver.Yaw) % 360f;
            _state.Heading = heading < 0f ? heading + 360f : heading;
            Vector3 toBoat = _world.Boat.Position - _diver.Position;
            float bearing = MathHelper.ToDegrees(MathF.Atan2(toBoat.X, -toBoat.Z));
            _state.BoatBearing = WrapDegrees(bearing - _state.Heading);
            _state.ZoneName = _diver.Surfaced ? "Surface" : WorldLayout.ZoneName(WorldLayout.ZoneAt(_diver.Position.X));
            _state.Speed = _diver.Speed;
            _state.Surfaced = _diver.Surfaced;
            _state.Sprinting = _diver.Sprinting;
            _state.TorchOn = _torch.On;
            _state.Battery = _torch.Battery;
            _state.BatteryLow = _torch.Low;
            _state.DistanceToBoat = Vector3.Distance(_diver.Position, _world.Boat.Position);

            _state.Oxygen = _oxygen.Oxygen;
            _state.OxygenCapacity = _oxygen.Capacity;
            _state.OxygenDrain = _oxygen.DrainRate;
            _state.OxygenRefill = _oxygen.RefillRate;
            _state.OutOfAir = _oxygen.OutOfAir;
            _state.BreathHold = _oxygen.BreathHold;
            _state.InVent = _lastVent != null && !_lastVent.IsLure && _oxygen.RefillRate > 0f;
            _state.Fear = _oxygen.Fear;
            _state.Pulse = _oxygen.Pulse(_diver.Sprinting);
            _state.PressureStress = _oxygen.PressureStress;
            _state.DepthRating = _oxygen.Gear.DepthRating;
            _state.Dead = _oxygen.Dead;
            _state.DeathCause = _oxygen.Death;
            _state.DiveSeconds = _diveSeconds;
            _state.CanRespawn = _oxygen.Dead && _deadFor > RespawnDelay;
            PublishSalvage();
            _state.ActiveDevice = _input.ActiveDevice;
            _state.PointerLocked = _input.PointerLocked;
            _state.ChunksDrawn = _renderer.ChunksDrawn;
        }

        private void PublishSalvage()
        {
            var run = _salvage.Run;
            var c = run.Contract;
            _state.Credits = run.Credits;
            _state.ContractNumber = c.Number;
            _state.Quota = c.Quota;
            _state.Deposited = c.Deposited;
            _state.DaysLeft = c.DaysLeft;
            _state.TargetName = c.Target?.Name ?? "";
            _state.TargetsDeposited = c.TargetsDeposited;
            _state.TargetsRequired = c.TargetsRequired;
            _state.TargetBonus = c.TargetBonus;

            var inv = _salvage.Inventory;
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                WorldItem it = inv[i];
                _state.SlotName[i] = it?.Def.Name;
                _state.SlotValue[i] = it?.Value ?? 0;
                _state.SlotKg[i] = it?.Def.WeightKg ?? 0f;
                _state.SlotIsTool[i] = it != null && !it.Def.IsSalvage;
                _state.SlotCharge[i] = it != null && it.Def.Tool == ToolKind.Scooter ? it.Charge : -1f;
                _state.SlotIsTarget[i] = it != null && it.Def == c.Target;
            }
            _state.ActiveSlot = inv.Active;
            _state.LoadKg = inv.TotalKg;
            _state.LoadFactor = _diver.LoadFactor;
            _state.Prompt = _salvage.Prompt;
            _state.ScooterRunning = _diver.ScooterThrust;
            _state.UseHint = inv.ActiveItem?.Def.Tool switch
            {
                ToolKind.Canister => "+45 s air",
                ToolKind.Scooter => "hold to ride",
                ToolKind.Basket => "set it down here",
                _ => "",
            };

            Basket basket = _salvage.Items.Basket;
            _state.BasketOwned = basket.Unlocked;
            _state.BasketItems = basket.Contents.Count;
            _state.BasketValue = basket.ContentsValue;
            _state.BasketStatus = basket.Phase switch
            {
                BasketPhase.Home => "at the boat",
                BasketPhase.Carried => "in your hands",
                BasketPhase.Sinking => "sinking",
                BasketPhase.Placed => "on the seabed",
                BasketPhase.Rising => "rising",
                BasketPhase.Returning => "being winched in",
                _ => "",
            };

            if (_state.TerminalOpen)
            {
                if (_state.ShopStatus.Length != ShopCatalog.All.Length)
                    _state.ShopStatus = new string[ShopCatalog.All.Length];
                for (int i = 0; i < ShopCatalog.All.Length; i++)
                    _state.ShopStatus[i] = run.CannotBuy(i, inv.HasFreeSlot);
            }
        }

        private static float WrapDegrees(float a)
        {
            a %= 360f;
            if (a > 180f) a -= 360f;
            if (a < -180f) a += 360f;
            return a;
        }
    }
}
