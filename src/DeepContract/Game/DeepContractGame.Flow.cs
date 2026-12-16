using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DeepContract.Game.Company;
using DeepContract.Game.Core;
using DeepContract.Game.Input;
using DeepContract.Game.Loot;
using DeepContract.Game.Net;
using DeepContract.Game.Oxygen;
using DeepContract.Game.Player;
using DeepContract.Game.Rendering;
using DeepContract.Game.World;

namespace DeepContract.Game
{
    /// <summary>
    /// The run loop: title screen → day 1..3 of a contract → end-of-day summaries →
    /// the contract review → a harder contract at a new site, or being let go.
    /// Also pausing, saving at the start of each day, and the best-runs table.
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
            _state.Phase == GamePhase.Diving && !_oxygen.Dead && !_state.TerminalOpen &&
            (_padPaused || _state.NeedsDeviceChoice ||
             (_input.ActiveDevice == InputDevice.KeyboardMouse && !_input.PointerLocked && !NoAutoPause));

        // ---------- Start-up ----------

        /// <summary>Builds the site shown behind the title screen: the saved run's site if there is one.</summary>
        private void BootWorld()
        {
            _save = _state.Store?.LoadRun();
            _state.BestRuns = _state.Store?.LoadBestRuns() ?? new List<RunRecord>();
            int seed = _save?.SiteSeed ?? NewSeed();
            _salvage.Run.Reset(seed);
            if (_save != null) ApplySaveToRun(_save);
            BuildSite(seed, first: true);
            _state.Phase = GamePhase.Menu;
            RefreshSaveSummary();
        }

        private static int NewSeed() => (int)(Environment.TickCount64 & 0x7fffffff) ^ 0x2A1B3C;

        /// <summary>Builds (or rebuilds) the world, salvage and creatures for a dive site.</summary>
        private void BuildSite(int seed, bool first = false)
        {
            // The same site (e.g. Continue from the title screen) doesn't need rebuilding.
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
            _renderer.SetItems(_salvage.Items);
            _creatureSeed = seed;
            _creatures.Reset(seed, _world, _allPrey, _salvage.Run.Contract.Number);
            _renderer.SetCreatures(_creatures);
            Console.WriteLine($"Dive site {seed}: {_world.Chunks.Count} chunks built around the boat, {_world.Vents.Vents.Count} air vents and {_world.Wrecks.Count} wrecks so far. The rest appears as divers explore.");
        }

        /// <summary>Shows "loading" for a moment (so the UI can paint it), then runs the slow work.</summary>
        private void Load(string message, Action work)
        {
            _state.Phase = GamePhase.Loading;
            _state.LoadingMessage = message;
            _state.TerminalOpen = false;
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
            // Crew members follow the host: the run's decisions aren't theirs to make.
            if (IsClient && cmd is "new-run" or "continue" or "day-continue" or "review-continue" or "coop-new" or "coop-continue") return;
            switch (cmd)
            {
                case "coop-host": HostSession(); break;
                case "coop-new": StartNewRun(); break;
                case "coop-continue": ContinueRun(); break;
                case "coop-leave": LeaveSession(null); break;
                case "new-run": StartNewRun(); break;
                case "continue": ContinueRun(); break;
                case "resume":
                    _padPaused = false;
                    BrowserInput.RequestLock();
                    break;
                case "quit-to-menu":
                    if (Coop) LeaveSession(null);
                    else QuitToMenu();
                    break;
                case "day-continue": AfterDayEnd(); break;
                case "review-continue": AfterReview(); break;
                case "respawn": _state.RespawnRequested = true; break;
            }
        }

        private void StartNewRun()
        {
            _state.Store?.DeleteRun();
            _save = null;
            int seed = NewSeed();
            _salvage.Run.Reset(seed);
            _salvage.ResetRun();
            _state.NewRecordIndex = -1;
            Load("Charting a new dive site…", () =>
            {
                BuildSite(seed);
                StartDay();
            });
        }

        private void ContinueRun()
        {
            RunSave save = _save ?? _state.Store?.LoadRun();
            if (save == null) { StartNewRun(); return; }
            _state.NewRecordIndex = -1;
            Load("Returning to the dive site…", () =>
            {
                _salvage.Run.Reset(save.SiteSeed);
                _salvage.ResetRun();
                ApplySaveToRun(save);
                BuildSite(save.SiteSeed);
                // Item ids changed in version 3 (more salvage per region), so older lists no longer match.
                if (save.Version >= 4) _salvage.MarkCollected(save.CollectedItemIds);
                _salvage.RefreshBelt();
                foreach (var t in save.Tools)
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
                StartDay(save: false);
            });
        }

        private void QuitToMenu()
        {
            _padPaused = false;
            _state.TerminalOpen = false;
            _state.Phase = GamePhase.Menu;
            _state.Paused = false;
            _save = _state.Store?.LoadRun();
            RefreshSaveSummary();
        }

        // ---------- Days ----------

        /// <summary>Morning: diver at the boat with a full tank, vents full, creatures reset, clock at 06:00.</summary>
        private void StartDay(bool save = true)
        {
            var run = _salvage.Run;
            _world.Vents.RefillAll();
            _creatureSeed = run.SiteSeed + run.Contract.Day * 101;
            ResetZonesReached();
            run.CourseChoice = Course.DefaultChoice(run.SiteSeed);
            _creatures.Reset(_creatureSeed, _world, _allPrey, run.Contract.Number);
            Respawn();
            // Everyone's back from the dead for the new day.
            for (int i = 0; i < _players.Length; i++) { _players[i].HasState = false; _players[i].DeadFor = 0f; }
            _allDeadFor = 0f;
            _shift.Reset();
            _padPaused = false;
            run.EarnedAtDayStart = run.TotalEarned;
            _state.Phase = GamePhase.Diving;
            _state.ShiftNotStarted = true;
            _state.MapOpen = false;
            _state.TerminalOpen = false;
            _state.ShowToast($"Day {run.Contract.Day} of {run.Contract.DaysTotal}. {Memos.Pick(Memos.DayStart, _memoCounter++)} The boat leaves at 18:00.");
            if (save) SaveRun();
            BroadcastSite();
        }

        /// <summary>The diver is at the boat (surfaced, close by).</summary>
        private bool AtBoat => _diver.Surfaced && _world.Boat.DistanceTo(_diver.Position) < 8f;

        private void UpdateShift(float dt)
        {
            if (_oxygen.Dead && !Coop) return;
            _shift.Update(dt);
            string warning = _shift.TakeWarning();
            if (warning != null && !_oxygen.Dead) _state.ShowToast(warning, urgent: _shift.Hour >= 17.5f);
            if (!_shift.Over) return;
            if (IsClient) return; // the host ends the day for everyone
            if (IsHost) { EndCoopShift(); return; }
            if (AtBoat) EndDay("Shift over", "You made the boat. The Company acknowledges your punctuality.");
            else _oxygen.Kill(DeathCause.LeftBehind);
        }

        /// <summary>Clocked out, shift over, or (in respawn mode) left behind: tally the day.</summary>
        private void EndDay(string title, string reason)
        {
            var run = _salvage.Run;
            string extra = "";
            if (Coop)
            {
                int handed = CollectCrewHands();
                if (handed > 0) extra += $" {Memos.AutoHandedIn} (${handed})";
            }
            else if (!_oxygen.Dead && AtBoat)
            {
                int handed = _salvage.CollectHands();
                if (handed > 0) extra += $" {Memos.AutoHandedIn} (${handed})";
            }
            int basket = _salvage.RecoverBasket();
            if (basket > 0) extra += $" {Memos.BasketRecovered} (${basket})";

            run.Contract.DaysLeft--;
            run.DaysDived++;
            if (run.Contract.QuotaMet && run.Contract.DaysLeft > 0) extra += $" {Memos.ClosedEarly(run.Contract.DaysLeft, run.Contract.EarlyBonus)}";
            _state.TerminalOpen = false;
            _state.DayEndTitle = title;
            _state.DayEndReason = reason + extra;
            _state.DayEndMemo = Memos.Pick(Memos.DayEnd, _memoCounter++);
            _state.EarnedToday = run.TotalEarned - run.EarnedAtDayStart;
            _state.DayEndDaysLeft = run.Contract.DaysLeft;
            _state.Phase = GamePhase.DayEnd;
            _spectating = false;
            _state.Spectating = false;
            BroadcastDayEnd();
        }

        /// <summary>Co-op, 18:00: the boat leaves with whoever is aboard.</summary>
        private void EndCoopShift()
        {
            var missing = new List<string>();
            var lost = new List<string>();
            for (int i = 0; i < _players.Length; i++)
            {
                CoopPlayer p = _players[i];
                if (!p.Active) continue;
                bool me = i == _mySlot;
                bool alive = me ? !_oxygen.Dead : p.HasState && p.Alive;
                bool aboard = me ? AtBoat : p.AtBoat;
                if (!alive) { lost.Add(p.Name); continue; }
                if (aboard) continue;
                missing.Add(p.Name);
                _salvage.Run.Deaths++;
            }
            string reason;
            if (missing.Count == 0 && lost.Count == 0)
                reason = "Everyone made the boat. The Company acknowledges your punctuality.";
            else
            {
                reason = "";
                if (lost.Count > 0) reason = $"Lost at sea: {string.Join(" and ", lost)}. Replacement divers have been issued at your expense. ";
                if (missing.Count > 0) reason += $"The boat left at 18:00 without {string.Join(" and ", missing)}. Collected the next morning. Invoice to follow.";
                reason = reason.TrimEnd();
            }
            EndDay("Shift over", reason);
        }

        /// <summary>Co-op end of day: salvage in the hands of divers at the boat is paid for; the rest sinks.</summary>
        private int CollectCrewHands()
        {
            int value = 0;
            foreach (var it in _salvage.Items.Items)
            {
                if (it.State != ItemState.Carried || it.Holder < 0 || !it.Def.IsSalvage) continue;
                int h = it.Holder;
                bool me = h == _mySlot;
                CoopPlayer p = _players[h];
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

        private void AfterDayEnd()
        {
            // Like a quota deadline: meet it and the contract closes that evening.
            if (_salvage.Run.Contract.ClosesTonight) BeginReview();
            else SailOn(null);
        }

        /// <summary>
        /// Overnight the boat sails to the course set at the helm: a new dive site for the
        /// next shift (new seabed, wrecks, salvage and creatures). The contract carries on.
        /// </summary>
        private void SailOn(string loading)
        {
            var run = _salvage.Run;
            CourseOption[] options = Course.Options(run.SiteSeed);
            CourseOption to = options[Math.Clamp(run.CourseChoice, 0, Course.Count - 1)];
            int seed = to.Site.Seed;
            run.SiteSeed = seed;
            Load(loading ?? $"Sailing {to.Heading} overnight to {to.Name}…", () =>
            {
                BuildSite(seed);
                StartDay();
            });
        }

        // ---------- Reviews ----------

        private void BeginReview()
        {
            var run = _salvage.Run;
            var c = run.Contract;
            string ending = null;
            _state.ReviewDeceased = false;
            if (c.QuotaMet)
            {
                float ratio = c.Quota > 0 ? c.Deposited / (float)c.Quota : 1f;
                int overtime = c.Overtime + c.EarlyBonus;
                run.Credits += overtime;
                run.TotalEarned += overtime;
                run.ContractsCompleted++;
                Contract next = Contract.For(c.Number + 1);
                _state.ReviewPassed = true;
                _state.ReviewRating = Memos.ReviewRating(ratio);
                _state.ReviewMemo = Memos.ReviewComment(ratio);
                _state.ReviewOvertime = overtime;
                _state.NextContractNumber = next.Number;
                _state.NextQuota = next.Quota;
                _state.NextTargetName = next.Target.Name + (next.TargetsRequired > 1 ? $" ×{next.TargetsRequired}" : "");
            }
            else
            {
                _state.ReviewPassed = false;
                _state.ReviewRating = "LET GO";
                _state.ReviewMemo = Memos.Pick(Memos.LetGoQuota, _memoCounter++);
                _state.ReviewOvertime = 0;
                ending = $"Let go: quota missed (${c.Deposited} of ${c.Quota})";
                EndRun(ending);
            }
            PublishRunStats();
            _state.Phase = GamePhase.Review;
            BroadcastReview(ending);
        }

        /// <summary>Single player, "death ends the run": straight to the termination letter.</summary>
        private void EndRunDeceased()
        {
            string how = _oxygen.Death switch
            {
                DeathCause.Crushed => "crushed",
                DeathCause.Eaten => "eaten",
                DeathCause.LeftBehind => "left behind",
                _ => "drowned",
            };
            _salvage.Run.DaysDived++; // the fatal day counts
            _state.ReviewPassed = false;
            _state.ReviewDeceased = true;
            _state.ReviewRating = "DECEASED";
            _state.ReviewMemo = Memos.Pick(Memos.LetGoDeceased, _memoCounter++);
            _state.ReviewOvertime = 0;
            EndRun($"Deceased: {how} on contract #{_salvage.Run.Contract.Number}, day {_salvage.Run.Contract.Day}");
            PublishRunStats();
            _state.Phase = GamePhase.Review;
        }

        private void AfterReview()
        {
            if (!_state.ReviewPassed)
            {
                if (Coop) LeaveSession(null);
                else QuitToMenu();
                return;
            }
            var run = _salvage.Run;
            run.Contract = Contract.For(run.Contract.Number + 1);
            SailOn(null);
        }

        /// <summary>The run is over: record it among the best runs and delete the save.</summary>
        private void EndRun(string ending)
        {
            var run = _salvage.Run;
            RecordRun(new RunRecord
            {
                Date = run.StartedOn,
                Earned = run.TotalEarned,
                ContractsCompleted = run.ContractsCompleted,
                DaysDived = run.DaysDived,
                Deepest = (int)MathF.Round(run.Deepest),
                Ending = Coop ? ending + " (co-op)" : ending,
            });
            // A crewmate's own solo save has nothing to do with the host's run.
            if (IsClient) return;
            _state.Store?.DeleteRun();
            _save = null;
            RefreshSaveSummary();
        }

        /// <summary>Adds a finished run to the best-runs table (top 10 by money earned).</summary>
        private void RecordRun(RunRecord record)
        {
            var list = _state.BestRuns;
            list.Add(record);
            list.Sort((a, b) => b.Earned != a.Earned ? b.Earned.CompareTo(a.Earned) : b.DaysDived.CompareTo(a.DaysDived));
            if (list.Count > 10) list.RemoveRange(10, list.Count - 10);
            _state.NewRecordIndex = list.IndexOf(record);
            _state.Store?.SaveBestRuns(list);
        }

        private void PublishRunStats()
        {
            var run = _salvage.Run;
            _state.RunEarned = run.TotalEarned;
            _state.RunContracts = run.ContractsCompleted;
            _state.RunDays = run.DaysDived;
            _state.RunDeaths = run.Deaths;
            _state.RunDeepest = (int)MathF.Round(run.Deepest);
        }

        // ---------- Saving ----------

        private void SaveRun()
        {
            if (IsClient) return; // the run is saved on the host's browser
            var run = _salvage.Run;
            var c = run.Contract;
            var save = new RunSave
            {
                SiteSeed = run.SiteSeed,
                ContractNumber = c.Number,
                Quota = c.Quota,
                DaysTotal = c.DaysTotal,
                DaysLeft = c.DaysLeft,
                Deposited = c.Deposited,
                TargetId = c.Target?.Id ?? "",
                TargetsRequired = c.TargetsRequired,
                TargetsDeposited = c.TargetsDeposited,
                TargetBonus = c.TargetBonus,
                Credits = run.Credits,
                TotalEarned = run.TotalEarned,
                CollectedItemIds = _salvage.CollectedIds(),
                ContractsCompleted = run.ContractsCompleted,
                DaysDived = run.DaysDived,
                Deaths = run.Deaths,
                Deepest = run.Deepest,
                StartedOn = run.StartedOn,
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
            RefreshSaveSummary();
        }

        private void ApplySaveToRun(RunSave s)
        {
            var run = _salvage.Run;
            var c = Contract.For(s.ContractNumber);
            c.Quota = s.Quota;
            c.DaysTotal = s.DaysTotal;
            c.DaysLeft = s.DaysLeft;
            c.Deposited = s.Deposited;
            try { c.Target = ItemCatalog.Get(s.TargetId); } catch (ArgumentException) { }
            c.TargetsRequired = s.TargetsRequired;
            c.TargetsDeposited = s.TargetsDeposited;
            c.TargetBonus = s.TargetBonus;
            run.Contract = c;
            run.Credits = s.Credits;
            run.TotalEarned = s.TotalEarned;
            run.SiteSeed = s.SiteSeed;
            run.ContractsCompleted = s.ContractsCompleted;
            run.DaysDived = s.DaysDived;
            run.Deaths = s.Deaths;
            run.Deepest = s.Deepest;
            run.StartedOn = s.StartedOn;
            Array.Clear(run.Owned);
            foreach (string id in s.Owned)
            {
                int i = ShopCatalog.IndexOf(id);
                if (i >= 0) run.Owned[i] = true;
            }
            // Saves from before the torch was sold: anyone with the battery upgrade keeps a torch.
            if (run.Owns("battery")) run.Owned[ShopCatalog.IndexOf("torch")] = true;
        }

        private void RefreshSaveSummary()
        {
            _state.HasSave = _save != null;
            _state.SaveSummary = _save == null ? ""
                : $"Contract #{_save.ContractNumber} · day {_save.DaysTotal - _save.DaysLeft + 1} of {_save.DaysTotal} · ${_save.Deposited} / ${_save.Quota} · ${_save.Credits} credits";
        }

        // ---------- Menus ----------

        /// <summary>Behind the title screen and summaries: a slow orbit around the boat.</summary>
        private void UpdateMenuCamera()
        {
            // Reduced motion: a still shot from the same spot.
            float a = (_state.Settings.ReduceMotion ? 0f : _time * 0.06f) + 2.2f;
            Vector3 target = _world.Boat.Position + new Vector3(-4f, 3.2f, 0f);
            Vector3 pos = _world.Boat.Position + new Vector3(MathF.Cos(a) * 40f - 4f, 8f, MathF.Sin(a) * 40f);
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
