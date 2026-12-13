using Microsoft.Xna.Framework;

namespace DeepContract.Game.Loot
{
    public enum ItemState
    {
        /// <summary>Lying on the seabed (or sinking towards it).</summary>
        InWorld,
        /// <summary>In someone's inventory.</summary>
        Carried,
        /// <summary>Loaded into the winch basket.</summary>
        InBasket,
        /// <summary>Handed to the Company. Gone for good.</summary>
        Deposited,
    }

    /// <summary>One actual item: a particular gold bar, with its own value and position.</summary>
    public sealed class WorldItem
    {
        public int Id;
        public ItemDef Def;
        /// <summary>What the Company pays for it (salvage only).</summary>
        public int Value;
        public ItemState State;
        /// <summary>Base of the item (it rests on this point).</summary>
        public Vector3 Position;
        public float Yaw;
        public float Tilt;
        /// <summary>Sinking speed while falling after being dropped (m/s, negative = down).</summary>
        public float FallSpeed;
        public bool Resting = true;
        /// <summary>Tool charge, 0..1 (the scooter's battery).</summary>
        public float Charge = 1f;
        /// <summary>Crew slot carrying it (-1 = nobody). Solo play is slot 0.</summary>
        public int Holder = -1;

        public Vector3 Center => Position + new Vector3(0f, Def.HalfHeight * ItemMeshes.DisplayScale(Def), 0f);

        public Matrix World =>
            Matrix.CreateRotationZ(Tilt) * Matrix.CreateRotationY(Yaw) * Matrix.CreateTranslation(Position);
    }
}
