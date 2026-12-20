using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.Company;
using DeepContract.Game.Core;
using DeepContract.Game.Loot;
using DeepContract.Game.World;

namespace DeepContract.Game
{
    /// <summary>
    /// The boat as a hub: the stations aboard (the specimen lab, lockers, archive board,
    /// chart table, galley, workbench, bunks and radio), and their floating labels.
    /// </summary>
    public sealed partial class DeepContractGame
    {
        private int _radioLine, _coffeeLine;

        private void UseStation(Boat.HubStation st)
        {
            switch (st.Id)
            {
                case "guide":
                case "archive":
                case "log":
                    _state.HubPanel = st.Id;
                    _state.MapOpen = false;
                    Audio.Sfx.Play(Audio.SfxId.UiSelect);
                    break;
                case "map":
                    _state.MapOpen = true;
                    break;
                case "gear":
                    _state.TerminalOpen = true;
                    _state.TerminalIndex = 0;
                    _state.TerminalMessage = "The workbench: Nereid kit, signed out against your research points.";
                    break;
                case "bunk":
                    _state.TerminalOpen = true;
                    _state.TerminalIndex = ShopCatalog.All.Length;
                    _state.TerminalMessage = "Turn in for the night? Select End expedition to file today's report.";
                    break;
                case "radio":
                    _state.ShowToast(Memos.Pick(CrewChatter.Radio, _radioLine++ + _salvage.Run.Survey.Seed));
                    break;
                case "coffee":
                    _state.ShowToast(Memos.Pick(CrewChatter.Coffee, _coffeeLine++ + _salvage.Run.Survey.Seed / 7));
                    break;
            }
        }

        /// <summary>Labels over the stations while you're aboard and they're close and in view.</summary>
        private void PublishStationTags()
        {
            var stations = Boat.HubStations;
            bool aboard = _state.Phase == GamePhase.Diving && _diver.OnBoat && !_oxygen.Dead && !_state.OverlayOpen && !_state.MapOpen;
            Matrix boat = _world.Boat.World;
            Matrix viewProj = _camera.View * _camera.Projection;
            Vector3 eye = _camera.Position;
            for (int i = 0; i < GameStateService.MaxStationTags; i++)
            {
                bool show = false;
                if (aboard && i < stations.Length)
                {
                    Vector3 p = Vector3.Transform(stations[i].Local + new Vector3(0f, 0.45f, 0f), boat);
                    float dist = Vector3.Distance(p, eye);
                    // Only what's in the same space: the crew room's labels don't show through the deck.
                    bool below = stations[i].Local.Y < Boat.MainDeck - 0.2f;
                    Vector3 eyeLocal = Vector3.Transform(eye, _world.Boat.Inverse);
                    bool eyeBelow = eyeLocal.Y < Boat.MainDeck + 0.3f;
                    // Nor through the deckhouse walls: cabin labels from the deck, or deck labels from the cabin.
                    bool inside = Boat.InBelowDeck(stations[i].Local.X, stations[i].Local.Z);
                    bool eyeInside = Boat.InBelowDeck(eyeLocal.X, eyeLocal.Z);
                    if (dist < 7.5f && below == eyeBelow && inside == eyeInside && _salvage.TargetStation != stations[i])
                    {
                        Vector4 clip = Vector4.Transform(new Vector4(p, 1f), viewProj);
                        if (clip.W > 0.05f)
                        {
                            float x = clip.X / clip.W, y = clip.Y / clip.W;
                            if (x > -0.95f && x < 0.95f && y > -0.9f && y < 0.9f)
                            {
                                show = true;
                                _state.StationTagX[i] = (x * 0.5f + 0.5f) * 100f;
                                _state.StationTagY[i] = (0.5f - y * 0.5f) * 100f;
                                _state.StationTagName[i] = stations[i].Name;
                                _state.StationTagTarget[i] = _salvage.TargetStation == stations[i];
                            }
                        }
                    }
                }
                _state.StationTagVisible[i] = show;
            }
        }
    }
}
