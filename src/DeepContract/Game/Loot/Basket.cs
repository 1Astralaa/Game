using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DeepContract.Game.World;

namespace DeepContract.Game.Loot
{
    public enum BasketPhase { Locked, Home, Carried, Sinking, Placed, Rising, Returning }

    /// <summary>
    /// The winch basket: carry it down, set it on the seabed, load salvage into it and
    /// send it up. The boat's winch reels it home and the Company pays on arrival, so
    /// you can bank loot without swimming it all back.
    /// </summary>
    public sealed class Basket
    {
        private const float SinkSpeed = 2.2f;
        private const float RiseSpeed = 3.2f;
        private const float ReturnSeconds = 3f;

        /// <summary>Where the basket hangs from the winch, in boat space.</summary>
        public static readonly Vector3 HomeLocal = new Vector3(-7.25f, -1.3f, 1.2f);
        /// <summary>Tip of the winch arm, where the cable leaves the boat (boat space).</summary>
        public static readonly Vector3 WinchTipLocal = new Vector3(-7.25f, 2.95f, 1.2f);

        public BasketPhase Phase = BasketPhase.Locked;
        /// <summary>Crew slot carrying it while <see cref="BasketPhase.Carried"/>.</summary>
        public int Holder = -1;
        public WorldItem Item;
        public Vector3 Position;
        public float Yaw;
        public readonly List<WorldItem> Contents = new List<WorldItem>(16);

        private Vector3 _returnFrom;
        private float _returnT;

        public bool Unlocked => Phase != BasketPhase.Locked;
        public bool InWater => Phase == BasketPhase.Home || Phase == BasketPhase.Sinking || Phase == BasketPhase.Placed
                               || Phase == BasketPhase.Rising || Phase == BasketPhase.Returning;
        /// <summary>Somewhere it can be loaded or sent up.</summary>
        public bool AtDepth => Phase == BasketPhase.Placed || Phase == BasketPhase.Sinking;

        public int ContentsValue
        {
            get
            {
                int v = 0;
                for (int i = 0; i < Contents.Count; i++) v += Contents[i].Value;
                return v;
            }
        }

        public void Unlock(ItemDef def, int id)
        {
            Item = new WorldItem { Id = id, Def = def, State = ItemState.Carried };
            Phase = BasketPhase.Home;
        }

        /// <summary>Not bought (yet): a new run.</summary>
        public void Lock()
        {
            Phase = BasketPhase.Locked;
            Item = null;
            Contents.Clear();
        }

        /// <summary>Winched straight home (end of day). The caller pays for the contents.</summary>
        public void Recall() => Phase = BasketPhase.Home;

        public void Place(Vector3 position, float yaw)
        {
            Position = position;
            Yaw = yaw;
            Phase = BasketPhase.Sinking;
        }

        public void SendUp()
        {
            if (AtDepth) Phase = BasketPhase.Rising;
        }

        /// <summary>Moves the basket. Returns true on the frame it arrives home (contents to be paid for).</summary>
        public bool Update(float dt, Seabed seabed, ColliderGrid colliders, Boat boat)
        {
            switch (Phase)
            {
                case BasketPhase.Home:
                    Position = Vector3.Transform(HomeLocal, boat.World);
                    Yaw = 0f;
                    return false;

                case BasketPhase.Sinking:
                {
                    Position.Y -= SinkSpeed * dt;
                    float floor = seabed.HeightAt(Position.X, Position.Z);
                    if (Position.Y <= floor)
                    {
                        Position.Y = floor;
                        Phase = BasketPhase.Placed;
                    }
                    return false;
                }

                case BasketPhase.Rising:
                    Position.Y += RiseSpeed * dt;
                    if (Position.Y >= -1.3f)
                    {
                        Phase = BasketPhase.Returning;
                        _returnFrom = Position;
                        _returnT = 0f;
                    }
                    return false;

                case BasketPhase.Returning:
                {
                    _returnT += dt / ReturnSeconds;
                    Vector3 home = Vector3.Transform(HomeLocal, boat.World);
                    float t = WorldLayout.SmoothStep(0f, 1f, _returnT);
                    Position = Vector3.Lerp(_returnFrom, home, t);
                    if (_returnT >= 1f)
                    {
                        Phase = BasketPhase.Home;
                        return true;
                    }
                    return false;
                }
            }
            return false;
        }

        public Matrix World => Matrix.CreateRotationY(Yaw) * Matrix.CreateTranslation(Position);
        public Vector3 Center => Position + new Vector3(0f, 0.4f, 0f);
    }
}
