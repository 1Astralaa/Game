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
    public enum InteractKind { None, PickUp, Terminal, Deposit, BasketTake, BasketLoad, BasketSend }

    /// <summary>
    /// The salvage loop: looking at things, picking up, dropping, using tools, handing
    /// salvage to the Company at the boat or via the winch basket, and buying gear.
    /// </summary>
    public sealed class SalvageSystem
    {
        /// <summary>The terminal screen on the boat (boat space).</summary>
        public static readonly Vector3 TerminalLocal = new Vector3(-3.64f, 1.8f, -1.25f);
        /// <summary>The salvage hatch by the stern ladder (boat space).</summary>
        public static readonly Vector3 DepositLocal = new Vector3(-6.4f, 0.4f, 0f);

        private const float ReachItem = 3.2f;
        private const float ScooterDrainPerSecond = 1f / 90f;
        private const float ToolChargePerSecond = 0.15f;

        public readonly ItemManager Items = new ItemManager();
        public readonly Inventory Inventory = new Inventory();
        public RunState Run = new RunState();

        public InteractKind TargetKind { get; private set; }
        public WorldItem TargetItem { get; private set; }
        /// <summary>Description of the current interaction (without the key), e.g. "Pick up Gold Bar · $312 · 12 kg".</summary>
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

        public void Generate(int seed, GameWorld world) =>
            Items.Generate(seed, world, Run.Contract.Target, Run.Contract.TargetsRequired);

        /// <summary>Runs every frame. <paramref name="active"/> is false while dead or in a menu.</summary>
        public void Update(float dt, bool active, InputManager input, DiverController diver, Camera camera, GameWorld world)
        {
            Items.Update(dt, world);
            if (Items.Basket.Update(dt, world.Seabed, world.Colliders, world.Boat))
                DeliverBasket();

            bool atBoat = diver.Surfaced && Vector3.Distance(diver.Position, world.Boat.Position) < 12f;
            ChargeTools(dt, atBoat);

            diver.ScooterThrust = false;
            if (active)
            {
                if (input.SlotPressed >= 0) Inventory.Select(input.SlotPressed);
                if (input.SlotCycle != 0) Inventory.Select(Inventory.Active + input.SlotCycle);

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
        }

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
            Consider(Vector3.Transform(TerminalLocal, boat), 3.6f, 0.55f, InteractKind.Terminal, null);
            if (Inventory.SalvageCount > 0)
                Consider(Vector3.Transform(DepositLocal, boat), 4.2f, 0.4f, InteractKind.Deposit, null);

            Basket basket = Items.Basket;
            if (basket.Phase == BasketPhase.Home)
                Consider(basket.Center, 3.6f, 0.5f, InteractKind.BasketTake, null);
            else if (basket.AtDepth)
                Consider(basket.Center, 3.6f, 0.45f, Inventory.SalvageCount > 0 ? InteractKind.BasketLoad : InteractKind.BasketSend, null);
            if (kind == InteractKind.BasketSend && basket.Contents.Count == 0) kind = InteractKind.None;

            TargetKind = kind;
            TargetItem = best;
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
                    bool target = it.Def == Run.Contract.Target;
                    string text = it.Def.IsSalvage
                        ? $"Pick up {it.Def.Name} · ${it.Value} · {it.Def.WeightKg:0.#} kg{(target ? " · CONTRACT TARGET" : "")}"
                        : $"Pick up {it.Def.Name} · {it.Def.WeightKg:0.#} kg";
                    SetPrompt(1 + it.Id * 16L, text);
                    break;
                }
                case InteractKind.Terminal: SetPrompt(2, "Use the Company terminal"); break;
                case InteractKind.Deposit:
                    SetPrompt(3 + (Inventory.SalvageValue + Inventory.SalvageCount * 1000000L) * 16L,
                        $"Hand in salvage · {Inventory.SalvageCount} item{(Inventory.SalvageCount == 1 ? "" : "s")} · ${Inventory.SalvageValue}");
                    break;
                case InteractKind.BasketTake: SetPrompt(4, "Take the winch basket"); break;
                case InteractKind.BasketLoad: SetPrompt(5 + Inventory.SalvageCount * 16L, $"Load {Inventory.SalvageCount} item{(Inventory.SalvageCount == 1 ? "" : "s")} into the basket"); break;
                case InteractKind.BasketSend:
                    SetPrompt(6 + Items.Basket.Contents.Count * 16L, $"Send the basket up · {Items.Basket.Contents.Count} item{(Items.Basket.Contents.Count == 1 ? "" : "s")} · ${Items.Basket.ContentsValue}");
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
                    if (!Inventory.TryAdd(TargetItem))
                    {
                        _state.ShowToast(Memos.HandsFull);
                        return;
                    }
                    if (TargetItem.Def == Run.Contract.Target && TargetItem.Def.IsSalvage)
                        _state.ShowToast(Memos.TargetPickedUp);
                    _promptKey = -1;
                    break;

                case InteractKind.Terminal:
                    _state.TerminalOpen = true;
                    _state.TerminalMessage = "";
                    break;

                case InteractKind.Deposit:
                    HandIn();
                    break;

                case InteractKind.BasketTake:
                    if (!Inventory.TryAdd(Items.Basket.Item)) { _state.ShowToast(Memos.HandsFull); return; }
                    Items.Basket.Phase = BasketPhase.Carried;
                    break;

                case InteractKind.BasketLoad:
                    for (int i = 0; i < Inventory.SlotCount; i++)
                    {
                        WorldItem it = Inventory[i];
                        if (it == null || !it.Def.IsSalvage) continue;
                        Inventory.Take(i);
                        it.State = ItemState.InBasket;
                        Items.Basket.Contents.Add(it);
                    }
                    _promptKey = -1;
                    break;

                case InteractKind.BasketSend:
                    Items.Basket.SendUp();
                    _state.ShowToast(Memos.BasketSent);
                    break;
            }
        }

        private void HandIn()
        {
            int count = 0, value = 0, bonus = 0;
            bool wasMet = Run.Contract.QuotaMet;
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                WorldItem it = Inventory[i];
                if (it == null || !it.Def.IsSalvage) continue;
                Inventory.Take(i);
                it.State = ItemState.Deposited;
                value += it.Value;
                bonus += Run.Deposit(it);
                count++;
            }
            if (count == 0) return;
            AnnounceDelivery(count, value, bonus, wasMet, Memos.HandedIn);
            _promptKey = -1;
        }

        private void DeliverBasket()
        {
            var contents = Items.Basket.Contents;
            int count = contents.Count, value = 0, bonus = 0;
            bool wasMet = Run.Contract.QuotaMet;
            for (int i = 0; i < contents.Count; i++)
            {
                contents[i].State = ItemState.Deposited;
                value += contents[i].Value;
                bonus += Run.Deposit(contents[i]);
            }
            contents.Clear();
            if (count > 0) AnnounceDelivery(count, value, bonus, wasMet, Memos.BasketDelivered);
            else _state.ShowToast(Memos.BasketEmpty);
        }

        private void AnnounceDelivery(int count, int value, int bonus, bool wasMet, string prefix)
        {
            string text = $"{prefix} {count} item{(count == 1 ? "" : "s")}, ${value}.";
            if (bonus > 0) text += $" Contract target delivered: +${bonus} bonus.";
            if (!wasMet && Run.Contract.QuotaMet) text += " " + Memos.QuotaMet;
            _state.ShowToast(text);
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
            Vector3 flat = new Vector3(camera.Forward.X, 0f, camera.Forward.Z);
            if (flat.LengthSquared() < 1e-4f) flat = Vector3.UnitX;
            flat.Normalize();
            Vector3 at = diver.Position + flat * 0.9f - new Vector3(0f, 0.4f, 0f);
            if (it.Def.Tool == ToolKind.Basket)
            {
                Items.Basket.Place(at, diver.Yaw);
                return;
            }
            Items.Drop(it, at, diver.Yaw);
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
                    _oxygen.AddAir(_oxygen.Gear.CanisterSeconds);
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
                    Creatures.Distractions.ThrowFlare(camera.Position + fwd * 0.6f, fwd * 6f + diver.Velocity + Vector3.Up * 0.5f);
                    Creatures.Noise.Emit(diver.Position, 0.2f);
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
                    UseUp(it);
                    _state.ShowToast(Memos.NoiseMakerDropped);
                    break;
                }

                case ToolKind.Harpoon:
                {
                    if (!input.UsePressed || Creatures == null) return;
                    if (it.Charge < 1f) { _state.ShowToast(Memos.HarpoonEmpty); return; }
                    it.Charge -= 1f;
                    Creature hit = Creatures.FireHarpoon(camera.Position + camera.Forward * 0.4f, camera.Forward, _state.GameTime, out bool stunned);
                    _state.ShowToast(hit == null ? Memos.HarpoonMiss : stunned ? Memos.HarpoonHit : Memos.HarpoonShrug);
                    break;
                }

                case ToolKind.Sonar:
                {
                    if (!input.UsePressed || Creatures == null) return;
                    if (it.Charge < 1f) { _state.ShowToast(Memos.SonarCharging); return; }
                    it.Charge = 0f;
                    Creatures.Ping(diver.Position, _state.GameTime, Items, Run.Contract.Target);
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
                if (it.Def.Tool == ToolKind.Basket) Items.Basket.Place(at, 0f);
                else Items.Drop(it, at, i * 1.3f);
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
            var carried = new WorldItem[Inventory.SlotCount];
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                WorldItem it = Inventory[i];
                if (it != null && !it.Def.IsSalvage && it.Def.Tool != ToolKind.Basket) carried[i] = it;
            }
            Inventory.Clear();
            bool basketOwned = Items.Basket.Unlocked;
            Items.Basket.Lock();

            Items.Generate(seed, world, Run.Contract.Target, Run.Contract.TargetsRequired);
            for (int i = 0; i < carried.Length; i++)
            {
                if (carried[i] == null) continue;
                Items.Adopt(carried[i]);
                carried[i].State = ItemState.Carried;
                Inventory.TryAdd(carried[i]);
            }
            if (basketOwned) Items.Basket.Unlock(ItemCatalog.Get("basket"), Items.NextId());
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
        public void MarkCollected(System.Collections.Generic.List<int> ids)
        {
            foreach (var it in Items.Items)
                if (ids.Contains(it.Id)) it.State = ItemState.Deposited;
        }

        // ---------- Shop ----------

        /// <summary>Buys a shop item. Returns a message for the terminal.</summary>
        public string Buy(int index)
        {
            if (index < 0 || index >= ShopCatalog.All.Length) return "";
            ShopItem s = ShopCatalog.All[index];
            string why = Run.CannotBuy(index, Inventory.HasFreeSlot);
            if (why != null) return why == "Owned" ? "You already own that." : why + ".";

            Run.Credits -= s.Price;
            if (s.Kind == ShopKind.Upgrade)
            {
                Run.Owned[index] = true;
                if (s.Id == "basket")
                {
                    Items.Basket.Unlock(ItemCatalog.Get("basket"), Items.NextId());
                    return "Winch basket fitted. It's hanging off the stern.";
                }
                DiveGear gear = Run.BuildGear();
                _oxygen.SetGear(gear);
                _torch.SetBatterySeconds(gear.TorchBatterySeconds);
                return s.Name + " fitted. Cost deducted from your future.";
            }

            WorldItem tool = Items.CreateTool(ItemCatalog.Get(s.ItemId));
            Inventory.TryAdd(tool);
            return s.Name + " is in your hands.";
        }
    }
}
