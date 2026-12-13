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

        [JSImport("globalThis.dcTouch.setActive")]
        internal static partial void SetActive(bool active);
    }
}
