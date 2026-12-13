using System;
using Microsoft.AspNetCore.Components;
using DeepContract.Game.Core;

namespace DeepContract.UI
{
    public enum NavKey { Up, Down, Left, Right, Select, Back }

    /// <summary>
    /// Base for menus driven by keyboard / controller as well as the mouse. The game
    /// counts navigation presses in <see cref="GameStateService"/>; this polls them
    /// (20 times a second) and hands new ones to <see cref="OnNav"/> while the menu is
    /// visible. Rows are plain clickable elements rather than buttons, so a focused
    /// button can't also fire on Enter.
    /// </summary>
    public abstract class MenuBase : ComponentBase, IDisposable
    {
        [Inject] protected GameStateService GameState { get; set; }

        private System.Threading.Timer _timer;
        private int _up, _down, _left, _right, _select, _back;
        private bool _wasVisible;

        /// <summary>Whether this menu is on screen (and takes navigation).</summary>
        protected abstract bool Visible { get; }

        protected abstract void OnNav(NavKey key);

        protected override void OnInitialized()
        {
            Snapshot();
            _timer = new System.Threading.Timer(_ => InvokeAsync(Tick), null, 50, 50);
        }

        private void Tick()
        {
            bool visible = Visible;
            if (visible && _wasVisible)
            {
                var s = GameState;
                for (; _up < s.NavUp; _up++) OnNav(NavKey.Up);
                for (; _down < s.NavDown; _down++) OnNav(NavKey.Down);
                for (; _left < s.NavLeft; _left++) OnNav(NavKey.Left);
                for (; _right < s.NavRight; _right++) OnNav(NavKey.Right);
                // Back before select, and at most one of each per tick, so one press can't chain screens.
                if (_back < s.NavBack) OnNav(NavKey.Back);
                else if (_select < s.NavSelect) OnNav(NavKey.Select);
            }
            Snapshot();
            if (visible || _wasVisible) StateHasChanged();
            _wasVisible = visible;
        }

        private void Snapshot()
        {
            var s = GameState;
            _up = s.NavUp; _down = s.NavDown; _left = s.NavLeft; _right = s.NavRight;
            _select = s.NavSelect; _back = s.NavBack;
        }

        protected static int Wrap(int i, int count) => count <= 0 ? 0 : ((i % count) + count) % count;

        public virtual void Dispose() => _timer?.Dispose();
    }
}
