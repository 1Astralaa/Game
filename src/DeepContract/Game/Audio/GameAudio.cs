using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.Core;
using DeepContract.Game.Creatures;
using DeepContract.Game.Rendering;
using DeepContract.Game.World;

namespace DeepContract.Game.Audio
{
    /// <summary>
    /// Decides what you hear. Most sounds come from watching the shared game state change
    /// (you got hurt, money arrived, the torch clicked, a menu moved), so they work the same
    /// in single player and for every diver in co-op. Positional one-shots arrive through
    /// <see cref="Sfx"/>; creatures are heard when they change what they're doing.
    /// Once per frame the continuous layer (ambience, breathing, heartbeat, alarms) gets a
    /// handful of numbers. Nothing here allocates.
    /// </summary>
    public sealed class GameAudio
    {
        // Frame slots, matching audio-bridge.js.
        private const int FInGame = 0, FUnderwater = 1, FDepth = 2, FSpeed = 3, FSprint = 4, FAir = 5,
            FOutOfAir = 6, FPulse = 7, FFear = 8, FLevi = 9, FSwarm = 10, FScooter = 11,
            FVent = 12, FDead = 13, FDuck = 14, FGrabbed = 15, FMenu = 16, FBoat = 17, FCount = 18;

        private const int MaxCreatures = 128;

        private readonly double[] _frame = new double[FCount];
        private readonly GameStateService _state;
        private bool _available = true;
        private bool _first = true;

        // Last frame's state, to spot changes.
        private int _toastId, _credits, _contract, _activeSlot, _terminalIndex, _spectate;
        private float _hurtAt, _hour, _pingTime, _shotTime;
        private bool _dead, _grabbed, _torch, _surfaced, _terminal, _outOfAir;
        private GamePhase _phase;
        private string _basket = "";
        private int _navUp, _navDown, _navLeft, _navRight, _navSelect, _navBack;
        private float _master = -1f, _effects = -1f, _ambience = -1f, _music = -1f;

        // Creatures.
        private readonly Creature[] _known = new Creature[MaxCreatures];
        private readonly CreatureState[] _was = new CreatureState[MaxCreatures];
        private readonly float[] _callIn = new float[MaxCreatures];
        private int _knownCount;
        private readonly SeededRandom _rng = new SeededRandom(9137);

        public GameAudio(GameStateService state)
        {
            _state = state;
        }

        public void Update(float dt, Camera camera, CreatureDirector creatures)
        {
            if (!_available) { Sfx.Count = 0; return; }
            try
            {
                ApplyVolumes();
                var s = _state;
                bool diving = s.IsRunning && s.Phase == GamePhase.Diving;
                if (_first) { Remember(creatures); _first = false; }

                Watch(s, diving, camera, creatures);
                if (creatures != null && diving) Creatures(dt, camera, creatures);
                Drain(camera);
                Remember(creatures);
                Continuous(s, diving);
            }
            catch (Exception e)
            {
                // No audio bridge (or no Web Audio): play on in silence.
                _available = false;
                Console.WriteLine("[audio] disabled: " + e.Message);
            }
        }

        private void ApplyVolumes()
        {
            var st = _state.Settings;
            if (st.MasterVolume == _master && st.EffectsVolume == _effects && st.AmbienceVolume == _ambience && st.MusicVolume == _music) return;
            _master = st.MasterVolume; _effects = st.EffectsVolume; _ambience = st.AmbienceVolume; _music = st.MusicVolume;
            AudioBridge.SetVolumes(_master, _effects, _ambience, _music);
        }

        // ---------- State changes ----------

        private void Watch(GameStateService s, bool diving, Camera camera, CreatureDirector creatures)
        {
            bool samePhase = s.Phase == _phase;

            // Menus (not while swimming, where W/S are movement).
            bool menu = s.IsRunning && (!diving || s.Paused || (s.Dead && !s.Spectating)) && !s.TerminalOpen;
            if (menu)
            {
                if (s.NavUp != _navUp || s.NavDown != _navDown || s.NavLeft != _navLeft || s.NavRight != _navRight) Sfx.Play(SfxId.UiMove);
                if (s.NavSelect != _navSelect) Sfx.Play(SfxId.UiSelect);
                else if (s.NavBack != _navBack) Sfx.Play(SfxId.UiBack);
            }

            if (s.ToastId != _toastId && s.Toast.Length > 0 && s.IsRunning)
                Sfx.Play(s.ToastUrgent ? SfxId.MemoUrgent : SfxId.Memo, 0.7f);

            if (!samePhase)
            {
                if (s.Phase == GamePhase.DayEnd) Sfx.Play(SfxId.Horn);
                else if (s.Phase == GamePhase.Diving) Sfx.Play(SfxId.Bell, 0.8f);
            }

            if (diving && samePhase)
            {
                if (s.HurtAt > _hurtAt + 0.01f) Sfx.Play(SfxId.Hurt);
                if (s.Dead && !_dead) Sfx.Play(SfxId.Death);
                if (s.Grabbed && !_grabbed) Sfx.Play(SfxId.Grab);
                if (!s.Grabbed && _grabbed && !s.Dead) Sfx.Play(SfxId.BreakFree);
                if (s.TorchOn != _torch && !s.Dead) Sfx.Play(SfxId.Torch);
                if (s.Surfaced != _surfaced && !s.Dead && !s.Spectating) Sfx.Play(SfxId.Splash, s.Surfaced ? 0.7f : 1f);
                if (s.OutOfAir && !_outOfAir) Sfx.Play(SfxId.Bubbles);
                if (!s.OutOfAir && _outOfAir && !s.Dead) Sfx.Play(SfxId.Gasp);
                if (s.ContractNumber == _contract)
                {
                    if (s.Credits > _credits) Sfx.Play(SfxId.Deposit);
                    else if (s.Credits < _credits) Sfx.Play(SfxId.Buy);
                }
                if (s.ActiveSlot != _activeSlot) Sfx.Play(SfxId.UiMove, 0.5f, 1.4f);
                if (s.TerminalOpen != _terminal) Sfx.Play(SfxId.Terminal, 1f, s.TerminalOpen ? 1f : 0.7f);
                else if (s.TerminalOpen && s.TerminalIndex != _terminalIndex) Sfx.Play(SfxId.Terminal, 0.7f, 0.8f);
                if (s.SpectateSlot != _spectate && s.Spectating) Sfx.Play(SfxId.UiMove);
                if (!string.Equals(s.BasketStatus, _basket, StringComparison.Ordinal) && s.BasketOwned)
                {
                    if (s.BasketStatus == "sinking" || s.BasketStatus == "rising") Sfx.Play(SfxId.Winch, 0.8f);
                    else if (s.BasketStatus == "on the seabed") Sfx.Play(SfxId.Bubbles, 0.6f);
                }
                // The boat's horn: an hour's warning, then it leaves.
                if (_hour < 17f && s.Hour >= 17f) Sfx.Play(SfxId.Horn, 0.8f);
            }

            if (creatures != null && diving)
            {
                if (creatures.PingTime != _pingTime && creatures.PingTime > 0f) Sfx.Play(SfxId.Sonar);
                if (creatures.ShotTime != _shotTime && creatures.ShotTime > 0f)
                {
                    Sfx.PlayAt(SfxId.Harpoon, creatures.ShotFrom, 1f, 40f);
                    Sfx.PlayAt(SfxId.HarpoonHit, creatures.ShotTo, 0.8f, 40f);
                }
            }
        }

        private void Remember(CreatureDirector creatures)
        {
            var s = _state;
            _toastId = s.ToastId; _credits = s.Credits; _contract = s.ContractNumber; _activeSlot = s.ActiveSlot;
            _terminalIndex = s.TerminalIndex; _spectate = s.SpectateSlot;
            _hurtAt = s.HurtAt; _hour = s.Hour;
            _dead = s.Dead; _grabbed = s.Grabbed; _torch = s.TorchOn; _surfaced = s.Surfaced; _terminal = s.TerminalOpen;
            _outOfAir = s.OutOfAir; _phase = s.Phase; _basket = s.BasketStatus ?? "";
            _navUp = s.NavUp; _navDown = s.NavDown; _navLeft = s.NavLeft; _navRight = s.NavRight;
            _navSelect = s.NavSelect; _navBack = s.NavBack;
            if (creatures != null) { _pingTime = creatures.PingTime; _shotTime = creatures.ShotTime; }
        }

        // ---------- Creatures ----------

        private void Creatures(float dt, Camera camera, CreatureDirector director)
        {
            var all = director.All;
            int n = Math.Min(all.Count, MaxCreatures);
            bool fresh = n != _knownCount;
            for (int i = 0; i < n && !fresh; i++) fresh = _known[i] != all[i];
            if (fresh)
            {
                // A new dive site: learn who's here without a burst of noise.
                _knownCount = n;
                for (int i = 0; i < n; i++)
                {
                    _known[i] = all[i];
                    _was[i] = all[i].State;
                    _callIn[i] = 8f + _rng.NextFloat() * 30f;
                }
                return;
            }

            for (int i = 0; i < n; i++)
            {
                Creature c = all[i];
                CreatureState now = c.State, was = _was[i];
                _was[i] = now;
                CreatureKind kind = c.Def.Kind;
                Vector3 at = c.Position;

                if (now != was)
                {
                    if (now == CreatureState.Stunned) Sfx.PlayAt(SfxId.Stun, at, 1f, 40f);
                    else if (now == CreatureState.Chase && was != CreatureState.Attack) Alert(kind, at);
                    else if (now == CreatureState.Attack) Attack(kind, at);
                    else if (now == CreatureState.Investigate && kind == CreatureKind.Leviathan) Sfx.PlayAt(SfxId.LeviMoan, at, 0.8f, 170f, 1.1f);
                }

                // Now and then, something calls out in the dark.
                _callIn[i] -= dt;
                if (_callIn[i] <= 0f)
                {
                    _callIn[i] = 14f + _rng.NextFloat() * 30f;
                    if (now == CreatureState.Idle || now == CreatureState.Patrol) Call(kind, at);
                }
            }
        }

        private void Alert(CreatureKind kind, Vector3 at)
        {
            switch (kind)
            {
                case CreatureKind.Lanternjaw: Sfx.PlayAt(SfxId.JawCry, at, 1f, 60f); break;
                case CreatureKind.ReefShiver: Sfx.PlayAt(SfxId.Skitter, at, 0.9f, 35f); break;
                case CreatureKind.KelpStrangler: Sfx.PlayAt(SfxId.Creak, at, 0.7f, 35f); break;
                case CreatureKind.HullCrawler: Sfx.PlayAt(SfxId.Click, at, 1f, 40f); break;
                case CreatureKind.Leviathan: Sfx.PlayAt(SfxId.LeviMoan, at, 1f, 200f); break;
                case CreatureKind.GlassEel: Sfx.PlayAt(SfxId.Click, at, 0.8f, 45f, 0.55f); break;
            }
        }

        private void Attack(CreatureKind kind, Vector3 at)
        {
            switch (kind)
            {
                case CreatureKind.Lanternjaw: Sfx.PlayAt(SfxId.JawSnap, at, 1f, 45f); break;
                case CreatureKind.ReefShiver: Sfx.PlayAt(SfxId.Skitter, at, 1f, 30f, 1.3f); break;
                case CreatureKind.KelpStrangler: Sfx.PlayAt(SfxId.Creak, at, 1f, 40f, 0.8f); break;
                case CreatureKind.HullCrawler: Sfx.PlayAt(SfxId.JawSnap, at, 0.9f, 40f, 1.6f); break;
                case CreatureKind.Leviathan: Sfx.PlayAt(SfxId.LeviRoar, at, 1f, 200f); break;
                case CreatureKind.SiltRay: Sfx.PlayAt(SfxId.Skitter, at, 1f, 35f, 0.6f); break;
                case CreatureKind.GlassEel: Sfx.PlayAt(SfxId.JawSnap, at, 0.9f, 40f, 1.3f); break;
                case CreatureKind.DriftBell: Sfx.PlayAt(SfxId.Creak, at, 0.4f, 20f, 1.9f); break;
                case CreatureKind.LureClam: Sfx.PlayAt(SfxId.JawSnap, at, 1f, 35f, 0.55f); break;
                case CreatureKind.Watcher: Sfx.PlayAt(SfxId.LeviMoan, at, 0.7f, 40f, 2.2f); break;
            }
        }

        private void Call(CreatureKind kind, Vector3 at)
        {
            switch (kind)
            {
                case CreatureKind.Lanternjaw: Sfx.PlayAt(SfxId.JawCry, at, 0.45f, 70f, 0.8f); break;
                case CreatureKind.HullCrawler: Sfx.PlayAt(SfxId.Click, at, 0.5f, 30f, 0.8f); break;
                case CreatureKind.KelpStrangler: Sfx.PlayAt(SfxId.Creak, at, 0.35f, 25f, 1.2f); break;
                case CreatureKind.Leviathan: Sfx.PlayAt(SfxId.LeviMoan, at, 0.6f, 220f, 0.9f); break;
                case CreatureKind.GlassEel: Sfx.PlayAt(SfxId.Click, at, 0.35f, 40f, 0.45f); break;
            }
        }

        // ---------- Output ----------

        private void Drain(Camera camera)
        {
            int n = Sfx.Count;
            Sfx.Count = 0;
            for (int i = 0; i < n; i++)
            {
                ref Sfx.Request r = ref Sfx.Queue[i];
                if (!r.Positional)
                {
                    AudioBridge.Play((int)r.Id, r.Volume, 0, r.Pitch, 0);
                    continue;
                }
                Vector3 to = r.Position - camera.Position;
                float d = to.Length();
                if (d >= r.Range) continue;
                float near = 1f - d / r.Range;
                float volume = r.Volume * near * MathF.Sqrt(near);
                float pan = d > 0.5f ? Vector3.Dot(to / d, camera.Right) * 0.8f : 0f;
                AudioBridge.Play((int)r.Id, volume, pan, r.Pitch, (d / r.Range) * 0.9f);
            }
        }

        private void Continuous(GameStateService s, bool diving)
        {
            var f = _frame;
            bool playing = diving && !s.ShiftNotStarted;
            f[FInGame] = playing ? 1 : 0;
            f[FUnderwater] = s.Surfaced ? 0 : 1;
            f[FDepth] = s.Depth;
            f[FSpeed] = s.Speed;
            f[FSprint] = s.Sprinting ? 1 : 0;
            f[FAir] = s.OxygenCapacity > 0f ? s.Oxygen / s.OxygenCapacity : 1f;
            f[FOutOfAir] = s.OutOfAir ? 1 : 0;
            f[FPulse] = s.Pulse;
            f[FFear] = s.Fear;
            f[FLevi] = s.LeviathanNear;
            f[FSwarm] = s.Swarmed ? 1 : 0;
            f[FScooter] = s.ScooterRunning ? 1 : 0;
            f[FVent] = s.InVent ? 1 : 0;
            f[FDead] = s.Dead ? 1 : 0;
            f[FDuck] = s.Paused && !s.Coop ? 1 : s.Paused || s.TerminalOpen ? 0.4 : 0;
            f[FGrabbed] = s.Grabbed ? 1 : 0;
            // The menu music: title screen, loading, lobby, shift report and review.
            f[FMenu] = s.IsRunning && !diving ? 1 : 0;
            // How close you are to the boat above water (for the engine idle).
            f[FBoat] = playing && s.Surfaced ? Math.Clamp(1f - s.DistanceToBoat / 40f, 0f, 1f) : 0;
            AudioBridge.Frame(f);
        }
    }
}
