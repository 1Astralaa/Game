using System.Runtime.InteropServices.JavaScript;

namespace DeepContract.Game.Input
{
    /// <summary>
    /// Controller rumble and phone vibration, through <c>wwwroot/js/haptics.js</c>. The script
    /// rumbles every connected controller that can, or buzzes the phone if the player is on touch.
    /// </summary>
    internal static partial class Haptics
    {
        /// <summary>Off in Settings → Controls → Vibration.</summary>
        internal static bool Enabled = true;

        /// <param name="strong">Low-frequency (big) motor, 0..1.</param>
        /// <param name="weak">High-frequency (small) motor, 0..1.</param>
        /// <param name="ms">How long, in milliseconds.</param>
        internal static void Rumble(float strong, float weak, int ms)
        {
            if (!Enabled) return;
            try { Play(strong, weak, ms); } catch { /* no script, or the browser refused: never matters */ }
        }

        [JSImport("globalThis.dcHaptics.rumble")]
        private static partial void Play(double strong, double weak, int ms);
    }
}
