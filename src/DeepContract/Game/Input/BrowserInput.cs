using System.Runtime.InteropServices.JavaScript;

namespace DeepContract.Game.Input
{
    /// <summary>
    /// Fast calls into <c>wwwroot/js/input-bridge.js</c>. [JSImport] passes plain numbers
    /// and booleans without JSON, so polling these every frame costs almost nothing.
    /// </summary>
    internal static partial class BrowserInput
    {
        [JSImport("globalThis.dcInput.takeMouseDX")]
        internal static partial double TakeMouseDX();

        [JSImport("globalThis.dcInput.takeMouseDY")]
        internal static partial double TakeMouseDY();

        [JSImport("globalThis.dcInput.isPointerLocked")]
        internal static partial bool IsPointerLocked();

        [JSImport("globalThis.dcInput.setWantPointerLock")]
        internal static partial void SetWantPointerLock(bool want);

        [JSImport("globalThis.dcInput.requestLock")]
        internal static partial void RequestLock();

        [JSImport("globalThis.dcInput.takeTouched")]
        internal static partial bool TakeTouched();

        [JSImport("globalThis.dcInput.takeMouseActivity")]
        internal static partial bool TakeMouseActivity();

        [JSImport("globalThis.dcInput.isHidden")]
        internal static partial bool IsHidden();

        [JSImport("globalThis.dcInput.setRenderScale")]
        internal static partial void SetRenderScale(double scale);

        /// <summary>The canvas's drawing-buffer size, packed as width * 65536 + height.</summary>
        [JSImport("globalThis.dcInput.canvasSize")]
        internal static partial int CanvasSize();
    }
}
