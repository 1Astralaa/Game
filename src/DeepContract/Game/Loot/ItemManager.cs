using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DeepContract.Game.World;

namespace DeepContract.Game.Loot
{
    /// <summary>
    /// Owns every item in the dive site: spawns salvage from the seed, lets dropped
    /// items sink back to the seabed, and hands out new tool instances. Host-side
    /// state, so co-op can sync it later by item id.
    /// </summary>
    public sealed class ItemManager
    {
        /// <summary>Loose salvage per zone (outside wrecks).</summary>
        private static readonly int[] LoosePerZone = { 12, 12, 8, 6, 9 };
        private const int PerWreck = 5;
        private const float SinkSpeed = 1.6f;

        public readonly List<WorldItem> Items = new List<WorldItem>(128);
        public readonly Basket Basket = new Basket();
        private int _nextId = 1;

        /// <summary>
        /// Scatters salvage over the site. Contract targets are guaranteed: wreck targets
        /// go inside the wrecks, the rest lie loose in the deepest zone they belong to.
        /// Ids are handed out in a fixed order, so the same seed gives the same ids (saves
        /// rely on this).
        /// </summary>
        public void Generate(int seed, GameWorld world, ItemDef contractTarget, int targetCount)
        {
            Items.Clear();
            _nextId = 1;
            var rng = new SeededRandom(seed ^ 0x1007);
            float[] starts = { -40f, WorldLayout.KelpStartX, WorldLayout.WreckStartX, WorldLayout.CliffStartX, WorldLayout.AbyssStartX };
            float[] ends = { WorldLayout.KelpStartX, WorldLayout.WreckStartX, WorldLayout.CliffStartX, WorldLayout.AbyssStartX, WorldLayout.MaxX - 10f };

            // Loose salvage on the seabed.
            for (int z = 0; z < LoosePerZone.Length; z++)
            {
                for (int n = 0; n < LoosePerZone[z]; n++)
                {
                    ItemDef def = PickDef(ref rng, (Zone)z, inWreck: false);
                    if (def == null) continue;
                    float x = 0f, zz = 0f;
                    for (int attempt = 0; attempt < 10; attempt++)
                    {
                        x = rng.Range(starts[z] + 3f, ends[z] - 3f);
                        zz = rng.Range(-80f, 80f);
                        if (MathF.Abs(x) < 10f && MathF.Abs(zz) < 8f) continue;
                        if (!InAnyWreck(world, new Vector3(x, world.Seabed.HeightAt(x, zz), zz))) break;
                    }
                    Spawn(def, ref rng, new Vector3(x, world.Seabed.HeightAt(x, zz), zz));
                }
            }

            // Inside the wrecks. The contract target goes in first so it's guaranteed.
            bool wreckTarget = contractTarget != null && (contractTarget.Zones & ZoneMask.InWrecks) != 0;
            int targetsLeft = wreckTarget ? targetCount : 0;
            for (int w = 0; w < world.Wrecks.Count; w++)
            {
                Wreck wreck = world.Wrecks[w];
                var spots = wreck.LootSpots;
                int count = Math.Min(PerWreck + (w == 0 ? -2 : 0), spots.Count);
                int start = rng.RangeInt(0, Math.Max(1, spots.Count));
                for (int n = 0; n < count; n++)
                {
                    Vector3 local = spots[(start + n * 3) % spots.Count];
                    ItemDef def;
                    if (targetsLeft > 0 && w > 0 && n == 0) { def = contractTarget; targetsLeft--; }
                    else def = PickDef(ref rng, WorldLayout.ZoneAt(wreck.Position.X), inWreck: true);
                    if (def == null) continue;
                    Spawn(def, ref rng, wreck.ToWorld(local));
                }
            }

            if (contractTarget != null && !wreckTarget)
                PlaceLooseTargets(ref rng, world, contractTarget, targetCount, starts, ends);
        }

        /// <summary>Loose contract targets, spread out in their deepest zone.</summary>
        private void PlaceLooseTargets(ref SeededRandom rng, GameWorld world, ItemDef target, int count, float[] starts, float[] ends)
        {
            int zone = 0;
            for (int z = 0; z < 5; z++)
                if ((target.Zones & (ZoneMask)(1 << z)) != 0) zone = z;
            for (int n = 0; n < count; n++)
            {
                float x = 0f, zz = 0f;
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    x = rng.Range(starts[zone] + 5f, ends[zone] - 5f);
                    zz = rng.Range(-70f, 70f);
                    if (!InAnyWreck(world, new Vector3(x, world.Seabed.HeightAt(x, zz), zz))) break;
                }
                Spawn(target, ref rng, new Vector3(x, world.Seabed.HeightAt(x, zz), zz));
            }
        }

        /// <summary>Brings a carried tool along to a new dive site (new id, same item).</summary>
        public void Adopt(WorldItem tool)
        {
            tool.Id = _nextId++;
            Items.Add(tool);
        }

        private static bool InAnyWreck(GameWorld world, Vector3 p)
        {
            for (int i = 0; i < world.Wrecks.Count; i++)
                if (world.Wrecks[i].Contains(p, 1.5f)) return true;
            return false;
        }

        private static ItemDef PickDef(ref SeededRandom rng, Zone zone, bool inWreck)
        {
            ZoneMask want = (ZoneMask)(1 << (int)zone);
            float total = 0f;
            var all = ItemCatalog.All;
            for (int i = 0; i < all.Length; i++)
                if (Fits(all[i], want, inWreck)) total += all[i].Rarity;
            if (total <= 0f) return null;
            float r = rng.Range(0f, total);
            for (int i = 0; i < all.Length; i++)
            {
                if (!Fits(all[i], want, inWreck)) continue;
                r -= all[i].Rarity;
                if (r <= 0f) return all[i];
            }
            return null;
        }

        private static bool Fits(ItemDef d, ZoneMask zone, bool inWreck)
        {
            if (!d.IsSalvage) return false;
            if (inWreck) return (d.Zones & ZoneMask.InWrecks) != 0 || (d.Zones & zone) != 0;
            return (d.Zones & zone) != 0;
        }

        private WorldItem Spawn(ItemDef def, ref SeededRandom rng, Vector3 position)
        {
            var item = new WorldItem
            {
                Id = _nextId++,
                Def = def,
                Value = rng.RangeInt(def.MinValue, def.MaxValue + 1),
                State = ItemState.InWorld,
                Position = position,
                Yaw = rng.Angle(),
                Tilt = rng.Range(-0.15f, 0.15f),
            };
            Items.Add(item);
            return item;
        }

        /// <summary>A brand-new tool from the shop, straight into someone's hands.</summary>
        public WorldItem CreateTool(ItemDef def)
        {
            var item = new WorldItem { Id = _nextId++, Def = def, State = ItemState.Carried, Charge = def.MaxCharge };
            Items.Add(item);
            return item;
        }

        public int NextId() => _nextId++;

        /// <summary>Lets go of an item: it drifts down until it reaches the seabed.</summary>
        public void Drop(WorldItem item, Vector3 position, float yaw)
        {
            item.State = ItemState.InWorld;
            item.Position = position;
            item.Yaw = yaw;
            item.Tilt = 0f;
            item.Resting = false;
            item.FallSpeed = 0f;
        }

        public void Update(float dt, GameWorld world)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                WorldItem it = Items[i];
                if (it.State != ItemState.InWorld || it.Resting) continue;
                it.FallSpeed = MathF.Max(-SinkSpeed, it.FallSpeed - 2.5f * dt);
                it.Position.Y += it.FallSpeed * dt;
                float floor = FloorBelow(world, it.Position);
                if (it.Position.Y <= floor)
                {
                    it.Position.Y = floor;
                    it.Resting = true;
                }
            }
        }

        /// <summary>The seabed, or a wreck's floor if the point is inside one.</summary>
        private static float FloorBelow(GameWorld world, Vector3 p)
        {
            float floor = world.Seabed.HeightAt(p.X, p.Z);
            for (int i = 0; i < world.Wrecks.Count; i++)
            {
                Wreck w = world.Wrecks[i];
                if (!w.Contains(p, -0.3f)) continue;
                // Floor surface under this point, in world space.
                Matrix inv = Matrix.Invert(w.World);
                Vector3 l = Vector3.Transform(p, inv);
                Vector3 onFloor = w.ToWorld(new Vector3(l.X, Wreck.FloorTop, l.Z));
                if (onFloor.Y < p.Y + 0.05f) floor = MathF.Max(floor, onFloor.Y);
            }
            return floor;
        }
    }
}
