using System;
using System.Runtime.InteropServices.JavaScript;

namespace DeepContract.Game.Audio
{
    /// <summary>Calls into <c>wwwroot/js/audio-bridge.js</c>. Numbers and a span only: nothing allocates.</summary>
    internal static partial class AudioBridge
    {
        [JSImport("globalThis.dcAudio.frame")]
        internal static partial void Frame([JSMarshalAs<JSType.MemoryView>] Span<double> values);

        [JSImport("globalThis.dcAudio.play")]
        internal static partial void Play(int id, double volume, double pan, double pitch, double muffle);

        [JSImport("globalThis.dcAudio.setVolumes")]
        internal static partial void SetVolumes(double master, double effects, double ambience, double music);
    }
}
