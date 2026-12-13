using System;
using System.Reflection;

namespace DeepContract.Game.Core
{
    /// <summary>
    /// Shared state between the game simulation (C#/KNI) and the Blazor UI overlay.
    /// The game writes plain fields every frame; UI components poll them at a
    /// low rate (a few times a second) so we never allocate per frame.
    /// </summary>
    public sealed class GameStateService
    {
        /// <summary>Short build identifier (git commit in CI, "dev" locally).</summary>
        public string BuildId { get; }

        /// <summary>Frames per second, averaged over the last half second.</summary>
        public float Fps;

        /// <summary>True once the game has created its graphics device and drawn a frame.</summary>
        public bool IsRunning;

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
