using System;

namespace DeepContract.Game.Company
{
    /// <summary>
    /// The working day: a shift clock from 06:00 to 18:00, squeezed into a few real
    /// minutes. The boat leaves at the end of the shift, with or without you.
    /// </summary>
    public sealed class Shift
    {
        public const float StartHour = 6f;
        public const float EndHour = 18f;
        /// <summary>Real seconds per shift.</summary>
        public const float DaySeconds = 600f;

        public float Elapsed { get; private set; }
        public float Hour => StartHour + (EndHour - StartHour) * MathF.Min(1f, Elapsed / DaySeconds);
        public bool Over => Elapsed >= DaySeconds;
        /// <summary>Real seconds until the boat leaves.</summary>
        public float SecondsLeft => MathF.Max(0f, DaySeconds - Elapsed);

        private int _warned;

        public void Reset()
        {
            Elapsed = 0f;
            _warned = 0;
        }

        public void Update(float dt) => Elapsed += dt;

        /// <summary>Jumps the clock (testing aid).</summary>
        public void SetHour(float hour)
        {
            Elapsed = Math.Clamp((hour - StartHour) / (EndHour - StartHour), 0f, 1f) * DaySeconds;
            _warned = hour >= 17.5f ? 2 : hour >= 16f ? 1 : 0;
        }

        /// <summary>Returns a warning message the first time each threshold is passed, else null.</summary>
        public string TakeWarning()
        {
            float h = Hour;
            if (_warned < 1 && h >= 16f) { _warned = 1; return Memos.BoatLeavesSoon; }
            if (_warned < 2 && h >= 17.5f) { _warned = 2; return Memos.BoatLeavingNow; }
            return null;
        }
    }
}
