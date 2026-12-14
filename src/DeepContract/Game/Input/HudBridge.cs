using System.Runtime.InteropServices.JavaScript;

namespace DeepContract.Game.Input
{
    /// <summary>
    /// Per-frame HUD updates in <c>wwwroot/js/hud-bridge.js</c>: things that slide (the compass)
    /// move every display frame instead of with the 10 Hz Blazor HUD.
    /// </summary>
    internal static partial class HudBridge
    {
        [JSImport("globalThis.dcHud.compass")]
        internal static partial void Compass(double heading, double boatBearing, double boatDistance);
    }
}
