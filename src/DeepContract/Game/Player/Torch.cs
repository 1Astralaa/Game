using System;

namespace DeepContract.Game.Player
{
    /// <summary>
    /// The helmet torch and its battery. Flickers when nearly flat, dies at zero, and
    /// recharges while you're at the boat.
    /// </summary>
    public sealed class Torch
    {
        private const float LowFraction = 0.15f;
        private const float RechargePerSecond = 0.2f; // fraction of a full battery

        public bool On { get; private set; }
        /// <summary>Battery left, 0..1.</summary>
        public float Battery { get; private set; } = 1f;
        /// <summary>Light output this frame, 0..1 (flicker included).</summary>
        public float Power { get; private set; }
        public bool Low => Battery < LowFraction;

        private float _batterySeconds = 300f;
        private float _flickerTimer;
        private float _flickerLevel = 1f;
        private uint _noise = 0x9E3779B9;

        public void Reset(float batterySeconds)
        {
            _batterySeconds = MathF.Max(1f, batterySeconds);
            Battery = 1f;
            On = false;
        }

        /// <summary>Fits a bigger battery without recharging it.</summary>
        public void SetBatterySeconds(float seconds) => _batterySeconds = MathF.Max(1f, seconds);

        /// <summary>Returns false (and stays off) if the battery is flat.</summary>
        public bool Toggle()
        {
            if (!On && Battery <= 0f) return false;
            On = !On;
            return true;
        }

        public void SetOn(bool on) => On = on && Battery > 0f;

        public void Update(float dt, bool charging)
        {
            if (charging) Battery = MathF.Min(1f, Battery + RechargePerSecond * dt);
            if (On)
            {
                Battery = MathF.Max(0f, Battery - dt / _batterySeconds);
                if (Battery <= 0f) On = false;
            }

            float flicker = 1f;
            if (On && Low)
            {
                // Random brown-outs that get worse as the battery dies.
                _flickerTimer -= dt;
                if (_flickerTimer <= 0f)
                {
                    float r = Next();
                    float badness = 1f - Battery / LowFraction;
                    _flickerLevel = r < 0.25f + badness * 0.45f ? 0.1f + Next() * 0.5f : 1f;
                    _flickerTimer = 0.04f + Next() * 0.25f;
                }
                flicker = _flickerLevel;
            }
            Power = On ? flicker : 0f;
        }

        private float Next()
        {
            _noise ^= _noise << 13;
            _noise ^= _noise >> 17;
            _noise ^= _noise << 5;
            return (_noise >> 8) * (1f / 16777216f);
        }
    }
}
