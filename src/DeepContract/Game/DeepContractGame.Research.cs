using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DeepContract.Game.Company;
using DeepContract.Game.Core;
using DeepContract.Game.Creatures;
using DeepContract.Game.World;

namespace DeepContract.Game
{
    /// <summary>
    /// The heart of the survey: the bioscanner, research logs from Nereid's abandoned labs,
    /// and uploading what you found. Scans and logs live in the scanner's memory until you
    /// surface at the boat, where they upload automatically. Die first and they're lost.
    /// In co-op each diver carries their own scanner; uploads go to the host, whose profile
    /// the crew shares.
    /// </summary>
    public sealed partial class DeepContractGame
    {
        /// <summary>Discoveries waiting in this diver's scanner.</summary>
        private readonly List<ResearchEntry> _pending = new List<ResearchEntry>(16);
        private readonly List<string> _ordersDone = new List<string>(4);

        /// <summary>Testing aid: hold the scanner down.</summary>
        public static bool DebugScan;

        private Creature _scanTarget;
        private float _scanProgress, _scanLost;
        private float _unknownHintAt = -100f;

        /// <summary>Seconds of steady scanning a creature needs.</summary>
        private static float ScanSeconds(Creature c) => c is Leviathan ? 4f : c.Def.Kind == CreatureKind.ReefShiver ? 1.6f : 2.4f;

        private static float ScanRange(Creature c) => c is Leviathan ? 70f : c.Def.Kind == CreatureKind.DriftBell ? 24f : 18f;

        /// <summary>Research a scan is worth: more for dangerous animals, far more for mutated strains.</summary>
        private static int ScanValue(CreatureKind kind, int strain)
        {
            var e = Bestiary.For(kind);
            int danger = e?.Danger ?? 2;
            float v = 25f + danger * 22f;
            v *= Strains.Get(strain).Worth;
            return (int)MathF.Round(v / 5f) * 5;
        }

        private void ClearPendingResearch()
        {
            _pending.Clear();
            _scanTarget = null;
            _scanProgress = 0f;
            _downloadingLab = null;
            _downloadProgress = 0f;
        }

        private bool PendingHas(byte type, int key)
        {
            for (int i = 0; i < _pending.Count; i++)
                if (_pending[i].Type == type && _pending[i].Key == key) return true;
            return false;
        }

        private int PendingValue
        {
            get
            {
                int v = 0;
                for (int i = 0; i < _pending.Count; i++) v += _pending[i].Value;
                return v;
            }
        }

        private void UpdateResearch(float dt, bool gameplay)
        {
            bool alive = !_oxygen.Dead;
            UpdateScanner(dt, gameplay && alive);
            UpdateLabTerminal(dt, gameplay && alive);

            // Surfacing at the boat uploads the scanner's memory.
            if (alive && _pending.Count > 0 && AtBoat) UploadResearch();
            if (!alive) return;
            var survey = _salvage.Run.Survey;
            if (IsClient)
            {
                // The host keeps the survey: tell it about new depth records now and then.
                if (_diver.Depth > _sentDepth + 5f) { _sentDepth = _diver.Depth; SendResearch(ResearchEntry.Depth, (int)_diver.Depth, 0); }
                return;
            }
            survey.Deepest = MathF.Max(survey.Deepest, _diver.Depth);
            _ordersTimer += dt;
            if (_ordersTimer > 1f) { _ordersTimer = 0f; AfterResearch(null, 0); }
        }

        private float _sentDepth, _ordersTimer;

        // ---------- The bioscanner ----------

        private void UpdateScanner(float dt, bool active)
        {
            Creature best = null;
            if (active && !_diver.Surfaced)
            {
                Vector3 eye = _camera.Position, fwd = _camera.Forward;
                float bestScore = float.MaxValue;
                foreach (var c in _creatures.All)
                {
                    if (!c.Detectable && c is not Leviathan) continue;
                    Vector3 d = c.HitCenter - eye;
                    float dist = c is Leviathan levi ? levi.DistanceTo(eye) : d.Length();
                    if (dist > ScanRange(c) || dist < 0.01f) continue;
                    float cos = Vector3.Dot(d / d.Length(), fwd);
                    float need = c is Leviathan ? 0.8f : dist < 4f ? 0.82f : 0.93f;
                    if (cos < need) continue;
                    float score = dist * (2f - cos);
                    if (score < bestScore) { bestScore = score; best = c; }
                }
            }

            // Unknown animals in view get a hint, now and then.
            if (best != null && !_input.ScanHeld && !Bestiary.Found(_state.Settings, best.Def.Kind) && _time - _unknownHintAt > 40f)
            {
                _unknownHintAt = _time;
                _state.ShowToast(Memos.UnknownLifeform);
            }

            bool scanning = active && (_input.ScanHeld || DebugScan) && !_diver.Surfaced;
            if (!scanning)
            {
                _scanProgress = MathF.Max(0f, _scanProgress - dt * 2f);
                if (_scanProgress <= 0f) _scanTarget = null;
            }
            else if (best == null)
            {
                _scanLost += dt;
                if (_scanLost > 0.5f) { _scanProgress = MathF.Max(0f, _scanProgress - dt); }
            }
            else
            {
                if (best != _scanTarget) { _scanTarget = best; _scanProgress = 0f; }
                _scanLost = 0f;
                _scanProgress += dt / ScanSeconds(best);
                // The scanner's chirping carries a little.
                if (_creatures != null) _prey.Prey.Noise = MathF.Max(_prey.Prey.Noise, 0.25f);
                if (_scanProgress >= 1f)
                {
                    CompleteScan(best);
                    _scanProgress = 0f;
                    _scanTarget = null;
                }
            }

            _state.Scanning = scanning;
            _state.ScanProgress = _scanTarget != null ? MathHelper.Clamp(_scanProgress, 0f, 1f) : 0f;
            Creature shown = _scanTarget ?? (scanning ? best : null);
            if (shown != null)
            {
                bool known = Bestiary.Found(_state.Settings, shown.Def.Kind);
                var e = Bestiary.For(shown.Def.Kind);
                _state.ScanLabel = known ? e.Name.ToUpperInvariant() : "UNKNOWN LIFEFORM";
                _state.ScanSub = shown.Strain != 0 && (known || _scanProgress > 0.5f)
                    ? $"{Strains.Get(shown.Strain).Name} · {Strains.Get(shown.Strain).Code}"
                    : known ? e.Filed : "Hold to scan";
                _state.ScanStrain = shown.Strain;
                int dist = (int)Vector3.Distance(shown.HitCenter, _camera.Position);
                _state.ScanDist = dist;
            }
            else
            {
                _state.ScanLabel = scanning ? "NO TARGET" : "";
                _state.ScanSub = scanning ? "Aim at a creature" : "";
                _state.ScanStrain = 0;
            }
        }

        private void CompleteScan(Creature c)
        {
            CreatureKind kind = c.Def.Kind;
            int strain = c.Strain;
            var e = Bestiary.For(kind);
            bool firstEver = Bestiary.Discover(_state.Settings, kind);
            bool newStrain = strain != 0 && Bestiary.DiscoverStrain(_state.Settings, kind, strain);
            if (firstEver || newStrain) { _state.SaveSettings(); _state.BestiaryChanged++; }

            int key = DailySurvey.ScanKey(kind, strain);
            string name = strain != 0 ? $"{e.Name} ({Strains.Get(strain).Name})" : e.Name;
            if (_salvage.Run.Survey.Scanned.Contains(key) || PendingHas(ResearchEntry.Scan, key))
            {
                PlaySfx(Audio.SfxId.Buy);
                _state.ShowToast($"{name}: {Memos.ScanDuplicate}");
                return;
            }
            int value = ScanValue(kind, strain);
            if (firstEver) value += value / 2;
            _pending.Add(new ResearchEntry { Type = ResearchEntry.Scan, Key = key, Value = value });
            PlaySfx(Audio.SfxId.Deposit);
            string lead = firstEver ? "NEW SPECIES" : newStrain ? "NEW STRAIN" : "SCANNED";
            _state.ShowToast($"{lead}: {name} · +{value} RP in scanner memory. Upload it at the boat.");
        }

        private static void PlaySfx(Audio.SfxId id) => Audio.Sfx.Play(id, 0.7f);

        // ---------- Research logs in the labs ----------

        private Wreck _labTarget, _downloadingLab;
        private float _downloadProgress;
        private const float DownloadSeconds = 3f;

        private void UpdateLabTerminal(float dt, bool active)
        {
            _labTarget = null;
            if (active && !_diver.Surfaced)
            {
                Vector3 eye = _camera.Position, fwd = _camera.Forward;
                foreach (var w in _world.Wrecks)
                {
                    if (!w.IsLab) continue;
                    Vector3 t = w.ToWorld(w.TerminalLocal);
                    Vector3 d = t - eye;
                    float dist = d.Length();
                    if (dist > 2.8f) continue;
                    if (dist > 0.5f && Vector3.Dot(d / dist, fwd) < 0.5f) continue;
                    _labTarget = w;
                    break;
                }
                // Entering a lab counts towards today's orders (host decides in co-op, via the survey).
                foreach (var w in _world.Wrecks)
                {
                    if (!w.IsLab || !w.Contains(_diver.Position, -0.5f)) continue;
                    if (_labsVisited.Add(w.LabId)) OnEnterLab(w);
                }
            }

            if (_labTarget != null)
            {
                bool done = _salvage.Run.Survey.Logs.Contains(_labTarget.LabId) || PendingHas(ResearchEntry.Log, _labTarget.LabId);
                _state.LabPrompt = done
                    ? $"{_labTarget.Name} terminal · log already recovered"
                    : $"Download research log · {_labTarget.Name}";
                _salvage.InteractBlocked = true;
                if (!done && _input.InteractPressed) { _downloadingLab = _labTarget; _downloadProgress = 0f; }
                else if (done && _input.InteractPressed) _state.ShowToast(Memos.LogAlready);
            }
            else _state.LabPrompt = "";

            if (_downloadingLab != null)
            {
                if (_labTarget != _downloadingLab) { _downloadingLab = null; _downloadProgress = 0f; }
                else
                {
                    _downloadProgress += dt / DownloadSeconds;
                    if (_downloadProgress >= 1f)
                    {
                        RecoverLog(_downloadingLab);
                        _downloadingLab = null;
                        _downloadProgress = 0f;
                    }
                }
            }
            _state.DownloadProgress = _downloadingLab != null ? _downloadProgress : 0f;
        }

        private readonly HashSet<int> _labsVisited = new HashSet<int>();

        private void OnEnterLab(Wreck w)
        {
            _state.ShowToast($"{w.Name}. {LabLore.Plaque(w.LogIndex)}");
            if (IsClient) { SendResearch(ResearchEntry.Lab, w.LabId, 0); return; }
            if (_salvage.Run.Survey.LabsEntered.Add(w.LabId)) AfterResearch(null, 0);
        }

        private void RecoverLog(Wreck w)
        {
            int log = w.LogIndex;
            if (LabLore.Unlock(_state.Settings, log)) { _state.SaveSettings(); _state.ArchiveChanged++; }
            int value = 70 + (int)(WorldLayout.SmoothStep(0f, WorldLayout.AbyssStartX, WorldLayout.ProfileX(w.Position.X, w.Position.Z)) * 90f);
            value = (int)MathF.Round(value / 5f) * 5;
            _pending.Add(new ResearchEntry { Type = ResearchEntry.Log, Key = w.LabId, Value = value });
            PlaySfx(Audio.SfxId.Deposit);
            _state.ShowToast($"LOG RECOVERED: \"{LabLore.Get(log).Title}\" · +{value} RP in scanner memory. Read it in the Archive.");
        }

        // ---------- Uploading ----------

        /// <summary>Hands the scanner's memory to Nereid (the host in co-op).</summary>
        private void UploadResearch()
        {
            if (_pending.Count == 0) return;
            if (IsClient)
            {
                foreach (var e in _pending) SendResearch(e.Type, e.Key, e.Value);
                _state.ShowToast($"Scanner uploaded to the crew's survey: {_pending.Count} discover{(_pending.Count == 1 ? "y" : "ies")}.");
                _pending.Clear();
                return;
            }
            int total = 0, count = 0;
            foreach (var e in _pending)
            {
                int paid = BankEntry(e);
                if (paid > 0) { total += paid; count++; }
            }
            _pending.Clear();
            AfterResearch(Coop ? _players[_mySlot].Name : null, total, count);
        }

        /// <summary>Host / single player: adds one discovery to today's survey. Returns the research paid.</summary>
        private int BankEntry(ResearchEntry e)
        {
            var survey = _salvage.Run.Survey;
            bool fresh = e.Type == ResearchEntry.Scan ? survey.Scanned.Add(e.Key) : survey.Logs.Add(e.Key);
            if (!fresh) return 0;
            int value = Math.Clamp(e.Value, 0, 2000);
            _salvage.Run.Earn(value);
            return value;
        }

        /// <summary>After research is banked: orders, announcements, saving.</summary>
        private void AfterResearch(string who, int total, int count = 0)
        {
            _ordersDone.Clear();
            int bonus = _salvage.Run.CompleteOrders(_ordersDone);
            if (total > 0)
            {
                string text = $"{(who != null ? who + " uploaded " : "Uploaded ")}{count} discover{(count == 1 ? "y" : "ies")} to Nereid. +{total} RP.";
                if (Coop) Announce(text); else _state.ShowToast(text);
            }
            foreach (string o in _ordersDone)
            {
                string text = $"SURVEY ORDER COMPLETE: {o}.";
                if (Coop) Announce(text); else _state.ShowToast(text, urgent: false);
            }
            if (bonus > 0)
            {
                string text = $"Order bonus +{bonus} RP.{(_salvage.Run.Survey.AllDone ? " Every order filled today. Recovery Division is almost pleased." : "")}";
                if (Coop) Announce(text); else _state.ShowToast(text);
            }
            if (total > 0 || bonus > 0) SaveProfile();
        }

        /// <summary>Host: a crew member's upload or lab visit arrived.</summary>
        private void HostResearch(string who, byte type, int key, int value)
        {
            if (type == ResearchEntry.Lab)
            {
                if (_salvage.Run.Survey.LabsEntered.Add(key)) AfterResearch(null, 0);
                return;
            }
            if (type == ResearchEntry.Depth)
            {
                _salvage.Run.Survey.Deepest = MathF.Max(_salvage.Run.Survey.Deepest, Math.Clamp(key, 0, 2000));
                return;
            }
            int paid = BankEntry(new ResearchEntry { Type = type, Key = key, Value = value });
            if (paid > 0) AfterResearch(who, paid, 1);
        }

        /// <summary>Today's orders for the HUD, the field station and the title screen.</summary>
        private void PublishOrders()
        {
            var s = _salvage.Run.Survey;
            int n = Math.Min(s.Orders.Count, GameStateService.MaxOrders);
            _state.OrderCount = n;
            for (int i = 0; i < n; i++)
            {
                var o = s.Orders[i];
                _state.OrderText[i] = o.Text;
                _state.OrderGoal[i] = o.Goal;
                _state.OrderProgress[i] = Math.Min(o.Progress, o.Goal);
                _state.OrderReward[i] = o.Reward;
            }
            _state.TargetName = s.Target?.Name ?? "";
            _state.PendingResearch = PendingValue;
            _state.PendingCount = _pending.Count;
            _state.ResearchToday = s.ResearchToday;
        }
    }
}
