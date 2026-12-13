using System;
using System.Reflection;

namespace DeepContract.Game.Core
{
    /// <summary>
    /// Shared state between the game simulation (C#/KNI) and the Blazor UI overlay.
    /// The game writes plain fields every frame; UI components poll them a few times
    /// a second, so the game never touches the DOM and allocates nothing per frame.
    /// The UI writes back only through <see cref="Settings"/> and <see cref="SaveSettings"/>.
    /// </summary>
    public sealed class GameStateService
    {
        /// <summary>Short build identifier (git commit in CI, "dev" locally).</summary>
        public string BuildId { get; }

        /// <summary>Current settings (loaded from localStorage at startup).</summary>
        public Settings Settings = new Settings();
        /// <summary>Persists <see cref="Settings"/>; set up by the page at startup.</summary>
        public Action SaveSettings = () => { };

        // ---- Lifecycle ----
        /// <summary>True once the world is generated and frames are being drawn.</summary>
        public bool IsRunning;
        /// <summary>Shown while the game is busy before the first frame.</summary>
        public string LoadingMessage = "Charting the seabed…";

        // ---- Performance ----
        public float Fps;
        /// <summary>Average milliseconds of game CPU work per frame.</summary>
        public float CpuFrameMs;
        public int ChunksDrawn;

        // ---- Diver ----
        public float Depth;
        public string ZoneName = "";
        public float Speed;
        public bool Surfaced = true;
        public bool Sprinting;
        public bool TorchOn;
        public float DistanceToBoat;

        // ---- Input ----
        public InputDevice ActiveDevice = InputDevice.Unknown;
        public bool PointerLocked;

        // ---- World ----
        public int WorldSeed;

        /// <summary>True while the first-launch device picker is waiting for an answer.</summary>
        public bool NeedsDeviceChoice => Settings.PreferredDevice == InputDevice.Unknown;

        public GameStateService()
        {
            BuildId = "dev";
            foreach (var attr in typeof(GameStateService).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            {
                if (attr.Key == "BuildId" && !string.IsNullOrEmpty(attr.Value))
                    BuildId = attr.Value;
            }
        }
    }
}
