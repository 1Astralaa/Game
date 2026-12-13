using DeepContract.Game.Loot;

namespace DeepContract.Game.Player
{
    /// <summary>Four hand slots. Everything you carry weighs you down and costs air.</summary>
    public sealed class Inventory
    {
        public const int SlotCount = 4;
        private readonly WorldItem[] _slots = new WorldItem[SlotCount];

        public int Active { get; private set; }
        public WorldItem this[int slot] => _slots[slot];
        public WorldItem ActiveItem => _slots[Active];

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

        public bool HasFreeSlot => FreeSlot() >= 0;

        public int FreeSlot()
        {
            if (_slots[Active] == null) return Active;
            for (int i = 0; i < SlotCount; i++) if (_slots[i] == null) return i;
            return -1;
        }

        /// <summary>Puts an item in the active slot if empty, else the first free one.</summary>
        public bool TryAdd(WorldItem item)
        {
            int slot = FreeSlot();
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

        public void Select(int slot) => Active = ((slot % SlotCount) + SlotCount) % SlotCount;

        public void Clear()
        {
            for (int i = 0; i < SlotCount; i++) _slots[i] = null;
            Active = 0;
        }
    }
}
