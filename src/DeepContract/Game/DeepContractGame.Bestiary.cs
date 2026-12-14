using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.Company;
using DeepContract.Game.Creatures;

namespace DeepContract.Game
{
    /// <summary>
    /// Filling in the bestiary: a creature counts as met once it's close and in front of
    /// you (further for the big or glowing ones), or the moment it hurts you. The first
    /// meeting with each kind gets a toast, held back a little if a warning is showing.
    /// </summary>
    public sealed partial class DeepContractGame
    {
        private float _bestiaryClock;
        private CreatureKind? _bestiaryPending;

        private static float MeetRange(CreatureKind k) => k switch
        {
            CreatureKind.Leviathan => 45f,
            CreatureKind.DriftBell => 20f,
            CreatureKind.ReefShiver => 16f,
            _ => 13f,
        };

        /// <summary>Called by the diver when something hurts or grabs them, and by the sight check.</summary>
        private void MeetCreature(CreatureKind kind)
        {
            if (!Bestiary.Discover(_state.Settings, kind)) return;
            _state.SaveSettings();
            _state.BestiaryChanged++;
            _bestiaryPending = kind;
        }

        private void UpdateBestiary(float dt, bool alive)
        {
            if (_bestiaryPending is CreatureKind pending && _state.GameTime - _state.ToastAt > 3.5f)
            {
                _bestiaryPending = null;
                var e = Bestiary.For(pending);
                _state.ShowToast($"New bestiary entry: {e.Name}. Read it from the pause menu.");
            }

            _bestiaryClock -= dt;
            if (_bestiaryClock > 0f || !alive || _diver.Surfaced) return;
            _bestiaryClock = 0.25f;
            Vector3 eye = _camera.Position, fwd = _camera.Forward;
            foreach (var c in _creatures.All)
            {
                CreatureKind k = c.Def.Kind;
                if (Bestiary.Found(_state.Settings, k)) continue;
                if (!c.Detectable && k != CreatureKind.Leviathan) continue;
                Vector3 d = c.HitCenter - eye;
                float dist = c is Leviathan levi ? levi.DistanceTo(eye) : d.Length();
                if (dist > MeetRange(k)) continue;
                // Right on top of you counts whichever way you're looking.
                if (dist > 4f && Vector3.Dot(d / MathF.Max(0.001f, d.Length()), fwd) < 0.55f) continue;
                MeetCreature(k);
            }
        }
    }
}
