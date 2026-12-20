using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DeepContract.Game.Company;
using DeepContract.Game.Core;
using DeepContract.Game.Input;
using DeepContract.Game.Loot;
using DeepContract.Game.Oxygen;
using DeepContract.Game.Player;
using DeepContract.Game.Rendering;
using DeepContract.Game.World;

namespace DeepContract.Game
{
    /// <summary>
    /// The expedition loop: title screen → Play (solo or co-op) → dive in today's ocean for
    /// as long as you like → end the expedition at the field station for a report → dive
    /// again or go back to the title. The ocean is generated from the date, so it's new
    /// every day. Also pausing, and saving the diver's profile.
    /// </summary>
    public sealed partial class DeepContractGame
    {
        private readonly Shift _shift = new Shift();
        private bool _padPaused;
        private float _loadDelay;
        private Action _afterLoad;
        private RunSave _save;

        /// <summary>True while the pause menu should be up (and the world frozen).</summary>
        private bool IsPaused =>
            _state.Phase == GamePhase.Diving && !_oxygen.Dead && !_state.OverlayOpen &&
            (_padPaused || _state.NeedsDeviceChoice ||
             (_input.ActiveDevice == InputDevice.KeyboardMouse && !_input.PointerLocked && !NoAutoPause));

        // ---------- Start-up ----------

        /// <summary>Loads the profile and builds today's ocean behind the title screen.</summary>
        private void BootWorld()
        {
            _state.BestRuns = _state.Store?.LoadBestRuns() ?? new List<RunRecord>();
            LoadProfile();
            BuildSite(_salvage.Run.Survey.Seed, first: true);
            ApplyCollected();
            _state.Phase = GamePhase.Menu;
            PublishProfile();
        }

        /// <summary>Reads the saved profile into the run (or starts a new diver), and rolls the survey over to today.</summary>
        private void LoadProfile()
        {
            _save = _state.Store?.LoadRun();
            var run = _salvage.Run;
            run.Reset(0);
            run.Survey = DailySurvey.For(DailySurvey.TodayKey());
            if (_save != null) ApplySaveToRun(_save);
            run.SiteSeed = run.Survey.Seed;
        }

        /// <summary>A new UTC day has started since the ocean was built: tomorrow is today.</summary>
        private bool OceanIsStale => _salvage.Run.Survey.Date != DailySurvey.TodayKey();

        /// <summary>Builds (or rebuilds) the world, finds and creatures for a dive site.</summary>
        private void BuildSite(int seed, bool first = false)
        {
            if (first || seed != _state.WorldSeed)
            {
                _world?.Dispose();
                _state.WorldSeed = seed;
                _world = new GameWorld(seed);
                ClearChart();
                _world.Build(GraphicsDevice, QualityProfile.For(_state.Settings.Quality).DrawDistance + 30f);
                if (first) _renderer = new WorldRenderer(GraphicsDevice, _world);
                else _renderer.SetWorld(_world);
                _current = _world;
            }

            _salvage.NewSite(seed, _world);
            ResetSurvey();
            _labsVisited.Clear();
            _sentDepth = 0f;
            _renderer.SetItems(_salvage.Items);
            _creatureSeed = seed;
            _creatures.Reset(seed, _world, _allPrey, _salvage.Run.Danger);
            _renderer.SetCreatures(_creatures);
            Console.WriteLine($"Ocean {seed} (survey #{_salvage.Run.Survey.Number}, {_salvage.Run.Survey.Date}): {_world.Chunks.Count} chunks built around the boat, {_world.Vents.Vents.Count} air vents and {_world.Wrecks.Count} wrecks and labs so far.");
        }

        /// <summary>Finds already catalogued today stay catalogued after a reload.</summary>
        private void ApplyCollected()
        {
            if (_save != null && _save.SurveyDate == _salvage.Run.Survey.Date)
                _salvage.MarkCollected(_save.CollectedItemIds);
        }

        /// <summary>Shows "loading" for a moment (so the UI can paint it), then runs the slow work.</summary>
        private void Load(string message, Action work)
        {
            _state.Phase = GamePhase.Loading;
            _state.LoadingMessage = message;
            _state.TerminalOpen = false; _state.HubPanel = "";
            _loadDelay = 0.25f;
            _afterLoad = work;
        }

        // ---------- Commands from the UI ----------

        private void ProcessCommand()
        {
            string cmd = _state.Command;
            if (cmd.Length == 0) return;
            _state.Command = "";
            if (cmd.StartsWith("coop-join:")) { JoinSession(cmd.Substring(10)); return; }
            // Crew members follow the host: the expedition's decisions aren't theirs to make.
            if (IsClient && cmd is "play" or "coop-start" or "report-dive") return;
            switch (cmd)
            {
                case "coop-host": HostSession(); break;
                case "coop-start": StartExpedition(); break;
                case "coop-leave": LeaveSession(null); break;
                case "play": StartExpedition(); break;
                case "resume":
                    _padPaused = false;
                    BrowserInput.RequestLock();
                    break;
                case "quit-to-menu":
                    if (Coop) LeaveSession(null);
                    else QuitToMenu();
                    break;
                case "report-dive": StartDive(); break;
                case "report-menu":
                    if (Coop) LeaveSession(null);
                    else QuitToMenu();
                    break;
                case "respawn": _state.RespawnRequested = true; break;
                case "end-expedition":
                    if (_state.Phase == GamePhase.Diving && !IsClient) EndExpedition(Coop ? _players[_mySlot].Name : null);
                    break;
                case "reset-profile": ResetProfile(); break;
            }
        }

        /// <summary>Play: today's ocean (charted afresh if the date has changed), then into the water.</summary>
        private void StartExpedition()
        {
            if (OceanIsStale || _salvage.Run.Survey.Seed != _state.WorldSeed)
            {
                LoadProfile();
                Load($"Charting today's ocean · survey #{_salvage.Run.Survey.Number}…", () =>
                {
                    BuildSite(_salvage.Run.Survey.Seed);
                    ApplyCollected();
                    RestoreTools();
                    StartDive();
                });
                return;
            }
            Load("Kitting up…", () =>
            {
                RestoreTools();
                StartDive();
            });
        }

        /// <summary>Puts the tools saved with the profile back into the diver's hands (if they're empty-handed).</summary>
        private void RestoreTools()
        {
            if (_save == null || IsClient) return;
            for (int i = 0; i < Inventory.SlotCount; i++) if (_salvage.Inventory[i] != null) return;
            _salvage.RefreshBelt();
            foreach (var t in _save.Tools)
            {
                try
                {
                    WorldItem tool = _salvage.Items.CreateTool(ItemCatalog.Get(t.Id));
                    tool.Charge = t.Charge;
                    tool.Holder = _mySlot;
                    if (!_salvage.Inventory.TryAdd(tool)) { tool.State = ItemState.Deposited; tool.Holder = -1; }
                }
                catch (ArgumentException) { }
            }
            _salvage.ItemsDirty = true;
        }

        private void QuitToMenu()
        {
            if (!IsClient && _state.Phase == GamePhase.Diving) SaveProfile();
            _padPaused = false;
            _state.TerminalOpen = false; _state.HubPanel = "";
            _state.Phase = GamePhase.Menu;
            _state.Paused = false;
            ClearPendingResearch();
            PublishProfile();
        }

        /// <summary>Wipes the profile: a brand-new diver (settings and the bestiary stay).</summary>
        private void ResetProfile()
        {
            if (Coop) return;
            _state.Store?.DeleteRun();
            _save = null;
            _salvage.ResetRun();
            LoadProfile();
            _salvage.NewSite(_salvage.Run.Survey.Seed, _world);
            _renderer.SetItems(_salvage.Items);
            PublishProfile();
            _state.MenuNotice = "Profile reset. Welcome to Nereid Recovery Division, new hire.";
        }

        // ---------- Dives ----------

        /// <summary>Into the water: diver on deck with a full tank, vents full, creatures placed afresh.</summary>
        private void StartDive()
        {
            var run = _salvage.Run;
            _world.Vents.RefillAll();
            run.Expeditions++;
            _creatureSeed = run.Survey.Seed + run.Expeditions * 101;
            ResetZonesReached();
            _creatures.Reset(_creatureSeed, _world, _allPrey, run.Danger);
            Respawn();
            for (int i = 0; i < _players.Length; i++) { _players[i].HasState = false; _players[i].DeadFor = 0f; }
            _shift.Reset();
            _padPaused = false;
            _diveResearchStart = run.TotalEarned;
            _diveDeathsStart = run.Deaths;
            _diveDeepest = 0f;
            _state.Phase = GamePhase.Diving;
            _state.ShiftNotStarted = true;
            _state.MapOpen = false;
            _state.TerminalOpen = false; _state.HubPanel = "";
            _state.ShowToast($"Survey #{run.Survey.Number}. {Memos.Pick(Memos.DayStart, _memoCounter++)}");
            SaveProfile();
            BroadcastSite();
        }

        private int _diveResearchStart, _diveDeathsStart;
        private float _diveDeepest;

        /// <summary>The diver is at the boat (surfaced, close by).</summary>
        private bool AtBoat => _diver.Surfaced && _world.Boat.DistanceTo(_diver.Position) < 8f;

        private void UpdateShift(float dt)
        {
            if (_oxygen.Dead) return;
            _shift.Update(dt);
            _diveDeepest = MathF.Max(_diveDeepest, _diver.Depth);
        }

        /// <summary>
        /// Ends the expedition (from the field station): finds in the hands of divers at the
        /// boat are catalogued, scanner memory is uploaded, and everyone gets the report.
        /// </summary>
        private void EndExpedition(string by)
        {
            var run = _salvage.Run;
            string extra = "";
            if (Coop)
            {
                int handed = CollectCrewHands();
                if (handed > 0) extra += $" Finds in hand catalogued: +{handed} RP.";
            }
            else if (!_oxygen.Dead && AtBoat)
            {
                int handed = _salvage.CollectHands();
                if (handed > 0) extra += $" Finds in hand catalogued: +{handed} RP.";
            }
            UploadResearch();
            int basket = _salvage.RecoverBasket();
            if (basket > 0) extra += $" The winch hauled the basket in: +{basket} RP.";

            _state.TerminalOpen = false; _state.HubPanel = "";
            _state.DayEndTitle = by == null ? "Expedition complete" : $"{by} ended the expedition";
            int deaths = run.Deaths - _diveDeathsStart;
            int minutes = Math.Max(1, (int)MathF.Round(_shift.Elapsed / 60f));
            _state.DayEndReason = FormattableString.Invariant($"{minutes} minute{(minutes == 1 ? "" : "s")} out · deepest {_diveDeepest:0} m · {(deaths == 0 ? "no incidents" : deaths == 1 ? "1 incident" : deaths + " incidents")}.{extra}");
            _state.EarnedToday = run.TotalEarned - _diveResearchStart;
            _state.DayEndMemo = Memos.Pick(Memos.ExpeditionEnd, _memoCounter++);
            _state.Phase = GamePhase.Report;
            _spectating = false;
            _state.Spectating = false;
            SaveProfile();
            BroadcastDayEnd();
        }

        /// <summary>Co-op end of expedition: finds in the hands of divers at the boat are catalogued; the rest sink.</summary>
        private int CollectCrewHands()
        {
            int value = 0;
            foreach (var it in _salvage.Items.Items)
            {
                if (it.State != ItemState.Carried || it.Holder < 0 || !it.Def.IsSalvage) continue;
                int h = it.Holder;
                bool me = h == _mySlot;
                Net.CoopPlayer p = _players[h];
                bool aboard = me ? !_oxygen.Dead && AtBoat : p.Active && p.HasState && p.Alive && p.AtBoat;
                if (aboard)
                {
                    it.State = ItemState.Deposited;
                    it.Holder = -1;
                    value += it.Value + _salvage.Run.Deposit(it);
                }
                else
                {
                    _salvage.Items.Drop(it, me ? _diver.Position : p.DrawPos, 0f);
                    it.Holder = -1;
                }
            }
            _salvage.SyncHands(_ => false);
            _salvage.ItemsDirty = true;
            return value;
        }

        // ---------- The profile ----------

        private void SaveProfile()
        {
            if (IsClient) return; // in co-op the crew dives on the host's profile
            var run = _salvage.Run;
            var s = run.Survey;
            var save = new RunSave
            {
                Credits = run.Credits,
                TotalEarned = run.TotalEarned,
                DaysDived = run.DaysDived,
                Deaths = run.Deaths,
                Deepest = run.Deepest,
                Expeditions = run.Expeditions,
                StartedOn = run.StartedOn,
                SurveyDate = s.Date,
                Scanned = new List<int>(s.Scanned),
                Logs = new List<int>(s.Logs),
                LabsEntered = new List<int>(s.LabsEntered),
                SurveyDeepest = s.Deepest,
                ResearchToday = s.ResearchToday,
                TargetsDeposited = s.TargetsDeposited,
                CollectedItemIds = _salvage.CollectedIds(),
            };
            for (int i = 0; i < ShopCatalog.All.Length; i++)
                if (run.Owned[i]) save.Owned.Add(ShopCatalog.All[i].Id);
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                WorldItem it = _salvage.Inventory[i];
                if (it != null && !it.Def.IsSalvage && it.Def.Tool != ToolKind.Basket)
                    save.Tools.Add(new SavedTool { Id = it.Def.Id, Charge = it.Charge });
            }
            _state.Store?.SaveRun(save);
            _save = save;
            RecordDay();
            PublishProfile();
        }

        private void ApplySaveToRun(RunSave s)
        {
            var run = _salvage.Run;
            run.Credits = s.Credits;
            run.TotalEarned = s.TotalEarned;
            run.DaysDived = s.DaysDived;
            run.Deaths = s.Deaths;
            run.Deepest = s.Deepest;
            run.Expeditions = s.Expeditions;
            run.StartedOn = s.StartedOn;
            Array.Clear(run.Owned);
            foreach (string id in s.Owned)
            {
                int i = ShopCatalog.IndexOf(id);
                if (i >= 0) run.Owned[i] = true;
            }
            var survey = run.Survey;
            if (s.SurveyDate == survey.Date)
            {
                foreach (int k in s.Scanned) survey.Scanned.Add(k);
                foreach (int k in s.Logs) survey.Logs.Add(k);
                foreach (int k in s.LabsEntered) survey.LabsEntered.Add(k);
                survey.Deepest = s.SurveyDeepest;
                survey.ResearchToday = s.ResearchToday;
                survey.TargetsDeposited = s.TargetsDeposited;
                survey.Refresh(null); // orders already paid for stay done
            }
            else run.DaysDived++; // a new day of diving
        }

        /// <summary>Adds (or updates) today's line in the survey log.</summary>
        private void RecordDay()
        {
            var s = _salvage.Run.Survey;
            if (s.ResearchToday <= 0 && s.Scanned.Count == 0) return;
            var list = _state.BestRuns;
            RunRecord rec = list.Find(r => r.Date == s.Date);
            if (rec == null)
            {
                rec = new RunRecord { Date = s.Date };
                list.Add(rec);
            }
            int orders = 0;
            foreach (var o in s.Orders) if (o.Done) orders++;
            var species = new HashSet<int>();
            foreach (int k in s.Scanned) species.Add(k / 8);
            rec.Survey = s.Number;
            rec.Research = s.ResearchToday;
            rec.Orders = orders;
            rec.Species = species.Count;
            rec.Deepest = (int)MathF.Round(s.Deepest);
            rec.Note = Coop ? "co-op" : "";
            list.Sort((a, b) => string.CompareOrdinal(b.Date, a.Date));
            if (list.Count > 30) list.RemoveRange(30, list.Count - 30);
            _state.Store?.SaveBestRuns(list);
        }

        /// <summary>Profile figures the title screen shows.</summary>
        private void PublishProfile()
        {
            var run = _salvage.Run;
            _state.HasSave = _save != null;
            _state.Credits = run.Credits;
            _state.SurveyNumber = run.Survey.Number;
            _state.SurveyDate = run.Survey.Date;
            _state.SaveSummary = _save == null ? "New diver · 150 RP to start"
                : $"{run.Credits} RP · {run.DaysDived} day{(run.DaysDived == 1 ? "" : "s")} surveyed · deepest {run.Deepest:0} m";
            _state.ProfileDays = run.DaysDived;
            _state.ProfileExpeditions = run.Expeditions;
            _state.ProfileDeaths = run.Deaths;
            _state.ProfileDeepest = run.Deepest;
            _state.ProfileSpecies = Bestiary.FoundCount(_state.Settings);
            _state.ProfileStrains = Bestiary.StrainCount(_state.Settings);
            _state.ProfileLogs = LabLore.FoundCount(_state.Settings);
            PublishOrders();
        }

        // ---------- Menus ----------

        /// <summary>Behind the title screen and summaries: a slow orbit around the boat.</summary>
        private void UpdateMenuCamera()
        {
            // Reduced motion: a still shot from the same spot.
            float a = (_state.Settings.ReduceMotion ? 0f : _time * 0.05f) + 2.2f;
            Vector3 target = _world.Boat.Position + new Vector3(-4f, 2.2f, 0f);
            Vector3 pos = _world.Boat.Position + new Vector3(MathF.Cos(a) * 36f - 4f, 5.5f, MathF.Sin(a) * 36f);
            Vector3 d = Vector3.Normalize(target - pos);
            _camera.Position = pos;
            _camera.Yaw = MathF.Atan2(d.X, -d.Z);
            _camera.Pitch = MathF.Asin(d.Y);
            _camera.Roll = 0f;
        }

        /// <summary>Menu navigation from keyboard / controller, counted for the UI to consume.</summary>
        private void PublishNav()
        {
            if (_input.MenuUp) _state.NavUp++;
            if (_input.MenuDown) _state.NavDown++;
            if (_input.MenuLeft) _state.NavLeft++;
            if (_input.MenuRight) _state.NavRight++;
            if (_input.MenuSelect) _state.NavSelect++;
            if (_input.MenuClose) _state.NavBack++;
        }
    }
}
