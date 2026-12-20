using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using DeepContract.Game.Core;

namespace DeepContract.Game.Input
{
    /// <summary>
    /// Turns raw keyboard/mouse/gamepad state into game actions, and works out which
    /// device the player is actually using (whichever was touched last), so prompts and
    /// tuning follow them if they swap mid-game.
    ///
    /// Keyboard &amp; mouse: WASD swim, mouse look (Pointer Lock), Space up, C down,
    /// Shift sprint, F torch, E interact, Q drop, left click use, 1-4 slots (or the
    /// mouse wheel), F2 cycle graphics quality.
    /// Controller: left stick swim, right stick look, A up, B down, LT or L3 sprint,
    /// Y torch, X interact, RB drop, RT use, D-pad left/right slots, Back cycles quality.
    /// </summary>
    public sealed class InputManager
    {
        // Sticks are read raw (no engine dead zone) and get one round dead zone here, so small
        // movements register and diagonals stay smooth.
        private const float StickDeadzone = 0.12f;
        private const float StickOuter = 0.95f;
        private const float MouseRadiansPerPixel = 0.0022f;
        /// <summary>Turning speed at full tilt, radians per second (about 170°/s), before the turn boost.</summary>
        private const float StickLookSpeed = 3.0f;
        /// <summary>Up/down turns a little slower than left/right, so you don't overshoot.</summary>
        private const float StickPitchScale = 0.7f;
        /// <summary>Held at full tilt, turning speeds up by this much (for quick about-turns).</summary>
        private const float TurnBoost = 0.65f;
        private const float TurnBoostDelay = 0.2f, TurnBoostRamp = 0.3f;
        /// <summary>Time constant for easing the stick look, seconds: smooths jitter without feeling laggy.</summary>
        private const float StickLookSmoothing = 0.045f;
        private Vector2 _stickLook;
        private float _edgeTime;

        private static readonly Buttons[] AnyButtons =
        {
            Buttons.A, Buttons.B, Buttons.X, Buttons.Y, Buttons.Start, Buttons.Back,
            Buttons.LeftShoulder, Buttons.RightShoulder, Buttons.LeftStick, Buttons.RightStick,
            Buttons.DPadUp, Buttons.DPadDown, Buttons.DPadLeft, Buttons.DPadRight,
        };

        private KeyboardState _kb, _prevKb;
        private GamePadState _pad, _prevPad;
        private bool _rightDown;
        private bool _mouseDown, _prevMouseDown;
        private int _wheel, _prevWheel;
        private long _upRepeatAt, _downRepeatAt;
        private float _prevStickY, _prevStickX;

        // Touch: what the on-screen controls report (see touch-controls.js).
        private const float TouchRadiansPerPixel = 0.0050f;
        private const float TouchStickDeadzone = 0.1f;
        private const int TouchUp = 1, TouchDown = 2, TouchUse = 4, TouchInteract = 8, TouchDrop = 16, TouchTorch = 32, TouchMap = 64, TouchPause = 128, TouchSprint = 256, TouchScan = 512;
        private readonly double[] _touch = new double[6];
        private bool _touchSeen, _touchShown;

        public InputDevice ActiveDevice { get; private set; } = InputDevice.Unknown;
        public bool PointerLocked { get; private set; }

        /// <summary>Swim intent: X strafe (right +), Y vertical (up +), Z forward (+). Each in -1..1.</summary>
        public Vector3 Move;
        /// <summary>Look change this frame in radians: X yaw (right +), Y pitch (up +).</summary>
        public Vector2 Look;
        public bool Sprint;
        public bool TorchPressed;
        public bool InteractPressed;
        public bool DropPressed;
        public bool QualityCyclePressed;
        /// <summary>Open / close the map (M, D-pad up), and zoom it (Z, D-pad down).</summary>
        public bool MapPressed, MapZoomPressed;
        /// <summary>Enter / E / Space or A / Start: confirms menus (works even when gameplay is paused).</summary>
        public bool ConfirmPressed;
        /// <summary>Use the item in your hands: left mouse button (while the pointer is locked) or RT.</summary>
        public bool UsePressed;
        public bool UseHeld;
        /// <summary>Hold to scan what's in the middle of the view: R or the right mouse button, LB, or SCAN on touch.</summary>
        public bool ScanHeld;

        // Menu navigation (read even while gameplay is paused).
        public bool MenuUp;
        public bool MenuDown;
        public bool MenuLeft;
        public bool MenuRight;
        /// <summary>Start on a controller: pause / unpause. (Keyboard players pause by pressing Esc, which frees the mouse.)</summary>
        public bool PausePressed;
        /// <summary>Enter / Space / A.</summary>
        public bool MenuSelect;
        /// <summary>Esc / E / Q / Tab, or B / Back.</summary>
        public bool MenuClose;
        /// <summary>Inventory slot chosen this frame (0-3), or -1.</summary>
        public int SlotPressed;
        /// <summary>-1/+1 when cycling slots with the D-pad, else 0.</summary>
        public int SlotCycle;

        /// <summary>Shows the on-screen controls while a touch player is swimming.</summary>
        public void ShowTouchControls(bool show)
        {
            show &= ActiveDevice == InputDevice.Touch;
            if (show == _touchShown) return;
            _touchShown = show;
            TouchBridge.SetActive(show);
        }

        private bool _ctxTorch;
        private string _ctxAction;

        /// <summary>Keeps the on-screen buttons in step with the game (only calls into the page when something changed).</summary>
        public void SetTouchContext(bool torch, string action)
        {
            if (!_touchSeen || (torch == _ctxTorch && action == _ctxAction)) return;
            _ctxTorch = torch;
            _ctxAction = action;
            TouchBridge.SetContext(torch, action);
        }

        public void SetInitialDevice(InputDevice device)
        {
            if (ActiveDevice == InputDevice.Unknown) ActiveDevice = device;
        }

        /// <param name="gameplayActive">False while a menu/modal is open: input is read but not acted on.</param>
        public void Update(float dt, Settings settings, bool gameplayActive, bool? wantPointer = null)
        {
            _prevKb = _kb;
            _prevPad = _pad;
            _kb = Keyboard.GetState();
            _pad = GamePad.GetState(PlayerIndex.One, GamePadDeadZone.None);
            _prevMouseDown = _mouseDown;
            MouseState mouse = Mouse.GetState();
            _mouseDown = mouse.LeftButton == ButtonState.Pressed;
            _rightDown = mouse.RightButton == ButtonState.Pressed;
            _prevWheel = _wheel;
            _wheel = mouse.ScrollWheelValue;
            float mdx = (float)BrowserInput.TakeMouseDX();
            float mdy = (float)BrowserInput.TakeMouseDY();
            bool mouseActive = BrowserInput.TakeMouseActivity();
            bool touched = BrowserInput.TakeTouched();
            PointerLocked = BrowserInput.IsPointerLocked();

            DetectDevice(mouseActive || mdx != 0f || mdy != 0f, touched);
            if (touched) _touchSeen = true;
            if (_touchSeen) TouchBridge.Read(_touch);
            else Array.Clear(_touch);
            int touchHeld = (int)_touch[4], touchPressed = (int)_touch[5];

            // Only ask for pointer lock while actually playing with a mouse.
            // (In co-op the world doesn't freeze while the pointer is free, so the caller says separately
            // whether it wants the mouse: asking only while unpaused makes the lock flicker on and off.)
            BrowserInput.SetWantPointerLock((wantPointer ?? gameplayActive) && ActiveDevice == InputDevice.KeyboardMouse);

            Move = Vector3.Zero;
            Look = Vector2.Zero;
            Sprint = TorchPressed = InteractPressed = DropPressed = QualityCyclePressed = MapPressed = MapZoomPressed = false;
            SlotPressed = -1;
            SlotCycle = 0;
            ConfirmPressed = Pressed(Keys.Enter) || Pressed(Keys.E) || Pressed(Keys.Space)
                || (_pad.IsConnected && (PadPressed(Buttons.A) || PadPressed(Buttons.Start)));
            ReadMenu();
            PausePressed |= (touchPressed & TouchPause) != 0;
            UsePressed = UseHeld = ScanHeld = false;
            if (!gameplayActive) { _stickLook = Vector2.Zero; _edgeTime = 0f; return; }

            // Mouse use only counts while the pointer is locked, so the click that locks it doesn't fire.
            if (PointerLocked)
            {
                UseHeld |= _mouseDown;
                UsePressed |= _mouseDown && !_prevMouseDown;
                ScanHeld |= _rightDown;
            }
            if (_pad.IsConnected)
            {
                UseHeld |= _pad.Triggers.Right > 0.4f;
                UsePressed |= _pad.Triggers.Right > 0.4f && _prevPad.Triggers.Right <= 0.4f;
            }

            float invert = settings.InvertY ? -1f : 1f;

            // --- Keyboard & mouse ---
            if (Down(Keys.W)) Move.Z += 1f;
            if (Down(Keys.S)) Move.Z -= 1f;
            if (Down(Keys.D)) Move.X += 1f;
            if (Down(Keys.A)) Move.X -= 1f;
            if (Down(Keys.Space)) Move.Y += 1f;
            if (Down(Keys.C)) Move.Y -= 1f;
            Sprint |= Down(Keys.LeftShift) || Down(Keys.RightShift);
            TorchPressed |= Pressed(Keys.F);
            InteractPressed |= Pressed(Keys.E);
            DropPressed |= Pressed(Keys.Q);
            ScanHeld |= Down(Keys.R);
            QualityCyclePressed |= Pressed(Keys.F2);
            MapPressed |= Pressed(Keys.M);
            MapZoomPressed |= Pressed(Keys.Z);
            if (Pressed(Keys.D1)) SlotPressed = 0;
            if (Pressed(Keys.D2)) SlotPressed = 1;
            if (Pressed(Keys.D3)) SlotPressed = 2;
            if (Pressed(Keys.D4)) SlotPressed = 3;
            if (Pressed(Keys.D5)) SlotPressed = 4;
            if (Pressed(Keys.D6)) SlotPressed = 5;
            if (PointerLocked && _wheel != _prevWheel) SlotCycle = _wheel > _prevWheel ? -1 : 1;
            if (PointerLocked)
            {
                float k = MouseRadiansPerPixel * settings.MouseSensitivity;
                Look.X += mdx * k;
                Look.Y -= mdy * k * invert;
            }

            // --- Gamepad ---
            if (_pad.IsConnected)
            {
                Vector2 ls = Deadzone(_pad.ThumbSticks.Left);
                Vector2 rs = Deadzone(_pad.ThumbSticks.Right);
                Move.X += ls.X;
                Move.Z += ls.Y;
                if (PadDown(Buttons.A)) Move.Y += 1f;
                if (PadDown(Buttons.B)) Move.Y -= 1f;
                Sprint |= _pad.Triggers.Left > 0.4f || PadDown(Buttons.LeftStick);
                TorchPressed |= PadPressed(Buttons.Y);
                InteractPressed |= PadPressed(Buttons.X);
                DropPressed |= PadPressed(Buttons.RightShoulder);
                ScanHeld |= PadDown(Buttons.LeftShoulder);
                QualityCyclePressed |= PadPressed(Buttons.Back);
                MapPressed |= PadPressed(Buttons.DPadUp);
                MapZoomPressed |= PadPressed(Buttons.DPadDown);
                if (PadPressed(Buttons.DPadLeft)) SlotCycle = -1;
                if (PadPressed(Buttons.DPadRight)) SlotCycle = 1;

                // Response curve on the stick's tilt (not each axis, so diagonals stay round):
                // fine aiming near the centre, fast at full tilt, and faster still if you hold it there.
                float tilt = rs.Length();
                Vector2 target = Vector2.Zero;
                if (tilt > 0f)
                {
                    _edgeTime = tilt > 0.9f ? _edgeTime + dt : 0f;
                    float boost = 1f + TurnBoost * MathHelper.Clamp((_edgeTime - TurnBoostDelay) / TurnBoostRamp, 0f, 1f);
                    Vector2 dir = rs / tilt;
                    float speed = StickLookSpeed * settings.GamepadSensitivity * Curve(tilt);
                    target = new Vector2(dir.X * speed * boost, dir.Y * speed * StickPitchScale * invert);
                }
                else _edgeTime = 0f;
                _stickLook += (target - _stickLook) * (1f - MathF.Exp(-dt / StickLookSmoothing));
                if (target == Vector2.Zero && _stickLook.LengthSquared() < 1e-4f) _stickLook = Vector2.Zero;
                Look += _stickLook * dt;
            }

            // --- Touch ---
            if (_touchSeen)
            {
                Vector2 ts = new Vector2((float)_touch[0], (float)_touch[1]);
                float tl = ts.Length();
                if (tl > TouchStickDeadzone) ts *= MathF.Min(1f, (tl - TouchStickDeadzone) / (1f - TouchStickDeadzone)) / tl;
                else ts = Vector2.Zero;
                Move.X += ts.X;
                Move.Z += ts.Y;
                MapPressed |= (touchPressed & TouchMap) != 0;
                if ((touchHeld & TouchUp) != 0) Move.Y += 1f;
                if ((touchHeld & TouchDown) != 0) Move.Y -= 1f;
                Sprint |= (touchHeld & TouchSprint) != 0;
                UseHeld |= (touchHeld & TouchUse) != 0;
                UsePressed |= (touchPressed & TouchUse) != 0;
                InteractPressed |= (touchPressed & TouchInteract) != 0;
                DropPressed |= (touchPressed & TouchDrop) != 0;
                ScanHeld |= (touchHeld & TouchScan) != 0;
                TorchPressed |= (touchPressed & TouchTorch) != 0;
                float k = TouchRadiansPerPixel * settings.TouchSensitivity;
                Look.X += (float)_touch[2] * k;
                Look.Y -= (float)_touch[3] * k * invert;
            }

            Move.X = MathHelper.Clamp(Move.X, -1f, 1f);
            Move.Y = MathHelper.Clamp(Move.Y, -1f, 1f);
            Move.Z = MathHelper.Clamp(Move.Z, -1f, 1f);
        }

        private void ReadMenu()
        {
            float stickY = _pad.IsConnected ? _pad.ThumbSticks.Left.Y : 0f;
            float stickX = _pad.IsConnected ? _pad.ThumbSticks.Left.X : 0f;
            MenuLeft = Pressed(Keys.Left) || Pressed(Keys.A) || PadPressed(Buttons.DPadLeft) || (stickX < -0.6f && _prevStickX >= -0.6f);
            MenuRight = Pressed(Keys.Right) || Pressed(Keys.D) || PadPressed(Buttons.DPadRight) || (stickX > 0.6f && _prevStickX <= 0.6f);
            PausePressed = PadPressed(Buttons.Start);
            _prevStickX = stickX;
            MenuUp = Pressed(Keys.Up) || Pressed(Keys.W) || PadPressed(Buttons.DPadUp) || (stickY > 0.6f && _prevStickY <= 0.6f);
            MenuDown = Pressed(Keys.Down) || Pressed(Keys.S) || PadPressed(Buttons.DPadDown) || (stickY < -0.6f && _prevStickY >= -0.6f);
            // Holding up or down repeats, like a text cursor: a short pause, then quickly.
            long now = System.Environment.TickCount64;
            bool upHeld = Down(Keys.Up) || Down(Keys.W) || _pad.IsButtonDown(Buttons.DPadUp) || stickY > 0.6f;
            bool downHeld = Down(Keys.Down) || Down(Keys.S) || _pad.IsButtonDown(Buttons.DPadDown) || stickY < -0.6f;
            if (MenuUp) _upRepeatAt = now + 380;
            else if (upHeld && now >= _upRepeatAt) { MenuUp = true; _upRepeatAt = now + 85; }
            if (MenuDown) _downRepeatAt = now + 380;
            else if (downHeld && now >= _downRepeatAt) { MenuDown = true; _downRepeatAt = now + 85; }
            MenuSelect = Pressed(Keys.Enter) || Pressed(Keys.Space) || PadPressed(Buttons.A);
            MenuClose = Pressed(Keys.Escape) || Pressed(Keys.E) || Pressed(Keys.Q) || Pressed(Keys.Tab)
                || PadPressed(Buttons.B) || PadPressed(Buttons.Back) || PadPressed(Buttons.X);
            _prevStickY = stickY;
        }

        private void DetectDevice(bool mouseUsed, bool touched)
        {
            if (touched)
            {
                ActiveDevice = InputDevice.Touch;
                return;
            }
            if (_kb.GetPressedKeyCount() > 0 || mouseUsed)
                ActiveDevice = InputDevice.KeyboardMouse;
            if (_pad.IsConnected && PadAnyInput())
                ActiveDevice = InputDevice.Gamepad;
        }

        private bool PadAnyInput()
        {
            if (_pad.ThumbSticks.Left.LengthSquared() > 0.25f * 0.25f) return true;
            if (_pad.ThumbSticks.Right.LengthSquared() > 0.25f * 0.25f) return true;
            if (_pad.Triggers.Left > 0.3f || _pad.Triggers.Right > 0.3f) return true;
            for (int i = 0; i < AnyButtons.Length; i++)
                if (_pad.IsButtonDown(AnyButtons[i])) return true;
            return false;
        }

        private bool Down(Keys k) => _kb.IsKeyDown(k);
        private bool Pressed(Keys k) => _kb.IsKeyDown(k) && !_prevKb.IsKeyDown(k);
        private bool PadDown(Buttons b) => _pad.IsButtonDown(b);
        private bool PadPressed(Buttons b) => _pad.IsButtonDown(b) && !_prevPad.IsButtonDown(b);

        private static Vector2 Deadzone(Vector2 v)
        {
            float len = v.Length();
            if (len < StickDeadzone) return Vector2.Zero;
            // Rescale so movement starts smoothly at the deadzone edge.
            return v / len * MathHelper.Clamp((len - StickDeadzone) / (StickOuter - StickDeadzone), 0f, 1f);
        }

        /// <summary>Tilt 0..1 to turning speed 0..1: a mix of linear (so half tilt still turns at a useful
        /// speed) and squared (so the first part of the throw is fine aim).</summary>
        private static float Curve(float t) => 0.35f * t + 0.65f * t * t;
    }
}
