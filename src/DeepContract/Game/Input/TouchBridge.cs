using System;
using System.Runtime.InteropServices.JavaScript;

namespace DeepContract.Game.Input
{
    /// <summary>Calls into <c>wwwroot/js/touch-controls.js</c> (the on-screen stick and buttons).</summary>
    internal static partial class TouchBridge
    {
        /// <summary>Fills [moveX, moveForward, lookDX px, lookDY px, held mask, pressed mask].</summary>
        [JSImport("globalThis.dcTouch.read")]
        internal static partial void Read([JSMarshalAs<JSType.MemoryView>] Span<double> values);

        /// <summary>Shows the torch button once you own a torch, and labels the action button
        /// with what it would do ("" = nothing to do: the button dims).</summary>
        [JSImport("globalThis.dcTouch.setContext")]
        internal static partial void SetContext(bool torch, string action);

        [JSImport("globalThis.dcTouch.setActive")]
        internal static partial void SetActive(bool active);
    }
}
