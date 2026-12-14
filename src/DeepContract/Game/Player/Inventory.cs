using DeepContract.Game.Loot;

namespace DeepContract.Game.Player
{
    /// <summary>
    /// Four hand slots, plus up to two tool-belt slots (bought at the terminal) that hold
    /// tools only: flares, the harpoon, sonar and the like, never salvage. Everything you
    /// carry weighs you down and costs air.
    /// </summary>
    public sealed class Inventory
    {
        public const int HandSlots = 4;
        public const int MaxBeltSlots = 2;
        public const int SlotCount = HandSlots + MaxBeltSlots;
        private readonly WorldItem[] _slots = new WorldItem[SlotCount];
        private int _belt;

        public int Active { get; private set; }
        public WorldItem this[int slot] => _slots[slot];
        public WorldItem ActiveItem => _slots[Active];

        /// <summary>How many tool-belt slots you have (0-2, from the shop).</summary>
        public int BeltSlots
        {
            get => _belt;
            set
            {
                _belt = System.Math.Clamp(value, 0, MaxBeltSlots);
                if (Active >= Usable) Active = 0;
            }
        }

        /// <summary>Slots you can use right now (hands, then belt).</summary>
        public int Usable => HandSlots + _belt;

        public static bool IsBelt(int slot) => slot >= HandSlots;

        /// <summary>Tools go on the belt; salvage and the winch basket only in your hands.</summary>
        public static bool BeltTakes(WorldItem item) => item != null && !item.Def.IsSalvage && item.Def.Tool != ToolKind.Basket;

        public float TotalKg
        {
            get
            {
                float kg = 0f;
                for (int i = 0; i < SlotCount; i++) if (_slots[i] != null) kg += _slots[i].Def.WeightKg;
                return kg;
            }
        }

        public int SalvageValue
        {
            get
            {
                int v = 0;
                for (int i = 0; i < SlotCount; i++) if (_slots[i] != null && _slots[i].Def.IsSalvage) v += _slots[i].Value;
                return v;
            }
        }

        public int SalvageCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < SlotCount; i++) if (_slots[i] != null && _slots[i].Def.IsSalvage) n++;
                return n;
            }
        }

        /// <summary>A free hand.</summary>
        public bool HasFreeSlot => FreeSlot(false) >= 0;

        /// <summary>Somewhere to put a tool: a free belt slot or a free hand.</summary>
        public bool HasRoomForTool => FreeSlot(true) >= 0;

        public bool HasRoomFor(WorldItem item) => FreeSlot(BeltTakes(item)) >= 0;

        /// <summary>
        /// Where a new item goes. Tools go on the belt first, so your hands stay free for
        /// salvage; otherwise the active slot if it's empty, then the first free hand.
        /// </summary>
        public int FreeSlot(bool tool)
        {
            if (tool)
                for (int i = HandSlots; i < Usable; i++) if (_slots[i] == null) return i;
            if (_slots[Active] == null && (Active < HandSlots || tool)) return Active;
            for (int i = 0; i < HandSlots; i++) if (_slots[i] == null) return i;
            return -1;
        }

        /// <summary>Puts an item on the belt (tools) or in a hand. False if there's nowhere for it.</summary>
        public bool TryAdd(WorldItem item)
        {
            int slot = FreeSlot(BeltTakes(item));
            if (slot < 0) return false;
            _slots[slot] = item;
            item.State = ItemState.Carried;
            return true;
        }

        public WorldItem Take(int slot)
        {
            WorldItem it = _slots[slot];
            _slots[slot] = null;
            return it;
        }

        /// <summary>Holds a slot (ignored for belt slots you haven't bought).</summary>
        public void Select(int slot)
        {
            if (slot >= 0 && slot < Usable) Active = slot;
        }

        /// <summary>Next / previous slot, round the hands and the belt.</summary>
        public void Cycle(int dir)
        {
            int n = Usable;
            Active = ((Active + dir) % n + n) % n;
        }

        public void Clear()
        {
            for (int i = 0; i < SlotCount; i++) _slots[i] = null;
            Active = 0;
        }
    }
}
