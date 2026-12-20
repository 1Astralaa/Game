using System.Text.Json.Serialization;

namespace DeepContract.Game.Core
{
    /// <summary>Which control scheme the player is using.</summary>
    public enum InputDevice { Unknown, KeyboardMouse, Gamepad, Touch }

    public enum QualityLevel { Low, Medium, High }

    /// <summary>
    /// Player settings, saved to the browser's localStorage. Plain properties so it
    /// round-trips through System.Text.Json (with a source-generated, trim-safe context).
    /// </summary>
    public sealed class Settings
    {
        /// <summary>The device picked on first launch. Unknown means "ask".</summary>
        public InputDevice PreferredDevice { get; set; } = InputDevice.Unknown;
        public QualityLevel Quality { get; set; } = QualityLevel.Medium;
        public float MouseSensitivity { get; set; } = 1f;
        public float GamepadSensitivity { get; set; } = 1f;
        /// <summary>How far the view turns for a drag across a touch screen.</summary>
        public float TouchSensitivity { get; set; } = 1f;
        /// <summary>Controller rumble and phone vibration when you're hurt or grabbed.</summary>
        public bool Vibration { get; set; } = true;
        public bool InvertY { get; set; }
        /// <summary>Vertical field of view in degrees.</summary>
        public float FieldOfView { get; set; } = 72f;
        /// <summary>Show fps / CPU time in the corner.</summary>
        public bool ShowPerformance { get; set; }
        /// <summary>Name shown to the rest of the crew in co-op.</summary>
        public string PlayerName { get; set; } = "";
        /// <summary>Volumes, 0..1.</summary>
        public float MasterVolume { get; set; } = 0.8f;
        public float EffectsVolume { get; set; } = 1f;
        public float AmbienceVolume { get; set; } = 0.8f;
        /// <summary>The menu music and the horror tracks underwater.</summary>
        public float MusicVolume { get; set; } = 0.7f;
        /// <summary>Lower the render resolution when the frame rate drops (and raise it back).</summary>
        public bool AutoResolution { get; set; } = true;
        /// <summary>Set once the player has been shown How to play at the start of their first run.</summary>
        public bool SeenHowToPlay { get; set; }
        /// <summary>
        /// Reduced motion: the camera doesn't sway, bob, roll or shake, the boat sits still in
        /// the water and the title-screen camera doesn't drift.
        /// </summary>
        public bool ReduceMotion { get; set; }
        /// <summary>Set once the player has answered the motion question on first launch.</summary>
        public bool MotionChosen { get; set; }
        /// <summary>The newest update this player has opened What's new for (shows a NEW badge until they do).</summary>
        public string SeenUpdate { get; set; } = "";
        /// <summary>Bestiary: kinds of creature this player has met (comma list of names).</summary>
        public string BestiaryFound { get; set; } = "";
        /// <summary>Bestiary: entries the player has opened since finding them (for the NEW badge).</summary>
        public string BestiaryRead { get; set; } = "";
        /// <summary>Bestiary: mutated strains this player has scanned (comma list of kind*8+strain).</summary>
        public string StrainsFound { get; set; } = "";
        /// <summary>The Nereid archive: research logs this player has recovered (comma list of log numbers).</summary>
        public string LogsFound { get; set; } = "";
        /// <summary>Archive entries opened since recovering them.</summary>
        public string LogsRead { get; set; } = "";
    }

    /// <summary>Numbers behind each quality level.</summary>
    public readonly struct QualityProfile
    {
        public readonly float DrawDistance;
        public readonly int SnowParticles;
        public readonly int LightShafts;
        public readonly float RenderScale;

        private QualityProfile(float drawDistance, int snow, int shafts, float renderScale)
        {
            DrawDistance = drawDistance; SnowParticles = snow; LightShafts = shafts; RenderScale = renderScale;
        }

        public const int MaxSnowParticles = 1800;
        public const int MaxLightShafts = 24;

        public static QualityProfile For(QualityLevel level) => level switch
        {
            QualityLevel.Low => new QualityProfile(70f, 450, 8, 0.75f),
            QualityLevel.High => new QualityProfile(160f, MaxSnowParticles, MaxLightShafts, 1.5f),
            _ => new QualityProfile(110f, 950, 14, 1f),
        };
    }

}
