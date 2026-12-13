using System;
using Microsoft.JSInterop;
using Microsoft.Xna.Platform;
using Microsoft.Xna.Platform.Graphics;
using Microsoft.Xna.Platform.Input;
using DeepContract.Game;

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
                // Register KNI's Blazor platform explicitly instead of letting it find
                // these by reflection, which is fragile once the build is trimmed.
                GameFactory.RegisterGameFactory(new ConcreteGameFactory());
                InputFactory.RegisterInputFactory(new ConcreteInputFactory());
                GraphicsFactory.RegisterGraphicsFactory(new ConcreteGraphicsFactory());

                _game = new DeepContractGame(GameState);
                _game.Run();
            }
            _game.Tick();
        }

        public void Dispose()
        {
            _selfRef?.Dispose();
        }
    }
}
