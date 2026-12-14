using Microsoft.Xna.Framework;

namespace DeepContract.Game.Audio
{
    /// <summary>Sound effects (synthesised in wwwroot/js/audio-bridge.js; keep the numbers in step).</summary>
    public enum SfxId
    {
        UiMove, UiSelect, UiBack, Memo, MemoUrgent, Torch, PickUp, Drop,
        Deposit, Buy, Denied, Winch, Flare, NoiseMaker, Harpoon,
        HarpoonHit, Sonar, Hurt, Grab, BreakFree, Death, Horn,
        Splash, Gasp, Canister, Bell, JawCry, JawSnap, Skitter,
        Creak, Click, LeviMoan, LeviRoar, Stun, Bubbles, Terminal,
        Footstep, Land, Climb,
    }

    /// <summary>
    /// A tiny queue any game code can drop a sound into (with or without a position).
    /// <see cref="GameAudio"/> plays them at the end of the frame, with stereo panning
    /// and distance worked out from the camera. Fixed size: no allocations.
    /// </summary>
    public static class Sfx
    {
        internal struct Request
        {
            public SfxId Id;
            public Vector3 Position;
            public bool Positional;
            public float Volume;
            public float Pitch;
            public float Range;
        }

        internal static readonly Request[] Queue = new Request[32];
        internal static int Count;

        public static void Play(SfxId id, float volume = 1f, float pitch = 1f)
        {
            if (Count >= Queue.Length) return;
            Queue[Count++] = new Request { Id = id, Volume = volume, Pitch = pitch };
        }

        /// <summary>A sound from somewhere in the world, heard up to <paramref name="range"/> metres away.</summary>
        public static void PlayAt(SfxId id, Vector3 position, float volume = 1f, float range = 45f, float pitch = 1f)
        {
            if (Count >= Queue.Length) return;
            Queue[Count++] = new Request { Id = id, Position = position, Positional = true, Volume = volume, Pitch = pitch, Range = range };
        }
    }
}
