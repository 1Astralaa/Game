using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DeepContract.Game.Core;
using DeepContract.Game.Net;
using DeepContract.Game.Oxygen;
using DeepContract.Game.World;

namespace DeepContract.Game
{
    /// <summary>
    /// The map screen: a depth chart around you with the boat, the crew and every wreck
    /// and air vent you've come across this contract. M / D-pad up opens it, Z / D-pad
    /// down zooms. The world keeps going while it's open.
    /// </summary>
    public sealed partial class DeepContractGame
    {
        /// <summary>Wrecks and vents count as found once a diver has been this close.</summary>
        private const float ChartWreckRange = 60f, ChartVentRange = 35f;
        /// <summary>A lost cargo pod's beacon is heard (and charted) from much further away.</summary>
        private const float ChartCargoRange = 150f;
        private readonly HashSet<int> _chartedCargo = new HashSet<int>();

        private readonly HashSet<Wreck> _chartedWrecks = new HashSet<Wreck>();
        private readonly HashSet<AirVent> _chartedVents = new HashSet<AirVent>();
        private float _chartTimer, _mapTimer;
        private float _chartCx = float.NaN, _chartCz, _chartSpan;

        /// <summary>A new dive site: nothing found yet, and the old chart is no good.</summary>
        private void ClearChart()
        {
            _chartedWrecks.Clear();
            _chartedVents.Clear();
            _chartedCargo.Clear();
            _chartCx = float.NaN;
            _state.MapOpen = false;
        }

        private void UpdateMap(float dt, bool gameplay)
        {
            if (gameplay && _input.MapPressed) _state.MapOpen = !_state.MapOpen;
            if (_state.MapOpen && _input.MapZoomPressed) _state.MapZoom = (_state.MapZoom + 1) % GameStateService.MapSpans.Length;
            if (_oxygen.Dead && !_spectating) _state.MapOpen = false;

            // Note what's been found, a couple of times a second (any diver of the crew counts).
            _chartTimer -= dt;
            if (_chartTimer <= 0f)
            {
                _chartTimer = 0.5f;
                Chart(_diver.Position);
                if (Coop)
                    for (int i = 0; i < _players.Length; i++)
                        if (i != _mySlot && _players[i].Active && _players[i].HasState) Chart(_players[i].DrawPos);
            }

            if (!_state.MapOpen) return;
            _mapTimer -= dt;
            if (_mapTimer > 0f) return;
            _mapTimer = 0.15f;
            PublishMap();
        }

        private void Chart(Vector3 p)
        {
            foreach (var w in _world.Wrecks)
                if (!_chartedWrecks.Contains(w) && Flat(w.Position - p) < ChartWreckRange) _chartedWrecks.Add(w);
            foreach (var v in _world.Vents.Vents)
                if (!_chartedVents.Contains(v) && Flat(v.Position - p) < ChartVentRange) _chartedVents.Add(v);
            var items = _salvage.Items.Items;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it.Def != Loot.ItemCatalog.CargoPod || it.State != Loot.ItemState.InWorld) continue;
                if (_chartedCargo.Contains(it.Id) || Flat(it.Position - p) > ChartCargoRange) continue;
                _chartedCargo.Add(it.Id);
                int d = (int)Flat(it.Position - _diver.Position);
                _state.ShowToast($"Cargo beacon picked up: a lost Nereid sample pod about {d} m away, worth a lot. It's on your map (M).");
            }
        }

        private static float Flat(Vector3 d) => MathF.Sqrt(d.X * d.X + d.Z * d.Z);

        private void PublishMap()
        {
            float span = GameStateService.MapSpans[Math.Clamp(_state.MapZoom, 0, GameStateService.MapSpans.Length - 1)];
            Vector3 me = _spectating ? _camera.Position : _diver.Position;
            // The chart is redrawn only when you've moved a fair way, so it's centred on a grid near you.
            float snap = span / 12f;
            float cx = MathF.Round(me.X / snap) * snap, cz = MathF.Round(me.Z / snap) * snap;
            if (cx != _chartCx || cz != _chartCz || span != _chartSpan)
            {
                _state.MapImage = MapChart.Build(_world.Seabed, cx, cz, span);
                _chartCx = cx; _chartCz = cz; _chartSpan = span;
                _state.MapSpan = span;
                _state.MapContour = MapChart.ContourStep(span);
                float step = span <= 300f ? 50f : span <= 800f ? 100f : 250f;
                _state.MapGridStep = step;
                _state.MapGridX.Clear(); _state.MapGridY.Clear();
                for (float g = MathF.Ceiling((cx - span / 2f) / step) * step; g < cx + span / 2f; g += step) _state.MapGridX.Add((g - cx) / span * 100f + 50f);
                for (float g = MathF.Ceiling((cz - span / 2f) / step) * step; g < cz + span / 2f; g += step) _state.MapGridY.Add((g - cz) / span * 100f + 50f);
            }

            var marks = _state.MapMarks;
            marks.Clear();
            foreach (var v in _chartedVents)
                if (In(v.Position, out float x, out float y)) marks.Add(new MapMark { Kind = MapMarkKind.Vent, X = x, Y = y, Label = "Air vent" });
            foreach (var w in _chartedWrecks)
                if (In(w.Position, out float x, out float y)) marks.Add(new MapMark { Kind = MapMarkKind.Wreck, X = x, Y = y, Angle = MathHelper.ToDegrees(w.Yaw), Label = w.Name });

            foreach (var it in _salvage.Items.Items)
                if (it.Def == Loot.ItemCatalog.CargoPod && it.State == Loot.ItemState.InWorld && _chartedCargo.Contains(it.Id)
                    && In(it.Position, out float x, out float y))
                    marks.Add(new MapMark { Kind = MapMarkKind.Cargo, X = x, Y = y, Label = "Cargo beacon" });

            // The boat always shows: on the edge, pointing the way, if it's off the chart.
            {
                bool inside = In(_world.Boat.Position, out float x, out float y);
                if (!inside) ClampToEdge(ref x, ref y);
                int d = (int)_world.Boat.DistanceTo(me);
                marks.Add(new MapMark { Kind = MapMarkKind.Boat, X = x, Y = y, Clamped = !inside, Label = inside ? "Boat" : $"Boat {Km(d)}" });
            }
            if (Coop)
                for (int i = 0; i < _players.Length; i++)
                {
                    if (i == _mySlot || !_players[i].Active || !_players[i].HasState || !_players[i].Alive) continue;
                    if (In(_players[i].DrawPos, out float x, out float y))
                        marks.Add(new MapMark { Kind = MapMarkKind.Crew, X = x, Y = y, Label = _players[i].Name, Css = NetConst.SlotCss[i] });
                }
            if (!_oxygen.Dead && In(_diver.Position, out float mx, out float my))
                marks.Add(new MapMark { Kind = MapMarkKind.Me, X = mx, Y = my, Angle = MathHelper.ToDegrees(_diver.Yaw), Label = "You" });
            _state.MapVersion++;
        }

        private bool In(Vector3 p, out float x, out float y)
        {
            x = (p.X - _chartCx) / _chartSpan * 100f + 50f;
            y = (p.Z - _chartCz) / _chartSpan * 100f + 50f;
            return x >= 0f && x <= 100f && y >= 0f && y <= 100f;
        }

        private static void ClampToEdge(ref float x, ref float y)
        {
            float dx = x - 50f, dy = y - 50f;
            float k = 47f / MathF.Max(MathF.Abs(dx), MathF.Abs(dy));
            x = 50f + dx * k; y = 50f + dy * k;
        }

        private static string Km(int m) => m >= 1000 ? (m / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km" : m + " m";
    }
}
