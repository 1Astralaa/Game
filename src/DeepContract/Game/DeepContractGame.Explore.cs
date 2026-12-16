using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DeepContract.Game.Company;
using DeepContract.Game.Core;
using DeepContract.Game.Net;
using DeepContract.Game.World;

namespace DeepContract.Game
{
    /// <summary>
    /// Survey fees: the Company pays (a little) for information. The first diver into each
    /// wreck at a site earns the crew a fee that grows with its distance from the boat, and
    /// the first to reach each deeper zone each day earns a bonus. Host / single player only;
    /// the credits reach the crew in the next snapshot.
    /// </summary>
    public sealed partial class DeepContractGame
    {
        private readonly HashSet<Wreck> _surveyed = new HashSet<Wreck>();
        private readonly bool[] _zoneReached = new bool[5];
        private float _surveyTimer;

        /// <summary>Paid the first time each day anyone reaches a zone (Reef, Kelp, Wreck, Cliff, Abyss).</summary>
        private static readonly int[] ZoneBonus = { 0, 15, 30, 55, 90 };

        /// <summary>A new dive site: nothing surveyed yet.</summary>
        private void ResetSurvey()
        {
            _surveyed.Clear();
            ResetZonesReached();
        }

        /// <summary>A new day: the zone bonuses can be earned again.</summary>
        private void ResetZonesReached() => Array.Clear(_zoneReached);

        private void UpdateSurvey(float dt)
        {
            if (IsClient || _state.Phase != GamePhase.Diving) return;
            _surveyTimer -= dt;
            if (_surveyTimer > 0f) return;
            _surveyTimer = 0.4f;

            if (!_oxygen.Dead && !_diver.Surfaced) Survey(_diver.Position, Coop ? _players[_mySlot].Name : null);
            if (!Coop) return;
            for (int i = 0; i < _players.Length; i++)
            {
                CoopPlayer p = _players[i];
                if (i == _mySlot || !p.Active || !p.HasState || !p.Alive) continue;
                Survey(p.Position, p.Name);
            }
        }

        private void Survey(Vector3 at, string who)
        {
            var run = _salvage.Run;
            string by = who != null ? who + ": " : "";

            if (at.Y < -2f)
            {
                int zone = (int)WorldLayout.ZoneAt(at.X, at.Z);
                if (!_zoneReached[zone])
                {
                    _zoneReached[zone] = true;
                    int fee = ZoneBonus[zone];
                    if (fee > 0)
                    {
                        Pay(fee);
                        Announce($"{by}first to reach the {WorldLayout.ZoneName((Zone)zone)} today. Survey fee +${fee}.");
                    }
                }
            }

            var wrecks = _world.Wrecks;
            for (int i = 0; i < wrecks.Count; i++)
            {
                Wreck w = wrecks[i];
                if (_surveyed.Contains(w) || !w.Contains(at, 1.5f)) continue;
                _surveyed.Add(w);
                float dist = MathF.Sqrt(w.Position.X * w.Position.X + w.Position.Z * w.Position.Z);
                float fee = (20f + dist * 0.18f) * (w.IsSmall ? 0.5f : 1f) * WorldLayout.Richness;
                int paid = Math.Max(5, (int)MathF.Round(fee / 5f) * 5);
                Pay(paid);
                Announce($"{by}surveyed the wreck of {w.Name}. Survey fee +${paid}.");
            }

            void Pay(int amount)
            {
                run.Credits += amount;
                run.TotalEarned += amount;
            }
        }
    }
}
