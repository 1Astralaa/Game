using System;
using Microsoft.JSInterop;
using Microsoft.Xna.Platform;
using Microsoft.Xna.Platform.Graphics;
using Microsoft.Xna.Platform.Input;
using DeepContract.Game;
using DeepContract.Game.Core;

namespace DeepContract.Pages
{
    /// <summary>
    /// Hosts the KNI game. JavaScript drives the loop with requestAnimationFrame
    /// and calls <see cref="TickDotNet"/> once per browser frame.
    /// </summary>
    public partial class Index : IDisposable
    {
        private DeepContractGame _game;
        private DotNetObjectReference<Index> _selfRef;
        private int _ticksBeforeStart = 2;

        protected override void OnInitialized()
        {
            var store = new LocalStore(JsRuntime);
            GameState.Store = store;
            GameState.Settings = store.LoadSettings();
            GameState.SaveSettings = () => store.SaveSettings(GameState.Settings);
        }

        protected override void OnAfterRender(bool firstRender)
        {
            base.OnAfterRender(firstRender);
            if (firstRender)
            {
                _selfRef = DotNetObjectReference.Create(this);
                JsRuntime.InvokeVoidAsync("initRenderJS", _selfRef);
            }
        }

        [JSInvokable]
        public void TickDotNet()
        {
            if (_game == null)
            {
                // Let the browser paint the "Charting the seabed…" message first,
                // because world generation blocks the thread for a moment.
                if (_ticksBeforeStart-- > 0) return;

                // Register KNI's Blazor platform explicitly instead of letting it find
                // these by reflection, which is fragile once the build is trimmed.
                GameFactory.RegisterGameFactory(new ConcreteGameFactory());
                InputFactory.RegisterInputFactory(new ConcreteInputFactory());
                GraphicsFactory.RegisterGraphicsFactory(new ConcreteGraphicsFactory());

                _game = new DeepContractGame(GameState);
                _game.Run();
            }
            long before = GC.GetAllocatedBytesForCurrentThread();
            _game.Tick();
            _tickBytes += GC.GetAllocatedBytesForCurrentThread() - before;
            _ticks++;
        }

        private static long _tickBytes, _ticks;

        /// <summary>
        /// Testing aid: memory allocated inside the game loop since the last call, per frame.
        /// <c>DotNet.invokeMethod('DeepContract', 'DebugAlloc')</c>
        /// </summary>
        [JSInvokable]
        public static string DebugAlloc()
        {
            string r = $"frames={_ticks} bytes={_tickBytes} perFrame={(_ticks > 0 ? _tickBytes / _ticks : 0)}";
            _tickBytes = 0; _ticks = 0;
            return r;
        }

        /// <summary>
        /// Testing aid, callable from the browser console:
        /// <c>DotNet.invokeMethod('DeepContract', 'DebugTeleport', x, y, z, yawDeg, pitchDeg, torchOn)</c>
        /// </summary>
        [JSInvokable]
        public static void DebugTeleport(float x, float y, float z, float yawDegrees, float pitchDegrees, bool torch)
        {
            DeepContractGame.RequestTeleport(new Microsoft.Xna.Framework.Vector3(x, y, z), yawDegrees, pitchDegrees, torch);
        }

        /// <summary>
        /// Testing aid: sets the air tank to this many seconds.
        /// <c>DotNet.invokeMethod('DeepContract', 'DebugOxygen', 5)</c>
        /// </summary>
        [JSInvokable]
        public static void DebugOxygen(float seconds) => DeepContractGame.RequestOxygen(seconds);

        /// <summary>
        /// Testing aid: lists the air vents as "x,y,z,lure" lines.
        /// <c>DotNet.invokeMethod('DeepContract', 'DebugVents')</c>
        /// </summary>
        [JSInvokable]
        public static string DebugVents() => DeepContractGame.DescribeVents();

        /// <summary>Testing aid: lists the wrecks. <c>DotNet.invokeMethod('DeepContract', 'DebugWrecks')</c></summary>
        [JSInvokable]
        public static string DebugWrecks() => DeepContractGame.DescribeWrecks();

        /// <summary>Testing aid: lists items on the seabed. <c>DotNet.invokeMethod('DeepContract', 'DebugItems')</c></summary>
        [JSInvokable]
        public static string DebugItems() => DeepContractGame.DescribeItems();

        /// <summary>Testing aid: adds credits. <c>DotNet.invokeMethod('DeepContract', 'DebugCredits', 1000)</c></summary>
        [JSInvokable]
        public static void DebugCredits(int amount) => DeepContractGame.RequestCredits(amount);

        /// <summary>Testing aid: lists creatures. <c>DotNet.invokeMethod('DeepContract', 'DebugCreatures')</c></summary>
        [JSInvokable]
        public static string DebugCreatures() => DeepContractGame.DescribeCreatures();

        /// <summary>Testing aid: gives the run a shop upgrade (e.g. 'belt').</summary>
        [JSInvokable]
        public static void DebugOwn(string id) => DeepContractGame.RequestOwn(id);

        /// <summary>Testing aid: moves creature number <c>index</c> (and its home) to a point.</summary>
        [JSInvokable]
        public static void DebugMoveCreature(int index, float x, float y, float z)
            => DeepContractGame.MoveCreature(index, new Microsoft.Xna.Framework.Vector3(x, y, z));

        /// <summary>Testing aid: puts a tool in your hands. <c>DotNet.invokeMethod('DeepContract', 'DebugTool', 'harpoon')</c></summary>
        [JSInvokable]
        public static void DebugTool(string id) => DeepContractGame.RequestTool(id);

        [JSInvokable]
        public static void DebugGrabSalvage(int count) => DeepContractGame.RequestGrabSalvage(count);

        /// <summary>Testing aid: presses Use once. <c>DotNet.invokeMethod('DeepContract', 'DebugUse')</c></summary>
        [JSInvokable]
        public static void DebugUse() => DeepContractGame.RequestUse();

        /// <summary>Testing aid: presses interact once. <c>DotNet.invokeMethod('DeepContract', 'DebugInteract')</c></summary>
        [JSInvokable]
        public static void DebugInteract() => DeepContractGame.RequestInteract();

        /// <summary>Testing aid: sets the shift clock. <c>DotNet.invokeMethod('DeepContract', 'DebugTime', 17.9)</c></summary>
        [JSInvokable]
        public static void DebugTime(float hour) => DeepContractGame.RequestHour(hour);

        /// <summary>Testing aid: stands the diver on the boat at (x, z) in boat space. <c>DotNet.invokeMethod('DeepContract', 'DebugBoard', -12, 0, -90)</c></summary>
        [JSInvokable]
        public static void DebugBoard(float x, float z, float yawDegrees) => DeepContractGame.RequestBoard(x, z, yawDegrees);

        /// <summary>Testing aid: stand in the crew room below deck. <c>DotNet.invokeMethod('DeepContract', 'DebugBoardBelow', 0, 0, 90)</c></summary>
        [JSInvokable]
        public static void DebugBoardBelow(float x, float z, float yawDegrees) => DeepContractGame.RequestBoard(x, z, yawDegrees, below: true);

        /// <summary>Testing aid: look this way (degrees), wherever you are.</summary>
        [JSInvokable]
        public static void DebugLook(float yawDegrees, float pitchDegrees) => DeepContractGame.RequestLook(yawDegrees, pitchDegrees);

        /// <summary>Testing aid: phase, day, clock and money. <c>DotNet.invokeMethod('DeepContract', 'DebugRun')</c></summary>
        [JSInvokable]
        public static string DebugRun() => DeepContractGame.DescribeRun();

        /// <summary>Testing aid for automated browsers: don't pause when the mouse isn't locked.</summary>
        [JSInvokable]
        public static void DebugNoPause(bool on) => DeepContractGame.NoAutoPause = on;

        /// <summary>Testing aid: sends a UI command ("new-run", "continue", "day-continue", ...).</summary>
        [JSInvokable]
        public static void DebugCommand(string command) => DeepContractGame.RequestCommand(command);

        /// <summary>Testing aid: counts this much money towards the quota (as if salvage were handed in).</summary>
        [JSInvokable]
        public static void DebugQuota(int amount) => DeepContractGame.RequestQuota(amount);

        /// <summary>Testing aid: co-op role, slot and crew. <c>DotNet.invokeMethod('DeepContract', 'DebugCrew')</c></summary>
        [JSInvokable]
        public static string DebugCrew() => DeepContractGame.DescribeCrew();

        public void Dispose()
        {
            _selfRef?.Dispose();
        }
    }
}
