using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.Company;
using DeepContract.Game.Creatures;

namespace DeepContract.Game
{
    /// <summary>
    /// The field guide fills in from scans (see the Research partial). This only nudges the
    /// diver to scan an unknown animal that has just attacked them.
    /// </summary>
    public sealed partial class DeepContractGame
    {
        private CreatureKind? _bestiaryPending;

        /// <summary>
        /// Called when something hurts or grabs the diver. Only a scan files a species in the
        /// field guide now; an unknown attacker just gets a nudge to scan it.
        /// </summary>
        private void MeetCreature(CreatureKind kind)
        {
            if (Bestiary.Found(_state.Settings, kind)) return;
            _bestiaryPending = kind;
        }

        private void UpdateBestiary(float dt, bool alive)
        {
            if (_bestiaryPending is CreatureKind && _state.GameTime - _state.ToastAt > 3.5f)
            {
                _bestiaryPending = null;
                _state.ShowToast(Memos.UnknownLifeform);
            }
        }
    }
}
