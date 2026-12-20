using System;
using Microsoft.Xna.Framework;
using DeepContract.Game.Company;
using DeepContract.Game.Core;
using DeepContract.Game.Creatures;
using DeepContract.Game.Input;
using DeepContract.Game.Oxygen;
using DeepContract.Game.Player;
using DeepContract.Game.Rendering;
using DeepContract.Game.World;

namespace DeepContract.Game.Loot
{
    /// <summary>What pressing interact would do right now.</summary>
    public enum InteractKind { None, PickUp, Terminal, Deposit, BasketTake, BasketLoad, BasketSend, Helm, Station }

    /// <summary>
    /// The salvage loop: looking at things, picking up, dropping, using tools, handing
    /// salvage to the Company at the boat or via the winch basket, and buying gear.
    /// </summary>
    public sealed class SalvageSystem
    {
        /// <summary>The terminal screen on the boat (boat space).</summary>
        public static readonly Vector3 TerminalLocal = Boat.TerminalLocal;
        /// <summary>The salvage hatch by the stern ladder (boat space).</summary>
        public static readonly Vector3 DepositLocal = Boat.HatchLocal;

        private const float ReachItem = 3.2f;
        private const float ScooterDrainPerSecond = 1f / 90f;
        private const float ToolChargePerSecond = 0.15f;

        public readonly ItemManager Items = new ItemManager();
        public readonly Inventory Inventory = new Inventory();
        public RunState Run = new RunState();

        /// <summary>Co-op link to the host (null in single player).</summary>
        public ISalvageNet Net;
        /// <summary>Our crew slot (0 in single player and for the host).</summary>
        public int MySlot;
        /// <summary>Host: something about the items or the basket changed and the crew should hear.</summary>
        public bool ItemsDirty;
        private readonly int[] _ids = new int[Inventory.SlotCount];

        public InteractKind TargetKind { get; private set; }
        public WorldItem TargetItem { get; private set; }
        /// <summary>The hub station being looked at (with <see cref="InteractKind.Station"/>), or null.</summary>
        public Boat.HubStation TargetStation { get; private set; }
        /// <summary>A hub station that was just used, for the game to act on (then cleared).</summary>
        public Boat.HubStation UsedStation;
        /// <summary>Description of the current interaction (without the key), e.g. "Pick up Gold Bar · 312 RP · 12 kg".</summary>
        public string Prompt { get; private set; } = "";
        private long _promptKey = -1;

        /// <summary>Creatures and distractions the tools act on.</summary>
        public CreatureDirector Creatures;
        /// <summary>Set while interact is being used for something else (struggling free).</summary>
        public bool InteractBlocked;
        private const float SonarRechargePerSecond = 1f / 8f;
        private const float HarpoonReloadPerSecond = 0.5f;

        private GameStateService _state;
        private OxygenSystem _oxygen;
        private Torch _torch;

        public void Init(GameStateService state, OxygenSystem oxygen, Torch torch)
        {
            _state = state;
            _oxygen = oxygen;
            _torch = torch;
        }


        /// <summary>Runs every frame. <paramref name="active"/> is false while dead or in a menu.</summary>
        /// <summary>Tool-belt slots come from the shop (shared by the crew in co-op).</summary>
        public void RefreshBelt() => Inventory.BeltSlots = Run.Owns("belt2") ? 2 : Run.Owns("belt") ? 1 : 0;

        public void Update(float dt, bool active, InputManager input, DiverController diver, Camera camera, GameWorld world)
        {
            RefreshBelt();
            Items.Update(dt, world);
            // Only the host (or a solo diver) gets paid for a basket; crew members just watch it rise.
            if (Items.Basket.Update(dt, world.Seabed, world.Colliders, world.Boat) && (Net == null || Net.Authority))
                DeliverBasket();

            bool atBoat = diver.Surfaced && world.Boat.DistanceTo(diver.Position) < 6f;
            ChargeTools(dt, atBoat);

            diver.ScooterThrust = false;
            if (active)
            {
                if (input.SlotPressed >= 0) Inventory.Select(input.SlotPressed);
                if (input.SlotCycle != 0) Inventory.Cycle(input.SlotCycle);

                // Finds are catalogued the moment you step aboard: no need to find the stern hatch.
                if (diver.OnBoat && !_wasOnBoat && Inventory.SalvageCount > 0) HandIn();
                _wasOnBoat = diver.OnBoat;

                FindTarget(camera, world, diver);
                if (input.InteractPressed && !InteractBlocked) Interact(diver);
                if (input.DropPressed) DropActive(camera, diver);
                UseActive(dt, input, camera, diver);
            }
            else
            {
                TargetKind = InteractKind.None;
                TargetItem = null;
                SetPrompt(0, null);
            }
            diver.CarriedKg = Inventory.TotalKg;
            _handsAt = diver.Position - new Vector3(0f, 0.4f, 0f);
        }

        private Vector3 _handsAt;
        private bool _wasOnBoat;

        // ---------- Looking at things ----------

        private void FindTarget(Camera camera, GameWorld world, DiverController diver)
        {
            Vector3 eye = camera.Position, fwd = camera.Forward;
            InteractKind kind = InteractKind.None;
            WorldItem best = null;
            float bestScore = float.MaxValue;

            var items = Items.Items;
            for (int i = 0; i < items.Count; i++)
            {
                WorldItem it = items[i];
                if (it.State != ItemState.InWorld) continue;
                Consider(it.Center, ReachItem, 0.8f, InteractKind.PickUp, it);
            }

            Matrix boat = world.Boat.World;
            // The kiosk is outside the deckhouse: not usable through its wall from the cabin or the crew room.
            Vector3 eyeLocal = Vector3.Transform(eye, world.Boat.Inverse);
            bool indoors = Boat.InBelowDeck(eyeLocal.X, eyeLocal.Z);
            bool eyeBelow = eyeLocal.Y < Boat.MainDeck + 0.3f;
            if (!indoors)
                Consider(Vector3.Transform(TerminalLocal, boat), 3.6f, 0.55f, InteractKind.Terminal, null);
            Consider(Vector3.Transform(Boat.HelmLocal, boat), 2.6f, 0.6f, InteractKind.Helm, null);
            if (Inventory.SalvageCount > 0)
                Consider(Vector3.Transform(DepositLocal, boat), 4.2f, 0.4f, InteractKind.Deposit, null);
            Boat.HubStation station = null;
            if (diver.OnBoat)
                foreach (Boat.HubStation st in Boat.HubStations)
                {
                    // Not through the deck: crew-room stations from the cabin, or the other way.
                    if ((st.Local.Y < Boat.MainDeck - 0.2f) != eyeBelow) continue;
                    InteractKind before = kind;
                    float beforeScore = bestScore;
                    Consider(Vector3.Transform(st.Local, boat), st.Reach, 0.55f, InteractKind.Station, null);
                    if (bestScore != beforeScore && kind == InteractKind.Station) station = st;
                }

            Basket basket = Items.Basket;
            if (basket.Phase == BasketPhase.Home)
                Consider(basket.Center, 3.6f, 0.5f, InteractKind.BasketTake, null);
            else if (basket.AtDepth)
                Consider(basket.Center, 3.6f, 0.45f, Inventory.SalvageCount > 0 ? InteractKind.BasketLoad : InteractKind.BasketSend, null);
            if (kind == InteractKind.BasketSend && basket.Contents.Count == 0) kind = InteractKind.None;
            // Anywhere on deck counts: if you're aboard holding finds and not looking at anything else, catalogue them.
            if (kind == InteractKind.None && diver.OnBoat && Inventory.SalvageCount > 0) kind = InteractKind.Deposit;

            TargetKind = kind;
            TargetItem = best;
            TargetStation = kind == InteractKind.Station ? station : null;
            BuildPrompt();

            void Consider(Vector3 point, float reach, float minCos, InteractKind k, WorldItem item)
            {
                Vector3 d = point - eye;
                float dist = d.Length();
                if (dist > reach) return;
                float cos = dist < 0.4f ? 1f : Vector3.Dot(d / dist, fwd);
                if (cos < minCos) return;
                float score = dist * (2.2f - cos);
                if (score >= bestScore) return;
                bestScore = score;
                kind = k;
                best = item;
            }
        }

        private void BuildPrompt()
        {
            switch (TargetKind)
            {
                case InteractKind.PickUp:
                {
                    WorldItem it = TargetItem;
                    bool target = it.Def == Run.Survey.Target;
                    string text = it.Def.IsSalvage
                        ? $"Pick up {it.Def.Name} · {it.Value} RP · {it.Def.WeightKg:0.#} kg{(target ? " · RECOVERY ORDER" : "")}"
                        : $"Pick up {it.Def.Name} · {it.Def.WeightKg:0.#} kg";
                    SetPrompt(1 + it.Id * 16L, text);
                    break;
                }
                case InteractKind.Terminal: SetPrompt(2, "Use the Nereid field station"); break;
                case InteractKind.Helm: SetPrompt(7, "Read today's survey orders"); break;
                case InteractKind.Station:
                    SetPrompt(8 + Array.IndexOf(Boat.HubStations, TargetStation) * 16L, TargetStation.Prompt);
                    break;
                case InteractKind.Deposit:
                    SetPrompt(3 + (Inventory.SalvageValue + Inventory.SalvageCount * 1000000L) * 16L,
                        $"Catalogue finds · {Inventory.SalvageCount} item{(Inventory.SalvageCount == 1 ? "" : "s")} · {Inventory.SalvageValue} RP");
                    break;
                case InteractKind.BasketTake: SetPrompt(4, "Take the winch basket"); break;
                case InteractKind.BasketLoad: SetPrompt(5 + Inventory.SalvageCount * 16L, $"Load {Inventory.SalvageCount} item{(Inventory.SalvageCount == 1 ? "" : "s")} into the basket"); break;
                case InteractKind.BasketSend:
                    SetPrompt(6 + Items.Basket.Contents.Count * 16L, $"Send the basket up · {Items.Basket.Contents.Count} item{(Items.Basket.Contents.Count == 1 ? "" : "s")} · {Items.Basket.ContentsValue} RP");
                    break;
                default: SetPrompt(0, null); break;
            }
        }

        /// <summary>Only builds a new string when the prompt actually changes.</summary>
        private void SetPrompt(long key, string text)
        {
            if (key == _promptKey) return;
            _promptKey = key;
            Prompt = text ?? "";
        }

        // ---------- Doing things ----------

        private void Interact(DiverController diver)
        {
            switch (TargetKind)
            {
                case InteractKind.PickUp:
                    if (Net != null)
                    {
                        if (!Inventory.HasRoomFor(TargetItem)) { _state.ShowToast(Memos.HandsFull); return; }
                        Net.PickUp(TargetItem.Id);
                        Audio.Sfx.Play(Audio.SfxId.PickUp);
                        _promptKey = -1;
                        return;
                    }
                    if (!Inventory.TryAdd(TargetItem))
                    {
                        _state.ShowToast(Memos.HandsFull);
                        return;
                    }
                    Audio.Sfx.Play(Audio.SfxId.PickUp);
                    TargetItem.Holder = MySlot;
                    if (TargetItem.Def == Run.Survey.Target && TargetItem.Def.IsSalvage)
                        _state.ShowToast(Memos.TargetPickedUp);
                    _promptKey = -1;
                    break;

                case InteractKind.Terminal:
                    _state.TerminalOpen = true;
                    _state.TerminalMessage = "";
                    break;

                case InteractKind.Helm:
                    // The orders are pinned up by the helm: the station opens on its survey page.
                    _state.TerminalOpen = true;
                    _state.TerminalIndex = ShopCatalog.All.Length;
                    _state.TerminalMessage = "Today's survey orders are pinned up by the helm.";
                    break;

                case InteractKind.Station:
                    UsedStation = TargetStation;
                    break;

                case InteractKind.Deposit:
                    HandIn();
                    break;

                case InteractKind.BasketTake:
                    if (!Inventory.HasFreeSlot) { _state.ShowToast(Memos.HandsFull); return; }
                    if (Net != null) { Net.BasketTake(); return; }
                    Inventory.TryAdd(Items.Basket.Item);
                    Items.Basket.Phase = BasketPhase.Carried;
                    Items.Basket.Holder = MySlot;
                    break;

                case InteractKind.BasketLoad:
                    if (Net != null)
                    {
                        int n = TakeSalvage();
                        if (n > 0) Net.BasketLoad(_ids, n);
                        _promptKey = -1;
                        return;
                    }
                    for (int i = 0; i < Inventory.SlotCount; i++)
                    {
                        WorldItem it = Inventory[i];
                        if (it == null || !it.Def.IsSalvage) continue;
                        Inventory.Take(i);
                        it.State = ItemState.InBasket;
                        it.Holder = -1;
                        Items.Basket.Contents.Add(it);
                    }
                    _promptKey = -1;
                    break;

                case InteractKind.BasketSend:
                    if (Net != null) { Net.BasketSend(); return; }
                    Items.Basket.SendUp();
                    _state.ShowToast(Memos.BasketSent);
                    break;
            }
        }

        /// <summary>Co-op: takes all salvage out of your hands into <see cref="_ids"/>. Returns how many.</summary>
        private int TakeSalvage()
        {
            int n = 0;
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                WorldItem it = Inventory[i];
                if (it == null || !it.Def.IsSalvage) continue;
                Inventory.Take(i);
                _ids[n++] = it.Id;
            }
            return n;
        }

        private void HandIn()
        {
            if (Net != null)
            {
                int n = TakeSalvage();
                if (n > 0) Net.Deposit(_ids, n);
                _promptKey = -1;
                return;
            }
            int count = 0, value = 0, bonus = 0;
                        var receipt = StartReceipt("CATALOGUED · ON BOARD", "");
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                WorldItem it = Inventory[i];
                if (it == null || !it.Def.IsSalvage) continue;
                Inventory.Take(i);
                it.State = ItemState.Deposited;
                it.Holder = -1;
                value += it.Value;
                bonus += Run.Deposit(it);
                receipt.Lines.Add((it.Def.Name, it.Value));
                count++;
            }
            if (count == 0) return;
            FinishReceipt(receipt, bonus);
            _state.ShowReceipt(receipt);
            _promptKey = -1;
        }

        private void DeliverBasket()
        {
            var contents = Items.Basket.Contents;
            int count = contents.Count, value = 0, bonus = 0;
                        var receipt = StartReceipt("CATALOGUED · WINCH BASKET", "");
            for (int i = 0; i < contents.Count; i++)
            {
                contents[i].State = ItemState.Deposited;
                value += contents[i].Value;
                bonus += Run.Deposit(contents[i]);
                receipt.Lines.Add((contents[i].Def.Name, contents[i].Value));
            }
            contents.Clear();
            ItemsDirty = true;
            if (count > 0)
            {
                FinishReceipt(receipt, bonus);
                if (Net != null) { AnnounceDelivery(count, value, bonus, Memos.BasketDelivered); Net.SendReceipt(receipt, -1); }
                else _state.ShowReceipt(receipt);
            }
            else if (Net != null) Net.Announce(Memos.BasketEmpty);
            else _state.ShowToast(Memos.BasketEmpty);
        }

        private Core.Receipt StartReceipt(string title, string by) =>
            new Core.Receipt { Title = title, By = by, Before = Run.Credits };

        private void FinishReceipt(Core.Receipt r, int bonus)
        {
            r.TargetBonus = bonus;
            r.After = Run.Credits;
        }

        private void AnnounceDelivery(int count, int value, int bonus, string prefix)
        {
            string text = $"{prefix} {count} item{(count == 1 ? "" : "s")}, +{value} RP.";
            if (bonus > 0) text += $" Survey order complete: +{bonus} RP.";
            if (Net != null) Net.Announce(text);
            else _state.ShowToast(text);
        }

        private void DropActive(Camera camera, DiverController diver)
        {
            WorldItem it = Inventory.ActiveItem;
            if (it == null) return;
            Inventory.Take(Inventory.Active);
            Release(it, camera, diver);
        }

        /// <summary>Lets go of an item in front of the diver (the basket gets set down).</summary>
        private void Release(WorldItem it, Camera camera, DiverController diver)
        {
            Audio.Sfx.Play(Audio.SfxId.Drop);
            Vector3 flat = new Vector3(camera.Forward.X, 0f, camera.Forward.Z);
            if (flat.LengthSquared() < 1e-4f) flat = Vector3.UnitX;
            flat.Normalize();
            Vector3 at = diver.Position + flat * 0.9f - new Vector3(0f, 0.4f, 0f);
            if (it.Def.Tool == ToolKind.Basket)
            {
                Items.Basket.Place(at, diver.Yaw);
                Items.Basket.Holder = -1;
                Net?.BasketPlace(at, diver.Yaw);
                return;
            }
            Items.Drop(it, at, diver.Yaw);
            it.Holder = -1;
            Net?.Drop(it, at, diver.Yaw);
        }

        private void UseActive(float dt, InputManager input, Camera camera, DiverController diver)
        {
            WorldItem it = Inventory.ActiveItem;
            if (it == null) return;
            switch (it.Def.Tool)
            {
                case ToolKind.Canister:
                    if (!input.UsePressed) return;
                    Inventory.Take(Inventory.Active);
                    it.State = ItemState.Deposited; // used up
                    it.Holder = -1;
                    Net?.Consume(it);
                    _oxygen.AddAir(_oxygen.Gear.CanisterSeconds);
                    Audio.Sfx.Play(Audio.SfxId.Canister);
                    _state.ShowToast(Memos.CanisterUsed);
                    break;

                case ToolKind.Scooter:
                    if (input.UseHeld && it.Charge > 0f && !diver.Surfaced)
                    {
                        diver.ScooterThrust = true;
                        it.Charge = MathF.Max(0f, it.Charge - ScooterDrainPerSecond * dt);
                        if (it.Charge <= 0f) _state.ShowToast(Memos.ScooterFlat);
                    }
                    break;

                case ToolKind.Basket:
                    if (!input.UsePressed) return;
                    Inventory.Take(Inventory.Active);
                    Release(it, camera, diver);
                    _state.ShowToast(Memos.BasketPlaced);
                    break;

                case ToolKind.Flare:
                {
                    if (!input.UsePressed || Creatures == null) return;
                    Vector3 fwd = camera.Forward;
                    Vector3 from = camera.Position + fwd * 0.6f, vel = fwd * 6f + diver.Velocity + Vector3.Up * 0.5f;
                    Creatures.Distractions.ThrowFlare(from, vel);
                    Creatures.Noise.Emit(diver.Position, 0.2f);
                    Net?.Flare(from, vel);
                    it.Charge -= 1f;
                    if (it.Charge < 0.5f) { UseUp(it); _state.ShowToast(Memos.FlaresGone); }
                    else _state.ShowToast(Memos.FlareThrown);
                    break;
                }

                case ToolKind.NoiseMaker:
                {
                    if (!input.UsePressed || Creatures == null) return;
                    Vector3 fwd = camera.Forward;
                    // Lobbed a few metres ahead (stopping short of the seabed).
                    Vector3 at = camera.Position + fwd * 5f;
                    Creatures.Distractions.DropNoiseMaker(at);
                    Net?.NoiseMaker(at);
                    UseUp(it);
                    _state.ShowToast(Memos.NoiseMakerDropped);
                    break;
                }

                case ToolKind.Harpoon:
                {
                    if (!input.UsePressed || Creatures == null) return;
                    if (it.Charge < 1f) { _state.ShowToast(Memos.HarpoonEmpty); return; }
                    it.Charge -= 1f;
                    if (Net != null)
                    {
                        // The host fires it (it owns the creatures) and says what it hit.
                        Net.Harpoon(camera.Position + camera.Forward * 0.4f, camera.Forward);
                        break;
                    }
                    Creature hit = Creatures.FireHarpoon(camera.Position + camera.Forward * 0.4f, camera.Forward, _state.GameTime, out bool stunned);
                    _state.ShowToast(hit == null ? Memos.HarpoonMiss : stunned ? Memos.HarpoonHit : Memos.HarpoonShrug);
                    break;
                }

                case ToolKind.Sonar:
                {
                    if (!input.UsePressed || Creatures == null) return;
                    if (it.Charge < 1f) { _state.ShowToast(Memos.SonarCharging); return; }
                    it.Charge = 0f;
                    Creatures.Ping(diver.Position, _state.GameTime, Items, Run.Survey.Target);
                    if (Net != null && !Net.Authority) Net.Noise(diver.Position, 1.2f, 1.2f);
                    _state.ShowToast(Memos.SonarPing);
                    break;
                }

                default:
                    if (input.UsePressed && it.Def.IsSalvage) _state.ShowToast(Memos.SalvageNotUsable);
                    break;
            }
        }

        private void ChargeTools(float dt, bool atBoat)
        {
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                WorldItem it = Inventory[i];
                if (it == null) continue;
                switch (it.Def.Tool)
                {
                    case ToolKind.Scooter:
                        if (atBoat) it.Charge = MathF.Min(1f, it.Charge + ToolChargePerSecond * dt);
                        break;
                    case ToolKind.Harpoon:
                        if (atBoat) it.Charge = MathF.Min(it.Def.MaxCharge, it.Charge + HarpoonReloadPerSecond * dt);
                        break;
                    case ToolKind.Sonar:
                        it.Charge = MathF.Min(1f, it.Charge + SonarRechargePerSecond * dt);
                        break;
                }
            }
        }

        private void UseUp(WorldItem it)
        {
            Inventory.Take(Inventory.Active);
            it.State = ItemState.Deposited;
            it.Holder = -1;
            Net?.Consume(it);
        }

        /// <summary>On death: everything in your hands sinks where you died. Returns the salvage value lost.</summary>
        public int DropAll(Vector3 position)
        {
            int lost = 0;
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                WorldItem it = Inventory.Take(i);
                if (it == null) continue;
                if (it.Def.IsSalvage) lost += it.Value;
                Vector3 at = position + new Vector3((i - 1.5f) * 0.4f, 0f, 0f);
                if (it.Def.Tool == ToolKind.Basket)
                {
                    Items.Basket.Place(at, 0f);
                    Items.Basket.Holder = -1;
                    Net?.BasketPlace(at, 0f);
                }
                else
                {
                    Items.Drop(it, at, i * 1.3f);
                    it.Holder = -1;
                    Net?.Drop(it, at, i * 1.3f);
                }
            }
            return lost;
        }

        // ---------- Days and dive sites ----------

        /// <summary>End of day at the boat: salvage in your hands is paid for. Returns the value.</summary>
        public int CollectHands()
        {
            int value = 0;
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                WorldItem it = Inventory[i];
                if (it == null || !it.Def.IsSalvage) continue;
                Inventory.Take(i);
                it.State = ItemState.Deposited;
                it.Holder = -1;
                value += it.Value + Run.Deposit(it);
            }
            _promptKey = -1;
            return value;
        }

        /// <summary>
        /// End of day: a basket left in the water is winched in and its contents paid for.
        /// Returns the value, or -1 if there was nothing to recover.
        /// </summary>
        public int RecoverBasket()
        {
            Basket b = Items.Basket;
            if (!b.Unlocked || b.Phase == BasketPhase.Home) return -1;
            if (b.Phase == BasketPhase.Carried)
            {
                // Still in your hands: it goes back on its hook.
                for (int i = 0; i < Inventory.SlotCount; i++)
                    if (Inventory[i] == b.Item) Inventory.Take(i);
            }
            int value = 0;
            foreach (var it in b.Contents)
            {
                it.State = ItemState.Deposited;
                value += it.Value + Run.Deposit(it);
            }
            b.Contents.Clear();
            b.Recall();
            return value;
        }

        /// <summary>A new run: empty hands, no basket.</summary>
        public void ResetRun()
        {
            Inventory.Clear();
            Items.Basket.Lock();
            TargetItem = null;
            _promptKey = -1;
        }

        /// <summary>
        /// Moves to a freshly built dive site: new salvage from the seed; tools in your
        /// hands come along, and the basket (if owned) waits on the new winch.
        /// </summary>
        public void NewSite(int seed, GameWorld world)
        {
            // Tools in anyone's hands come along (yours first, in slot order).
            var carried = new System.Collections.Generic.List<WorldItem>();
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                WorldItem it = Inventory[i];
                if (it != null && !it.Def.IsSalvage && it.Def.Tool != ToolKind.Basket) { it.Holder = MySlot; carried.Add(it); }
            }
            foreach (var it in Items.Items)
                if (it.State == ItemState.Carried && it.Holder >= 0 && it.Holder != MySlot && !it.Def.IsSalvage && it.Def.Tool != ToolKind.Basket)
                    carried.Add(it);
            Inventory.Clear();
            bool basketOwned = Items.Basket.Unlocked;
            Items.Basket.Lock();

            Items.NewSite(seed, world, Run.Survey.Target, Run.Survey.TargetsRequired);
            foreach (var it in carried)
            {
                Items.Adopt(it);
                it.State = ItemState.Carried;
                if (it.Holder == MySlot) Inventory.TryAdd(it);
            }
            ItemsDirty = true;
            if (basketOwned) Items.Basket.Unlock(ItemCatalog.Get("basket"), Items.NextId());
            Items.Basket.Holder = -1;
            TargetItem = null;
            _promptKey = -1;
        }

        /// <summary>Ids of the site's salvage already handed in (for the save).</summary>
        public System.Collections.Generic.List<int> CollectedIds()
        {
            var ids = new System.Collections.Generic.List<int>();
            foreach (var it in Items.Items)
                if (it.Def.IsSalvage && (it.State == ItemState.Deposited || it.State == ItemState.InBasket)) ids.Add(it.Id);
            return ids;
        }

        /// <summary>Restoring a save: these items were already handed in.</summary>
        public void MarkCollected(System.Collections.Generic.List<int> ids) => Items.MarkCollected(ids);

        // ---------- Shop ----------

        /// <summary>Buys a shop item. Returns a message for the terminal.</summary>
        public string Buy(int index)
        {
            if (Net != null) return Net.Buy(index, Inventory.HasRoomForTool);
            return BuyFor(MySlot, index, Inventory.HasRoomForTool);
        }

        /// <summary>
        /// Buys a shop item for a crew slot (host / single player). Upgrades are shared by the
        /// whole crew; tools go into the buyer's hands. Returns a message for their terminal.
        /// </summary>
        public string BuyFor(int slot, int index, bool handsFree)
        {
            if (index < 0 || index >= ShopCatalog.All.Length) return "";
            ShopItem s = ShopCatalog.All[index];
            string why = Run.CannotBuy(index, handsFree);
            if (why != null) return why == "Owned" ? "You already own that." : why + ".";

            Run.Credits -= s.Price;
            if (s.Kind == ShopKind.Upgrade)
            {
                Run.Owned[index] = true;
                if (s.Id == "basket")
                {
                    Items.Basket.Unlock(ItemCatalog.Get("basket"), Items.NextId());
                    ItemsDirty = true;
                    return "Winch basket fitted. It's hanging off the stern.";
                }
                DiveGear gear = Run.BuildGear();
                _oxygen.SetGear(gear);
                _torch.SetBatterySeconds(gear.TorchBatterySeconds);
                return s.Name + " fitted. Nereid thanks you for investing in Nereid.";
            }

            WorldItem tool = Items.CreateTool(ItemCatalog.Get(s.ItemId));
            tool.Holder = slot;
            if (slot == MySlot) Inventory.TryAdd(tool);
            ItemsDirty = true;
            return s.Name + " is in your hands.";
        }

        /// <summary>Applies the shop upgrades the run owns to your air and torch (co-op: after the host bought one).</summary>
        public void ApplyGear()
        {
            DiveGear gear = Run.BuildGear();
            _oxygen.SetGear(gear);
            _torch.SetBatterySeconds(gear.TorchBatterySeconds);
        }

        // ---------- Host: requests from the crew (and the host's own actions in co-op) ----------

        public WorldItem Find(int id)
        {
            var list = Items.Items;
            for (int i = 0; i < list.Count; i++) if (list[i].Id == id) return list[i];
            return null;
        }

        /// <summary>Somebody wants this item. First come, first served.</summary>
        public bool HostPickUp(int slot, int id)
        {
            WorldItem it = Find(id);
            if (it == null || it.State != ItemState.InWorld) return false;
            if (slot == MySlot && !Inventory.TryAdd(it)) return false;
            it.State = ItemState.Carried;
            it.Holder = slot;
            ItemsDirty = true;
            if (slot == MySlot && it.Def == Run.Survey.Target && it.Def.IsSalvage) _state.ShowToast(Memos.TargetPickedUp);
            return true;
        }

        /// <summary>A crew member handed in salvage at the boat. <paramref name="who"/> prefixes the announcement.</summary>
        public void HostDeposit(int slot, System.ReadOnlySpan<int> ids, string who)
        {
            int count = 0, value = 0, bonus = 0;
                        var receipt = StartReceipt("CATALOGUED · ON BOARD", who.TrimEnd(' ', ':'));
            foreach (int id in ids)
            {
                WorldItem it = Find(id);
                if (it == null || it.State != ItemState.Carried || it.Holder != slot || !it.Def.IsSalvage) continue;
                it.State = ItemState.Deposited;
                it.Holder = -1;
                value += it.Value;
                bonus += Run.Deposit(it);
                receipt.Lines.Add((it.Def.Name, it.Value));
                count++;
            }
            if (count == 0) return;
            ItemsDirty = true;
            FinishReceipt(receipt, bonus);
            AnnounceDelivery(count, value, bonus, who + Memos.HandedIn);
            Net?.SendReceipt(receipt, slot);
        }

        public void HostDrop(int slot, int id, Vector3 at, float yaw, float charge)
        {
            WorldItem it = Find(id);
            if (it == null || it.Holder != slot) return;
            Items.Drop(it, at, yaw);
            it.Holder = -1;
            it.Charge = charge;
            ItemsDirty = true;
        }

        public void HostConsume(int slot, int id)
        {
            WorldItem it = Find(id);
            if (it == null || (it.Holder != slot && it.Holder != -1)) return;
            it.State = ItemState.Deposited;
            it.Holder = -1;
            ItemsDirty = true;
        }

        public void HostBasketTake(int slot)
        {
            Basket b = Items.Basket;
            if (b.Phase != BasketPhase.Home) return;
            if (slot == MySlot && !Inventory.TryAdd(b.Item)) return;
            b.Phase = BasketPhase.Carried;
            b.Holder = slot;
            ItemsDirty = true;
        }

        public void HostBasketPlace(int slot, Vector3 at, float yaw)
        {
            Basket b = Items.Basket;
            if (b.Phase != BasketPhase.Carried || b.Holder != slot) return;
            if (slot == MySlot) for (int i = 0; i < Inventory.SlotCount; i++) if (Inventory[i] == b.Item) Inventory.Take(i);
            b.Place(at, yaw);
            b.Holder = -1;
            ItemsDirty = true;
        }

        public void HostBasketLoad(int slot, System.ReadOnlySpan<int> ids)
        {
            Basket b = Items.Basket;
            if (!b.AtDepth) return;
            foreach (int id in ids)
            {
                WorldItem it = Find(id);
                if (it == null || it.State != ItemState.Carried || it.Holder != slot || !it.Def.IsSalvage) continue;
                it.State = ItemState.InBasket;
                it.Holder = -1;
                b.Contents.Add(it);
            }
            ItemsDirty = true;
        }

        public void HostBasketSend()
        {
            if (!Items.Basket.AtDepth || Items.Basket.Contents.Count == 0) return;
            Items.Basket.SendUp();
            ItemsDirty = true;
            Net?.Announce(Memos.BasketSent);
        }

        /// <summary>
        /// Crew member: brings your hands in line with what the host says you carry. Items you
        /// just let go of (<paramref name="recentlyReleased"/>) aren't put back while the host catches up.
        /// </summary>
        public void SyncHands(System.Func<int, bool> recentlyReleased)
        {
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                WorldItem it = Inventory[i];
                if (it == null) continue;
                bool mine = it.Def.Tool == ToolKind.Basket
                    ? Items.Basket.Phase == BasketPhase.Carried && Items.Basket.Holder == MySlot && it == Items.Basket.Item
                    : it.State == ItemState.Carried && it.Holder == MySlot && Find(it.Id) == it;
                if (!mine) Inventory.Take(i);
            }
            foreach (var it in Items.Items)
            {
                if (it.State != ItemState.Carried || it.Holder != MySlot || Holds(it) || recentlyReleased(it.Id)) continue;
                if (!Inventory.TryAdd(it))
                {
                    // Hands filled up while the request was on its way: let it go again.
                    Items.Drop(it, _handsAt, 0f);
                    it.Holder = -1;
                    Net?.Drop(it, _handsAt, 0f);
                    continue;
                }
                if (it.Def == Run.Survey.Target && it.Def.IsSalvage) _state.ShowToast(Memos.TargetPickedUp);
            }
            Basket b = Items.Basket;
            if (b.Unlocked && b.Phase == BasketPhase.Carried && b.Holder == MySlot && !Holds(b.Item) && !recentlyReleased(b.Item.Id))
                Inventory.TryAdd(b.Item);
            _promptKey = -1;
        }

        private bool Holds(WorldItem it)
        {
            for (int i = 0; i < Inventory.SlotCount; i++) if (Inventory[i] == it) return true;
            return false;
        }
    }
}
