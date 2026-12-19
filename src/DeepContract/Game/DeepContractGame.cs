using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using DeepContract.Game.Audio;
using DeepContract.Game.Company;
using DeepContract.Game.Core;
using DeepContract.Game.Creatures;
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
    public sealed partial class DeepContractGame : Microsoft.Xna.Framework.Game
    {
        /// <summary>Fixed seed for now; contracts will pick a new one each dive (Milestone 4).</summary>
        private const int DefaultSeed = 20261213;
        /// <summary>Standing on the boat's work deck, looking aft over the stern towards the dive platform.</summary>
        private static readonly float SpawnYaw = MathHelper.ToRadians(-90f);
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
        private readonly CreatureDirector _creatures = new CreatureDirector();
        private GameAudio _audio;
        private DiverPrey _prey;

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
        private static float? _pendingHour;
        /// <summary>Testing aid: don't pause when the mouse pointer isn't locked (automated browsers can't lock it).</summary>
        public static bool NoAutoPause;

        public static void RequestCommand(string command) { if (_currentState != null) _currentState.Command = command; }

        /// <summary>Sets the shift clock (testing aid).</summary>
        public static void RequestHour(float hour) => _pendingHour = hour;
        private static int? _pendingCredits;
        private static int? _pendingQuota;
        private static string _pendingTool;
        private static bool _pendingUse, _pendingInteract;
        private static CreatureDirector _currentCreatures;
        private static Player.DiverController _currentDiver;

        // Creature warnings (latched like the air warnings).
        private bool _warnedLeviathan, _warnedHunted, _wasCalm;
        private bool _deathHandled;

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
        /// <summary>Testing aid: stand the diver on the boat at (x, z) in boat space.</summary>
        public static void RequestBoard(float x, float z, float yawDegrees, bool below = false)
        {
            _pendingBoard = new Vector3(x, below ? Boat.BelowFloor + 0.1f : 99f, z);
            _pendingYaw = MathHelper.ToRadians(yawDegrees);
        }

        public static void RequestLook(float yawDegrees, float pitchDegrees) => _pendingLook = new Vector2(yawDegrees, pitchDegrees);
        private static Vector2? _pendingLook;

        private static Vector3? _pendingBoard;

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

        /// <summary>Creatures for testing ("kind, x, y, z, state" per line).</summary>
        public static string DescribeCreatures() => _currentCreatures?.Describe() ?? "";

        /// <summary>
        /// The boat marker on the HUD: over the top of the mast when it's in view, otherwise on
        /// the edge of the screen pointing the way. Hidden when you're aboard or right beside it.
        /// </summary>
        // The marker's smoothed screen position (%), arrow angle and how far it's switched to "edge" mode (0..1).
        private float _markX = 50f, _markY = 50f, _markAngle, _markEdge;
        private bool _markShown;

        /// <summary>
        /// Places the BOAT marker. It glides rather than jumps: the target position is worked out each
        /// frame (over the mast when it's on screen, on the screen edge in its direction when it isn't),
        /// then the marker eases towards it, and the arrow turns the short way round.
        /// </summary>
        private void PublishBoatMarker(float dt)
        {
            float dist = _world.Boat.DistanceTo(_diver.Position);
            bool show = !_diver.OnBoat && !_diver.Climbing && !_oxygen.Dead && dist > 25f;
            _state.BoatMarkVisible = show;
            if (!show) { _markShown = false; return; }
            Vector3 mast = Vector3.Transform(new Vector3(-1f, 12.5f, 0f), _world.Boat.World);
            _state.BoatMarkDist = (int)dist;
            Vector3 v = Vector3.Transform(mast, _camera.View);
            Vector4 clip = Vector4.Transform(new Vector4(mast, 1f), _camera.View * _camera.Projection);

            float tx, ty, tAngle;
            bool edge = true;
            if (v.Z < -0.2f && clip.W > 0.01f)
            {
                float x = clip.X / clip.W, y = clip.Y / clip.W;
                if (x > -0.94f && x < 0.94f && y > -0.88f && y < 0.88f)
                    edge = false;
            }
            if (!edge)
            {
                tx = (clip.X / clip.W * 0.5f + 0.5f) * 100f;
                ty = (0.5f - clip.Y / clip.W * 0.5f) * 100f;
                tAngle = 0f;
            }
            else
            {
                // Off screen or behind you: on the edge, in the boat's direction.
                float dx = v.X, dy = v.Y;
                if (v.Z > 0f) dy = MathF.Min(dy, 0f) * 0.3f; // behind: keep to the sides, where turning will bring it in
                if (MathF.Abs(dx) < 0.01f && MathF.Abs(dy) < 0.01f) dx = _markX < 50f ? -0.01f : 0.01f;
                float len = MathF.Max(MathF.Abs(dx) / 0.92f, MathF.Abs(dy) / 0.84f);
                float ex = dx / len, ey = dy / len;
                // Keep clear of the HUD panels in the corners.
                tx = MathHelper.Clamp((ex * 0.5f + 0.5f) * 100f, 3f, 97f);
                ty = MathHelper.Clamp((0.5f - ey * 0.5f) * 100f, 46f, 80f);
                // The arrow points from the middle of the screen out towards the boat.
                tAngle = MathHelper.ToDegrees(MathF.Atan2(dx, dy));
            }

            if (!_markShown)
            {
                _markX = tx; _markY = ty; _markAngle = tAngle; _markEdge = edge ? 1f : 0f;
                _markShown = true;
            }
            else
            {
                float k = 1f - MathF.Exp(-10f * dt);
                _markX += (tx - _markX) * k;
                _markY += (ty - _markY) * k;
                float turn = ((tAngle - _markAngle) % 360f + 540f) % 360f - 180f;
                _markAngle += turn * (1f - MathF.Exp(-8f * dt));
                _markEdge += ((edge ? 1f : 0f) - _markEdge) * (1f - MathF.Exp(-12f * dt));
            }
            _state.BoatMarkX = _markX;
            _state.BoatMarkY = _markY;
            _state.BoatMarkAngle = _markAngle;
            _state.BoatMarkEdge = _markEdge > 0.5f;
            _state.BoatMarkEdgeAmount = _markEdge;
        }

        /// <summary>Gives the run a shop upgrade for free (testing aid).</summary>
        public static void RequestOwn(string id)
        {
            int i = Company.ShopCatalog.IndexOf(id);
            if (i >= 0 && _currentSalvage != null) _currentSalvage.Run.Owned[i] = true;
        }

        /// <summary>Moves a creature (and its home) somewhere (testing aid).</summary>
        public static void MoveCreature(int index, Vector3 to)
        {
            Creature c = _currentCreatures?.At(index);
            if (c == null) return;
            c.Position = to;
            c.Home = to;
        }

        private static GameStateService _currentState;
        private static DeepContractGame _currentGame;
        /// <summary>Phase, day, clock and money, for testing.</summary>
        public static string DescribeRun()
        {
            var s = _currentState;
            if (s == null) return "";
            return FormattableString.Invariant($"phase={s.Phase} paused={s.Paused} day={s.Day}/{s.DaysTotal} hour={s.Hour:0.00} contract={s.ContractNumber} quota={s.Deposited}/{s.Quota} credits={s.Credits} dead={s.Dead} save={s.HasSave} pos={s.DiverPosition.X:0.00},{s.DiverPosition.Y:0.00},{s.DiverPosition.Z:0.00} onBoat={s.OnBoat} calm={(_currentCreatures?.Calm ?? false)} site={s.WorldSeed} deep={World.WorldLayout.DeepDir.X:0.000},{World.WorldLayout.DeepDir.Y:0.000} shift={World.WorldLayout.Shift:0} course={s.CourseChoice} torch={s.HasTorch} yaw={(_currentDiver?.Yaw ?? 0f):0.000} pitch={(_currentDiver?.Pitch ?? 0f):0.000} device={s.ActiveDevice}");
        }

        /// <summary>Puts a tool in the diver's hands (testing aid).</summary>
        public static void RequestTool(string id) => _pendingTool = id;
        private static int _pendingGrab;
        /// <summary>Debug: puts up to <paramref name="count"/> loose salvage items straight into your hands.</summary>
        public static void RequestGrabSalvage(int count) => _pendingGrab = count;

        /// <summary>Presses Use / interact for one frame (testing aid; pointer lock is awkward in automation).</summary>
        public static void RequestUse() => _pendingUse = true;
        public static void RequestInteract() => _pendingInteract = true;

        /// <summary>Adds credits (testing aid).</summary>
        public static void RequestCredits(int amount) => _pendingCredits = amount;
        public static void RequestQuota(int amount) => _pendingQuota = amount;

        /// <summary>Sets the tank to this many seconds (testing aid).</summary>
        public static void RequestOxygen(float seconds) => _pendingOxygen = seconds;

        // CPU time spent in our Update + Draw (excludes the browser and GPU).
        private long _frameStart;
        private double _cpuAccumMs, _cpuPeakMs;

        private int _fpsFrames;
        private double _fpsTimer;

        public DeepContractGame(GameStateService state)
        {
            _state = state;
            _currentState = state;
            _currentGame = this;
            _recentlyReleased = RecentlyReleased;
            _audio = new GameAudio(state);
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
            _salvage.Init(_state, _oxygen, _torch);
            _currentSalvage = _salvage;
            _prey = new DiverPrey(_diver, _oxygen, _state);
            _prey.Met = MeetCreature;
            InitCoop();
            _currentCreatures = _creatures;
            _currentDiver = _diver;
            _salvage.Creatures = _creatures;
            BootWorld();
            Respawn();
            _input.SetInitialDevice(_state.Settings.PreferredDevice);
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
            _camera.FieldOfView = MathHelper.ToRadians(Math.Clamp(settings.FieldOfView, 50f, 110f));

            ProcessCommand();
            PumpNet(dt);
            if (_input.ActiveDevice == InputDevice.Unknown && settings.PreferredDevice != InputDevice.Unknown)
                _input.SetInitialDevice(settings.PreferredDevice);

            if (_state.Phase == GamePhase.Loading)
            {
                _input.Update(dt, settings, false);
                _loadDelay -= dt;
                if (_loadDelay <= 0f && _afterLoad != null)
                {
                    Action work = _afterLoad;
                    _afterLoad = null;
                    work();
                }
                Publish(gameTime);
                base.Update(gameTime);
                return;
            }

            if (_state.Phase != GamePhase.Diving)
            {
                // Title screen, end-of-day summary, review: the boat bobs, the UI has the controls.
                _input.Update(dt, settings, false);
                PublishNav();
                _world.Boat.Update(_time, settings.ReduceMotion);
                UpdateMenuCamera();
                _camera.Update(GraphicsDevice.Viewport.AspectRatio);
                _torch.SetOn(false);
                ApplyRenderScale(QualityProfile.For(settings.Quality).RenderScale);
                Publish(gameTime);
                base.Update(gameTime);
                return;
            }

            bool alive = !_oxygen.Dead;
            bool terminal = _state.TerminalOpen;
            // In co-op the ocean doesn't pause: the menu comes up but the world carries on.
            // The pause that comes from the mouse being free mustn't stop us asking for the mouse
            // back, or the two chase each other: lock, unpause, lock released, pause, ... every frame.
            bool wantPointer = !_state.NeedsDeviceChoice && alive && !terminal && !_padPaused;
            bool coopPaused = Coop && IsPaused;
            bool gameplay = wantPointer && !coopPaused;
            _input.Update(dt, settings, gameplay, wantPointer);
            if (_input.PausePressed && alive && !terminal) _padPaused = !_padPaused;
            if (_state.SlotRequest >= 0) { if (gameplay) _input.SlotPressed = _state.SlotRequest; _state.SlotRequest = -1; }
            _input.ShowTouchControls(_state.Phase == GamePhase.Diving && !terminal && !_padPaused && !IsPaused && (alive || _spectating));
            ApplyDebugRequests();
            bool paused = IsPaused;
            _state.Paused = paused;
            if (paused && Coop) PublishNav();
            else if (paused)
            {
                // Frozen. The pause menu (Blazor) takes keyboard / controller navigation.
                PublishNav();
                _diver.ApplyToCamera(_camera);
                _camera.Update(GraphicsDevice.Viewport.AspectRatio);
                ApplyRenderScale(QualityProfile.For(settings.Quality).RenderScale);
                Publish(gameTime);
                base.Update(gameTime);
                return;
            }
            if (!paused) _state.ShiftNotStarted = false;

            if (!alive)
            {
                _deadFor += dt;
                if (_deadFor > RespawnDelay && (_input.ConfirmPressed || _state.RespawnRequested))
                    AfterDeath();
            }
            _state.RespawnRequested = false;
            if (terminal) UpdateTerminal();
            if (_state.Phase != GamePhase.Diving) { Publish(gameTime); base.Update(gameTime); return; }

            if (_input.TorchPressed)
            {
                if (!_oxygen.Gear.HasTorch) _state.ShowToast(Memos.NoTorch);
                else if (!_torch.Toggle()) _state.ShowToast(Memos.BatteryDead);
            }
            if (_input.QualityCyclePressed)
            {
                settings.Quality = (QualityLevel)(((int)settings.Quality + 1) % 3);
                _state.SaveSettings();
            }
            UpdateMap(dt, gameplay);

            bool wasClimbing = _diver.Climbing;
            _diver.ReduceMotion = settings.ReduceMotion;
            _diver.Update(dt, _time, _input, _world);
            _world.Boat.Update(_time, settings.ReduceMotion);
            BoatSounds(wasClimbing);
            UpdateBreathing(dt);
            float distToBoat = _world.Boat.DistanceTo(_diver.Position);
            _torch.Update(dt, charging: _diver.Surfaced && distToBoat < 6f);
            if (_torch.Low && _torch.On && !_warnedBattery) { _warnedBattery = true; _state.ShowToast(Memos.BatteryLow); }
            if (!_torch.Low) _warnedBattery = false;

            UpdateCrew(dt);
            UpdateSpectating();
            if (_spectating) ApplySpectateCamera();
            else _diver.ApplyToCamera(_camera);
            _camera.Update(GraphicsDevice.Viewport.AspectRatio);
            // The torch lags the view slightly, like a real head-mounted lamp.
            _torchDir = Vector3.Normalize(Vector3.Lerp(_torchDir, _camera.Forward, 1f - MathF.Exp(-14f * dt)));
            if (!_spectating) { _viewTorchPower = _torch.Power; _viewTorchDir = _torchDir; }

            StreamWorld(settings);
            UpdateCreatures(dt, gameplay);
            UpdateShift(dt);
            UpdateSurvey(dt);
            HandleDeath();
            if (_state.Phase == GamePhase.Diving)
            {
                _salvage.Update(dt, gameplay, _input, _diver, _camera, _world);
                _renderer.Highlight = _salvage.TargetItem;
            }

            ApplyRenderScale(QualityProfile.For(settings.Quality).RenderScale);
            Publish(gameTime);
            base.Update(gameTime);
        }

        /// <summary>How close a diver gets to a region before its salvage and creatures appear.</summary>
        private const float ActivateRange = 110f;
        private int _activationBudget;

        /// <summary>
        /// The sea has no edge: builds the terrain around the camera (a few milliseconds a
        /// frame at most) and, on the host, fills regions with salvage and creatures as
        /// any diver nears them. Crew members get the host's region list in snapshots.
        /// </summary>
        private void StreamWorld(Settings settings)
        {
            var q = QualityProfile.For(settings.Quality);
            _world.Stream(_camera.Position, q.DrawDistance + 30f, budgetMs: 3f);
            if (!Authority) return;
            // One new region a frame at most, so swimming into new water never hitches.
            _activationBudget = 1;
            for (int i = 0; i < _allPrey.Length; i++)
            {
                Prey p = _allPrey[i];
                if (p != null && p.Alive) ActivateAround(p.Position);
            }
            if (!Coop) ActivateAround(_diver.Position);
        }

        private void ActivateAround(Vector3 p)
        {
            int rx0 = WorldLayout.RegionOf(p.X - ActivateRange), rx1 = WorldLayout.RegionOf(p.X + ActivateRange);
            int rz0 = WorldLayout.RegionOf(p.Z - ActivateRange), rz1 = WorldLayout.RegionOf(p.Z + ActivateRange);
            for (int rz = rz0; rz <= rz1; rz++)
            {
                for (int rx = rx0; rx <= rx1; rx++)
                {
                    // Distance from the point to the region's square.
                    float x0 = rx * WorldLayout.RegionSize, z0 = rz * WorldLayout.RegionSize;
                    float dx = MathF.Max(0f, MathF.Max(x0 - p.X, p.X - (x0 + WorldLayout.RegionSize)));
                    float dz = MathF.Max(0f, MathF.Max(z0 - p.Z, p.Z - (z0 + WorldLayout.RegionSize)));
                    if (dx * dx + dz * dz > ActivateRange * ActivateRange) continue;
                    if (_salvage.Items.HasRegion(rx, rz) && _creatures.HasRegion(WorldLayout.Key(rx, rz))) continue;
                    if (_activationBudget <= 0) return;
                    _activationBudget--;
                    if (_salvage.Items.ActivateRegion(_world, rx, rz)) _salvage.ItemsDirty = true;
                    _creatures.ActivateRegion(rx, rz);
                }
            }
        }

        /// <summary>The death screen was dismissed: end the run, or (respawn mode) back to the boat.</summary>
        private void AfterDeath()
        {
            if (Coop)
            {
                // The crew carries on: watch them until the shift ends.
                _spectating = true;
                _spectateSlot = -1;
                return;
            }
            if (_state.Settings.DeathEndsRun)
            {
                EndRunDeceased();
                return;
            }
            bool leftBehind = _oxygen.Death == DeathCause.LeftBehind || _shift.Over;
            Respawn();
            if (leftBehind) EndDay("Left behind", Memos.Pick(Memos.LeftBehind, _memoCounter++) + " You were collected the next morning. Invoice to follow.");
        }

        /// <summary>
        /// Tells the creatures what the diver is doing (noise, light), runs them, and
        /// handles being held, and the Leviathan's presence.
        /// </summary>
        private void UpdateCreatures(float dt, bool gameplay)
        {
            bool alive = !_oxygen.Dead;
            float noise = 0f;
            if (alive && !_diver.Surfaced)
            {
                bool moving = _input.Move.LengthSquared() > 0.01f;
                noise = 0.08f + (_diver.ScooterThrust ? 1f : _diver.Sprinting ? 0.8f : moving ? 0.3f : 0f) + _diver.CarriedKg / 100f;
            }
            _prey.Sync(_time, alive, noise, _torch.Power, _camera.Position, _torchDir);

            // Held by a strangler: interact is for struggling now.
            KelpStrangler holder = _creatures.HolderOf(_prey.Prey);
            _salvage.InteractBlocked = holder != null;
            if (holder != null && gameplay && _input.InteractPressed)
            {
                _oxygen.Scare(0.02f);
                if (IsClient)
                {
                    // The host's strangler decides when it lets go.
                    _w.Begin(Net.MsgType.ReqStruggle);
                    SendHost();
                }
                else
                {
                    holder.Struggle();
                    if (_prey.Prey.GrabbedBy == null) _state.ShowToast(Memos.BrokeFree);
                }
            }

            // The first minutes of a shift are quiet: nothing hunts (the host decides for the crew).
            bool calm = _shift.Elapsed < CreatureDirector.GraceSeconds;
            if (_wasCalm && !calm && alive) _state.ShowToast(Memos.GraceOver);
            _wasCalm = calm;
            _creatures.Calm = calm;
            if (Authority) _creatures.Update(dt, _time);
            else _creatures.UpdatePuppets(dt, _time);
            UpdateBestiary(dt, alive);

            // The Leviathan: the camera shakes and the pulse climbs as it passes.
            Leviathan levi = _creatures.NearestLeviathan(_diver.Position);
            float dist = levi != null && alive && !_diver.Surfaced ? levi.DistanceTo(_diver.Position) : 999f;
            float near = 1f - MathHelper.Clamp((dist - 8f) / 45f, 0f, 1f);
            _diver.Shake = MathHelper.Lerp(_diver.Shake, near, 1f - MathF.Exp(-2f * dt));
            if (near > 0f) _oxygen.Scare(near * 0.25f * dt);
            if (dist < 50f && !_warnedLeviathan) { _warnedLeviathan = true; _state.ShowToast(Memos.LeviathanNear, urgent: true); }
            if (dist > 80f) _warnedLeviathan = false;
            bool hunted = levi != null && levi.State == CreatureState.Chase && levi.Target == _prey.Prey;
            // A Glass Eel on your trail is hunting by ear too: the same warning, without the Leviathan memo.
            bool eel = false;
            if (alive)
                foreach (var c in _creatures.All)
                    if (c is GlassEel g && g.State == CreatureState.Chase && g.Target == _prey.Prey) { eel = true; break; }
            _state.Hunted = hunted || eel;
            if (hunted && !_warnedHunted) { _warnedHunted = true; _state.ShowToast(Memos.LeviathanHunting, urgent: true); }
            if (!hunted) _warnedHunted = false;
            _state.LeviathanNear = near;
        }

        protected override void Draw(GameTime gameTime)
        {
            SyncBackBuffer();
            _camera.Update(GraphicsDevice.Viewport.AspectRatio);
            bool diving = _state.Phase == GamePhase.Diving;
            _atmosphere.Compute(_env, _camera, _time, diving ? _viewTorchPower : 0f, _viewTorchDir);
            UpdateMateViews();
            SetMateTorches();
            int flare = _creatures.Distractions.BrightestFor(_camera.Position);
            _env.FlarePos = flare < 0 ? Vector4.Zero
                : new Vector4(_creatures.Distractions.Flares[flare].Position, _creatures.Distractions.Flares[flare].Intensity);
            var quality = QualityProfile.For(_state.Settings.Quality);
            _renderer.Draw(_world, _env, _camera, quality, _atmosphere.Visibility);

            _state.IsRunning = true;
            base.Draw(gameTime);
            double frameMs = Stopwatch.GetElapsedTime(_frameStart).TotalMilliseconds;
            _cpuAccumMs += frameMs;
            if (frameMs > _cpuPeakMs) _cpuPeakMs = frameMs;
        }

        /// <summary>Footsteps on deck, landing from a jump, the splash going in and the climb out.</summary>
        private void BoatSounds(bool wasClimbing)
        {
            if (_diver.OnBoat)
            {
                float stride = _diver.Sprinting ? 1.05f : 0.78f;
                if (_diver.StepDistance - _lastStep >= stride)
                {
                    _lastStep = _diver.StepDistance;
                    Sfx.Play(SfxId.Footstep, _diver.Sprinting ? 0.8f : 0.55f);
                }
            }
            else _lastStep = _diver.StepDistance;
            if (_diver.Landed && !_diver.Climbing) Sfx.Play(SfxId.Land, 0.8f);
            if (_diver.Splashed) Sfx.Play(SfxId.Splash, 1.2f);
            if (_diver.Climbing && !wasClimbing) Sfx.Play(SfxId.Climb, 0.9f);
        }

        private float _lastStep;

        private void Respawn()
        {
            _diver.SpawnOnBoat(Boat.DeckSpawn(_salvage.MySlot), SpawnYaw, _world.Boat);
            DiveGear gear = _salvage.Run.BuildGear();
            _oxygen.Reset(gear);
            _torch.Reset(gear.TorchBatterySeconds);
            _warnedLow = _warnedCritical = _warnedEmpty = _warnedPressure = _warnedBattery = false;
            _wasSurfaced = true;
            _lastVent = null;
            _deadFor = 0f;
            _deathHandled = false;
            _spectating = false;
            _spectateSlot = -1;
            _state.Spectating = false;
            _diveSeconds = 0f;
            _maxDepth = 0f;
            _state.Dead = false;
            _state.DeathCause = DeathCause.None;
            _state.SalvageLost = 0;
            if (_prey?.Prey.GrabbedBy is KelpStrangler holder) holder.Retract(12f);
            _diver.GrabAnchor = null;
            _warnedLeviathan = _warnedHunted = false;
        }

        /// <summary>The boat terminal is open: menu navigation and purchases.</summary>
        private void UpdateTerminal()
        {
            // The shop's items, tomorrow's courses, then clock out (end the day).
            int firstCourse = ShopCatalog.All.Length;
            int clockOut = firstCourse + Course.Count;
            int count = clockOut + 1;
            int before = _state.TerminalIndex;
            if (_input.MenuUp) _state.TerminalIndex = (_state.TerminalIndex + count - 1) % count;
            if (_input.MenuDown) _state.TerminalIndex = (_state.TerminalIndex + 1) % count;
            if (_state.TerminalIndex != before) _clockOutArmed = false;
            int buy = _state.PurchaseRequest;
            _state.PurchaseRequest = -1;
            if (_input.MenuSelect) buy = _state.TerminalIndex;
            if (buy == clockOut)
            {
                _state.TerminalIndex = buy;
                if (_clockOutArmed)
                {
                    _clockOutArmed = false;
                    if (IsClient)
                    {
                        // Anyone in the crew can call it a day: the host ends it for everyone.
                        _w.Begin(Net.MsgType.ReqClockOut);
                        SendHost();
                        _state.TerminalMessage = "Clocking the crew out…";
                    }
                    else
                    {
                        ClockOut(Coop ? _players[_mySlot].Name : null);
                        return;
                    }
                }
                else
                {
                    _clockOutArmed = true;
                    _state.TerminalMessage = Coop
                        ? "Clock out and end the shift for the whole crew? Select again to confirm."
                        : "Clock out and end today's shift? Select again to confirm.";
                }
            }
            else if (buy >= firstCourse && buy < clockOut)
            {
                _clockOutArmed = false;
                _state.TerminalIndex = buy;
                SetCourse(buy - firstCourse);
            }
            else if (buy >= 0)
            {
                _clockOutArmed = false;
                _state.TerminalIndex = buy;
                _state.TerminalMessage = _salvage.Buy(buy);
            }
            if (_input.MenuClose || _state.TerminalCloseRequested)
                _state.TerminalOpen = false;
            _state.TerminalCloseRequested = false;
        }

        private bool _clockOutArmed;

        /// <summary>Sets tomorrow's course (co-op crew members ask the host).</summary>
        private void SetCourse(int k)
        {
            if (k < 0 || k >= Course.Count) return;
            CourseOption to = Course.Options(_salvage.Run.SiteSeed)[k];
            if (IsClient)
            {
                _w.Begin(Net.MsgType.ReqCourse).U8((byte)k);
                SendHost();
                _salvage.Run.CourseChoice = k; // shown at once; the host's snapshot confirms it
                _state.TerminalMessage = $"Course set: {to.Name}, {to.Heading}.";
                return;
            }
            HostSetCourse(k, Coop ? _players[_mySlot].Name : null);
            _state.TerminalMessage = $"Course set: {to.Name}, {to.Heading}. The boat sails there tonight.";
        }

        private void HostSetCourse(int k, string who)
        {
            var run = _salvage.Run;
            if (k < 0 || k >= Course.Count || run.CourseChoice == k) return;
            run.CourseChoice = k;
            if (Coop)
            {
                CourseOption to = Course.Options(run.SiteSeed)[k];
                Announce($"{who ?? "The host"} set tomorrow's course: {to.Name}, to the {to.Heading}.");
            }
        }

        /// <summary>Ends the day early from the terminal (in co-op, <paramref name="by"/> is who asked).</summary>
        private void ClockOut(string by)
        {
            string at = FormatHour(_shift.Hour);
            string reason = by == null
                ? $"You clocked out at {at}. Early departures are noted, neutrally, in your file."
                : $"{by} clocked the crew out at {at}. Early departures are noted, neutrally, in everyone's file.";
            if (Coop) Announce($"{by} clocked the crew out.");
            EndDay("Clocked out", reason);
        }

        private static string FormatHour(float hour)
        {
            int minutes = (int)(hour * 60f);
            return $"{minutes / 60:00}:{minutes % 60:00}";
        }

        private void ApplyDebugRequests()
        {
            if (_pendingHour.HasValue)
            {
                _shift.SetHour(_pendingHour.Value);
                _pendingHour = null;
            }
            if (_pendingBoard.HasValue)
            {
                Vector3 at = _pendingBoard.Value;
                Boat.FloorAt(at.X, at.Z, at.Y, out float floor);
                _diver.SpawnOnBoat(new Vector3(at.X, floor, at.Z), _pendingYaw, _world.Boat);
                _pendingBoard = null;
            }
            if (_pendingLook.HasValue)
            {
                _diver.Yaw = MathHelper.ToRadians(_pendingLook.Value.X);
                _diver.Pitch = MathHelper.ToRadians(_pendingLook.Value.Y);
                _pendingLook = null;
            }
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
            if (_pendingQuota.HasValue)
            {
                var run = _salvage.Run;
                run.Credits += _pendingQuota.Value;
                run.TotalEarned += _pendingQuota.Value;
                run.Contract.Deposited += _pendingQuota.Value;
                _pendingQuota = null;
            }
            if (_pendingTool != null)
            {
                try
                {
                    WorldItem tool = _salvage.Items.CreateTool(ItemCatalog.Get(_pendingTool));
                    tool.Holder = _mySlot;
                    if (!_salvage.Inventory.TryAdd(tool)) { tool.State = ItemState.Deposited; tool.Holder = -1; }
                    _salvage.ItemsDirty = true;
                }
                catch (ArgumentException) { }
                _pendingTool = null;
            }
            if (_pendingGrab > 0)
            {
                foreach (WorldItem it in _salvage.Items.Items)
                {
                    if (_pendingGrab <= 0) break;
                    if (it.State != ItemState.InWorld || !it.Def.IsSalvage) continue;
                    if (_salvage.Net != null) { _salvage.Net.PickUp(it.Id); _pendingGrab--; continue; }
                    if (!_salvage.Inventory.TryAdd(it)) break;
                    it.State = ItemState.Carried;
                    it.Holder = _mySlot;
                    _pendingGrab--;
                }
                _pendingGrab = 0;
                _salvage.ItemsDirty = true;
            }
            if (_pendingUse) { _input.UsePressed = true; _pendingUse = false; }
            if (_pendingInteract) { _input.InteractPressed = true; _pendingInteract = false; }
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
                _salvage.Run.Deepest = MathF.Max(_salvage.Run.Deepest, depth);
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

        }

        /// <summary>
        /// Runs once when the diver dies, whatever killed them (air, pressure or a
        /// creature): drops what they carried and picks the Company's memo.
        /// </summary>
        private void HandleDeath()
        {
            if (!_oxygen.Dead || _deathHandled) return;
            _deathHandled = true;
            _deadFor = 0f;
            _torch.SetOn(false);
            _state.SalvageLost = _salvage.DropAll(_diver.Position);
            _state.TerminalOpen = false;
            if (IsClient)
            {
                // The host counts deaths and tells the crew.
                _w.Begin(Net.MsgType.ReqDied).U8((byte)_oxygen.Death);
                SendHost();
            }
            else
            {
                _salvage.Run.Deaths++;
                if (IsHost) Announce($"{MyName} {DeathVerb(_oxygen.Death)}.");
            }
            string[] memos = _oxygen.Death switch
            {
                DeathCause.Crushed => Memos.Crushed,
                DeathCause.Eaten => Memos.Eaten,
                DeathCause.LeftBehind => Memos.LeftBehind,
                _ => _prey.RecentlyAttacked(25f) ? Memos.DrownedAfterAttack : Memos.Drowned,
            };
            _state.DeathMemo = Memos.Pick(memos, _memoCounter++);
            _diver.GrabAnchor = null;
            _state.Toast = "";
        }

        /// <summary>
        /// The page sizes the canvas (its on-screen size times the quality's render scale), but
        /// the graphics device only hears about window resizes. Without this, lowering the render
        /// scale left the device drawing a full-size frame into a smaller canvas, so the player
        /// saw a magnified bottom-left corner of the view, out of line with the HUD markers.
        /// </summary>
        private void SyncBackBuffer()
        {
            int packed = BrowserInput.CanvasSize();
            int w = packed >> 16, h = packed & 0xFFFF;
            if (w <= 0 || h <= 0) return;
            var pp = GraphicsDevice.PresentationParameters;
            if (pp.BackBufferWidth != w || pp.BackBufferHeight != h)
            {
                _graphics.PreferredBackBufferWidth = w;
                _graphics.PreferredBackBufferHeight = h;
                _graphics.ApplyChanges();
            }
            var vp = GraphicsDevice.Viewport;
            if (vp.X != 0 || vp.Y != 0 || vp.Width != w || vp.Height != h)
                GraphicsDevice.Viewport = new Viewport(0, 0, w, h);
        }

        private void ApplyRenderScale(float scale)
        {
            if (_state.Settings.AutoResolution) scale *= _autoScale;
            scale = MathF.Round(scale * 20f) / 20f;
            _state.RenderScale = scale;
            if (scale == _appliedRenderScale) return;
            _appliedRenderScale = scale;
            BrowserInput.SetRenderScale(scale);
        }

        // Auto resolution: render a little smaller when the frame rate sags, recover when it's back.
        private float _autoScale = 1f;
        private int _slowWindows, _fastWindows;

        private void AdaptResolution(float fps)
        {
            bool busy = _state.IsRunning && _state.Phase == GamePhase.Diving && !_state.Paused;
            if (!_state.Settings.AutoResolution || !busy || BrowserInput.IsHidden())
            {
                _slowWindows = _fastWindows = 0;
                return;
            }
            if (fps < 50f) { _slowWindows++; _fastWindows = 0; }
            else if (fps >= 57f) { _fastWindows++; _slowWindows = 0; }
            else { _slowWindows = 0; _fastWindows = 0; }
            if (_slowWindows >= 3 && _autoScale > 0.55f)
            {
                _autoScale = MathF.Max(0.55f, _autoScale - 0.1f);
                _slowWindows = 0;
            }
            else if (_fastWindows >= 8 && _autoScale < 1f)
            {
                _autoScale = MathF.Min(1f, _autoScale + 0.05f);
                _fastWindows = 0;
            }
        }

        private void Publish(GameTime gameTime)
        {
            NetSend(MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.1f));
            _fpsFrames++;
            _fpsTimer += gameTime.ElapsedGameTime.TotalSeconds;
            if (_fpsTimer >= 0.5)
            {
                _state.Fps = (float)(_fpsFrames / _fpsTimer);
                AdaptResolution(_state.Fps);
                _state.CpuFrameMs = (float)(_cpuAccumMs / _fpsFrames);
                _state.CpuPeakMs = (float)_cpuPeakMs;
                _cpuAccumMs = 0;
                _cpuPeakMs = 0;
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
            _state.ZoneName = _diver.Surfaced ? "Surface" : WorldLayout.ZoneName(WorldLayout.ZoneAt(_diver.Position.X, _diver.Position.Z));
            _state.Speed = _diver.Speed;
            _state.Surfaced = _diver.Surfaced;
            _state.OnBoat = _diver.OnBoat;
            _state.DiverPosition = _diver.Position;
            _state.Sprinting = _diver.Sprinting;
            _state.TorchOn = _torch.On;
            _state.HasTorch = _oxygen.Gear.HasTorch;
            _state.Battery = _torch.Battery;
            _state.BatteryLow = _torch.Low;
            _state.DistanceToBoat = _world.Boat.DistanceTo(_diver.Position);
            if (_state.Phase == GamePhase.Diving) HudBridge.Compass(_state.Heading, _state.BoatBearing, _state.DistanceToBoat);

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
            _state.Day = _salvage.Run.Contract.Day;
            _state.DaysTotal = _salvage.Run.Contract.DaysTotal;
            _state.Hour = _shift.Hour;
            _state.ShiftSecondsLeft = _shift.SecondsLeft;
            _state.ShiftElapsed = _shift.Elapsed;
            _state.CreaturesDrawn = _renderer.CreaturesDrawn;
            PublishCreatures();
            PublishCrew();
            PublishBoatMarker(MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.1f));
            _audio.Update(MathF.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 0.1f), _camera, _creatures);
        }

        private float _rumbleHurtAt = -100f, _rumbleNext;
        private bool _rumbleGrabbed, _rumbleDead;

        /// <summary>Controller rumble / phone buzz: a jolt when you're hurt, a struggle while something holds
        /// you, a slow heartbeat while you hold your breath, and one long shudder when you die.</summary>
        private void Rumble()
        {
            Input.Haptics.Enabled = _state.Settings.Vibration;
            if (_state.Paused && !Coop) { _rumbleNext = _time; return; }
            if (_prey.LastHurtAt > _rumbleHurtAt + 0.05f && _time - _prey.LastHurtAt < 0.2f)
                Input.Haptics.Rumble(0.9f, 0.6f, 260);
            _rumbleHurtAt = _prey.LastHurtAt;

            bool dead = _oxygen.Dead;
            if (dead && !_rumbleDead) Input.Haptics.Rumble(1f, 1f, 700);
            _rumbleDead = dead;
            if (dead) { _rumbleGrabbed = false; return; }

            if (_state.Grabbed && !_rumbleGrabbed) { Input.Haptics.Rumble(1f, 0.4f, 380); _rumbleNext = _time + 0.6f; }
            _rumbleGrabbed = _state.Grabbed;
            if (_time < _rumbleNext) return;
            if (_state.Grabbed) { Input.Haptics.Rumble(0.45f, 0.25f, 120); _rumbleNext = _time + 0.45f; }
            else if (_state.OutOfAir) { Input.Haptics.Rumble(0.35f, 0f, 90); _rumbleNext = _time + 0.75f; }
        }

        private void PublishCreatures()
        {
            KelpStrangler holder = _creatures.HolderOf(_prey.Prey);
            _state.Grabbed = holder != null;
            _state.Grip = holder?.Grip ?? 0f;
            _state.HurtAt = _prey.LastHurtAt;
            _state.Swarmed = _time - _prey.LastDrainAt < 0.3f;
            Rumble();

            // Sonar contacts, projected onto the screen while the ping lasts.
            float age = _time - _creatures.PingTime;
            int n = 0;
            if (age < CreatureDirector.SonarShowSeconds && !_oxygen.Dead)
            {
                Matrix viewProj = _camera.View * _camera.Projection;
                for (int i = 0; i < _creatures.ContactCount && n < GameStateService.MaxSonar; i++)
                {
                    SonarContact c = _creatures.Contacts[i];
                    Vector4 clip = Vector4.Transform(new Vector4(c.Position, 1f), viewProj);
                    if (clip.W < 0.1f) continue;
                    float x = clip.X / clip.W, y = clip.Y / clip.W;
                    if (x < -1.05f || x > 1.05f || y < -1.05f || y > 1.05f) continue;
                    _state.SonarX[n] = (x * 0.5f + 0.5f) * 100f;
                    _state.SonarY[n] = (0.5f - y * 0.5f) * 100f;
                    _state.SonarKind[n] = (int)c.Kind;
                    _state.SonarDist[n] = (int)Vector3.Distance(c.Position, _diver.Position);
                    n++;
                }
            }
            _state.SonarCount = n;
            _state.SonarFade = age < CreatureDirector.SonarShowSeconds ? 1f - age / CreatureDirector.SonarShowSeconds : 0f;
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
            _state.BeltSlots = inv.BeltSlots;
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                WorldItem it = inv[i];
                _state.SlotName[i] = it == null ? null : it.Def.NameWithCount((int)(it.Charge + 0.001f));
                _state.SlotValue[i] = it?.Value ?? 0;
                _state.SlotKg[i] = it?.Def.WeightKg ?? 0f;
                _state.SlotIsTool[i] = it != null && !it.Def.IsSalvage;
                _state.SlotCharge[i] = it == null ? -1f : it.Def.Tool switch
                {
                    ToolKind.Scooter or ToolKind.Sonar => it.Charge,
                    ToolKind.Harpoon => it.Charge / it.Def.MaxCharge,
                    _ => -1f,
                };
                _state.SlotIsTarget[i] = it != null && it.Def == c.Target;
            }
            _state.ActiveSlot = inv.Active;
            _state.LoadKg = inv.TotalKg;
            _state.LoadFactor = _diver.LoadFactor;
            _state.Prompt = _salvage.Prompt;
            _state.TouchAction = _state.Grabbed ? "KICK" : _salvage.TargetKind switch
            {
                InteractKind.PickUp or InteractKind.BasketTake => "TAKE",
                InteractKind.Terminal => "OPEN",
                InteractKind.Helm => "STEER",
                InteractKind.Deposit => "HAND IN",
                InteractKind.BasketLoad => "LOAD",
                InteractKind.BasketSend => "SEND",
                _ => "",
            };
            _input.SetTouchContext(_state.HasTorch, _state.TouchAction);
            _state.ScooterRunning = _diver.ScooterThrust;
            _state.UseHint = inv.ActiveItem?.Def.Tool switch
            {
                ToolKind.Canister => "+45 s air",
                ToolKind.Scooter => "hold to ride",
                ToolKind.Basket => "set it down here",
                ToolKind.Flare => "throw a flare",
                ToolKind.NoiseMaker => "throw it (far away)",
                ToolKind.Harpoon => "fire",
                ToolKind.Sonar => "ping",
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

            if (_coursesFor != run.SiteSeed || _state.Courses.Length == 0)
            {
                _coursesFor = run.SiteSeed;
                _state.Courses = Course.Options(run.SiteSeed);
            }
            _state.CourseChoice = run.CourseChoice;

            if (_state.TerminalOpen)
            {
                if (_state.ShopStatus.Length != ShopCatalog.All.Length)
                    _state.ShopStatus = new string[ShopCatalog.All.Length];
                for (int i = 0; i < ShopCatalog.All.Length; i++)
                    _state.ShopStatus[i] = run.CannotBuy(i, inv.HasRoomForTool);
            }
        }

        private int _coursesFor;

        private static float WrapDegrees(float a)
        {
            a %= 360f;
            if (a > 180f) a -= 360f;
            if (a < -180f) a += 360f;
            return a;
        }
    }
}
