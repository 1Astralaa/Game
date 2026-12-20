using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DeepContract.Game.World;

namespace DeepContract.Game.Loot
{
    /// <summary>
    /// Owns every item in the dive site: spawns salvage region by region as divers reach
    /// new water, lets dropped items sink back to the seabed, and hands out new tool
    /// instances. Host-side state; co-op crew members get the list by item id.
    /// </summary>
    public sealed class ItemManager
    {
        /// <summary>Chance per sample point of loose salvage, by zone (Reef, Kelp, Wreck, Cliff, Abyss).</summary>
        private static readonly float[] LooseDensity = { 0.85f, 0.7f, 0.55f, 0.85f, 0.6f };
        private const int LooseSamples = 96;
        private const int PerWreck = 14;
        private const int PerSmallWreck = 8;
        private const float SinkSpeed = 1.6f;
        /// <summary>Region salvage ids start here (tools count up from 1, far below).</summary>
        private const int RegionIdBase = 0x01000000;
        private const int IdsPerRegion = 192;

        /// <summary>Within this distance of the boat the seabed has been picked over: less loose salvage.</summary>
        private const float NearBoatRadius = 130f;

        /// <summary>Regions whose middle is at least this far from the boat may hold a lost cargo pod.</summary>
        public const float CargoMinDistance = 200f;
        private const float CargoChance = 0.75f;

        /// <summary>
        /// Salvage is worth more the further it is from the boat: full price out to 40 m,
        /// then rising steadily (twice at 220 m, three times at 400 m) to 5 times at 760 m
        /// and beyond. Exploring pays. Some sites are richer than others, too.
        /// </summary>
        public static float DistanceBonus(Vector3 p)
        {
            float d = MathF.Sqrt(p.X * p.X + p.Z * p.Z);
            return (1f + Math.Clamp((d - 40f) / 180f, 0f, 4f)) * WorldLayout.Richness;
        }
        private const int TargetIdOffset = 176;

        public readonly List<WorldItem> Items = new List<WorldItem>(256);
        public readonly Basket Basket = new Basket();
        private int _nextId = 1;

        private int _seed;
        private ItemDef _target;
        private readonly HashSet<long> _regionsDone = new HashSet<long>();
        private readonly HashSet<int> _collected = new HashSet<int>();
        /// <summary>Wrecks holding a contract target.</summary>
        private readonly HashSet<Wreck> _targetWrecks = new HashSet<Wreck>();
        /// <summary>Contract targets lying loose: where, and their index (for the id).</summary>
        private readonly List<Vector3> _looseTargets = new List<Vector3>();

        public bool HasRegion(int rx, int rz) => _regionsDone.Contains(WorldLayout.Key(rx, rz));

        /// <summary>Regions that have had their salvage placed.</summary>
        public int RegionCount => _regionsDone.Count;

        /// <summary>
        /// A new dive site: forgets the old salvage and decides where the contract targets
        /// go (wreck targets in the nearest big wrecks, the rest loose in the deepest zone
        /// they belong to, not far from the boat). Salvage itself appears as regions are
        /// reached (see <see cref="ActivateRegion"/>). Ids depend only on the seed and the
        /// region, so the same site always gives the same ids (saves rely on this).
        /// </summary>
        public void NewSite(int seed, GameWorld world, ItemDef contractTarget, int targetCount)
        {
            Items.Clear();
            _nextId = 1;
            _seed = seed;
            _target = contractTarget;
            _regionsDone.Clear();
            _collected.Clear();
            _targetWrecks.Clear();
            _looseTargets.Clear();
            if (contractTarget == null || targetCount <= 0) return;

            var rng = new SeededRandom(seed ^ 0x1007);
            int left = targetCount;
            bool labTarget = (contractTarget.Zones & ZoneMask.InLabs) != 0;
            if (labTarget || (contractTarget.Zones & ZoneMask.InWrecks) != 0)
            {
                // The nearest labs (or big wrecks) to the boat, skipping the very nearest so it takes a dive.
                var found = new List<Wreck>();
                for (int rz = -3; rz <= 3; rz++)
                    for (int rx = -3; rx <= 3; rx++)
                        foreach (var w in world.LayoutWrecks(rx, rz))
                            if (labTarget ? w.IsLab : !w.IsSmall && !w.IsLab) found.Add(w);
                found.Sort((a, b) => (a.Position.X * a.Position.X + a.Position.Z * a.Position.Z)
                    .CompareTo(b.Position.X * b.Position.X + b.Position.Z * b.Position.Z));
                for (int i = 0; i < found.Count && left > 0; i++, left--) _targetWrecks.Add(found[i]);
            }

            // Loose ones (or wreck targets that found no wreck): spread out in their zone.
            int zone = (contractTarget.Zones & ZoneMask.InWrecks) != 0 ? (int)Zone.Wreck : 0;
            for (int z = 0; z < 5; z++)
                if ((contractTarget.Zones & (ZoneMask)(1 << z)) != 0) zone = z;
            for (int n = 0; n < left; n++)
            {
                float x = 0f, zz = 0f;
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    // Sampled in the site's frame (u towards the deep), so it doesn't matter which way that is.
                    float u = rng.Range(-60f, 420f) - WorldLayout.Shift, v = rng.Range(-70f, 70f);
                    Vector2 w = WorldLayout.FromSite(u, v);
                    x = w.X; zz = w.Y;
                    if ((int)WorldLayout.ZoneAt(x, zz) == zone && WorldLayout.ProfileX(x, zz) < 400f) break;
                }
                _looseTargets.Add(new Vector3(x, 0f, zz));
            }
        }

        /// <summary>
        /// Places a region's salvage the first time anyone gets near it: loose finds on the
        /// seabed, more inside its wrecks, and any contract targets planned there. Items
        /// already handed in (from a save) come back as handed in. Returns true if new
        /// items appeared.
        /// </summary>
        public bool ActivateRegion(GameWorld world, int rx, int rz)
        {
            if (!_regionsDone.Add(WorldLayout.Key(rx, rz))) return false;
            Region region = world.RegionAt(rx, rz);
            var rng = SeededRandom.For(_seed ^ 0x1007, rx, rz, 9);
            int baseId = RegionIdBase + RegionSerial(rx, rz) * IdsPerRegion;
            int n = 0;
            float x0 = rx * WorldLayout.RegionSize, z0 = rz * WorldLayout.RegionSize;

            // Loose salvage on the seabed.
            for (int k = 0; k < LooseSamples && n < TargetIdOffset - 16; k++)
            {
                float x = x0 + rng.Range(2f, WorldLayout.RegionSize - 2f);
                float z = z0 + rng.Range(2f, WorldLayout.RegionSize - 2f);
                float roll = rng.NextFloat();
                Zone zone = WorldLayout.ZoneAt(x, z);
                if (roll > LooseDensity[(int)zone]) continue;
                if (MathF.Abs(x) < 10f && MathF.Abs(z) < 8f) continue;
                // Picked over near the boat: the further out, the more there is (up to the zone's usual amount at 90 m).
                float fromBoat = MathF.Sqrt(x * x + z * z);
                if (fromBoat < NearBoatRadius && rng.NextFloat() > 0.3f + 0.7f * fromBoat / NearBoatRadius) continue;
                Vector3 p = new Vector3(x, world.Seabed.HeightAt(x, z), z);
                if (world.InWreck(p, 1.5f)) continue;
                ItemDef def = PickDef(ref rng, zone, inWreck: false, fromBoat);
                if (def != null) Spawn(baseId + n++, def, ref rng, p);
            }

            // Inside the wrecks. A contract target goes in first so it's guaranteed.
            foreach (var wreck in region.Wrecks)
            {
                var spots = wreck.LootSpots;
                if (spots.Count == 0) continue;
                bool lab = wreck.IsLab;
                // Wrecks further out haven't been picked over: more in them.
                float wreckDist = MathF.Sqrt(wreck.Position.X * wreck.Position.X + wreck.Position.Z * wreck.Position.Z);
                int further = Math.Min(5, (int)(wreckDist / 120f));
                int count = Math.Min((wreck.IsSmall || lab ? PerSmallWreck : PerWreck) + further, spots.Count);
                int start = rng.RangeInt(0, spots.Count);
                bool target = _targetWrecks.Contains(wreck);
                for (int i = 0; i < count && n < TargetIdOffset; i++)
                {
                    Vector3 local = spots[(start + i * 3) % spots.Count];
                    ItemDef def = target && i == 0 ? _target : PickDef(ref rng, WorldLayout.ZoneAt(wreck.Position.X, wreck.Position.Z), inWreck: true, wreckDist, lab);
                    if (def != null) Spawn(baseId + n++, def, ref rng, wreck.ToWorld(local));
                }
            }

            // Loose contract targets planned in this region.
            for (int t = 0; t < _looseTargets.Count; t++)
            {
                Vector3 at = _looseTargets[t];
                if (WorldLayout.RegionOf(at.X) != rx || WorldLayout.RegionOf(at.Z) != rz) continue;
                float y = world.Seabed.HeightAt(at.X, at.Z);
                for (int nudge = 0; nudge < 6 && world.InWreck(new Vector3(at.X, y, at.Z), 1.5f); nudge++)
                {
                    at.Z += 6f;
                    y = world.Seabed.HeightAt(at.X, at.Z);
                }
                Spawn(baseId + TargetIdOffset + t, _target, ref rng, new Vector3(at.X, y, at.Z));
            }

            // Far out, now and then: a lost Company cargo pod. Its beacon shows on the map from a long way off.
            {
                var cargoRng = SeededRandom.For(_seed ^ 0xCA460, rx, rz, 5);
                float cx = x0 + WorldLayout.RegionSize * 0.5f, cz = z0 + WorldLayout.RegionSize * 0.5f;
                if (MathF.Sqrt(cx * cx + cz * cz) >= CargoMinDistance && cargoRng.NextFloat() < CargoChance)
                {
                    for (int tries = 0; tries < 8; tries++)
                    {
                        float x = x0 + cargoRng.Range(12f, WorldLayout.RegionSize - 12f), z = z0 + cargoRng.Range(12f, WorldLayout.RegionSize - 12f);
                        Vector3 p = new Vector3(x, world.Seabed.HeightAt(x, z), z);
                        if (world.InWreck(p, 3f)) continue;
                        Spawn(baseId + IdsPerRegion - 1, ItemCatalog.CargoPod, ref cargoRng, p);
                        break;
                    }
                }
            }
            return true;
        }

        /// <summary>A number unique to each region within ±1000 regions (128 km) of the boat.</summary>
        private static int RegionSerial(int rx, int rz)
        {
            int a = Math.Clamp(rx + 1024, 0, 2047), b = Math.Clamp(rz + 1024, 0, 2047);
            return a * 2048 + b;
        }

        /// <summary>Restoring a save: these items were already handed in (now, or once their region appears).</summary>
        public void MarkCollected(List<int> ids)
        {
            foreach (int id in ids) _collected.Add(id);
            foreach (var it in Items)
                if (_collected.Contains(it.Id)) it.State = ItemState.Deposited;
        }

        /// <summary>Brings a carried tool along to a new dive site (new id, same item).</summary>
        public void Adopt(WorldItem tool)
        {
            tool.Id = _nextId++;
            Items.Add(tool);
        }

        private static ItemDef PickDef(ref SeededRandom rng, Zone zone, bool inWreck, float fromBoat, bool inLab = false)
        {
            ZoneMask want = (ZoneMask)(1 << (int)zone);
            float total = 0f;
            var all = ItemCatalog.All;
            for (int i = 0; i < all.Length; i++)
                if (Fits(all[i], want, inWreck, fromBoat, inLab)) total += all[i].Rarity;
            if (total <= 0f) return null;
            float r = rng.Range(0f, total);
            for (int i = 0; i < all.Length; i++)
            {
                if (!Fits(all[i], want, inWreck, fromBoat, inLab)) continue;
                r -= all[i].Rarity;
                if (r <= 0f) return all[i];
            }
            return null;
        }

        private static bool Fits(ItemDef d, ZoneMask zone, bool inWreck, float fromBoat, bool inLab)
        {
            if (!d.IsSalvage || fromBoat < d.MinDistance) return false;
            // Labs hold Nereid's own equipment and samples, and nothing else.
            if (inLab) return (d.Zones & ZoneMask.InLabs) != 0;
            if (d.Zones == ZoneMask.InLabs) return false;
            if (inWreck) return (d.Zones & ZoneMask.InWrecks) != 0 || (d.Zones & zone) != 0;
            return (d.Zones & zone) != 0;
        }

        private WorldItem Spawn(int id, ItemDef def, ref SeededRandom rng, Vector3 position)
        {
            var item = new WorldItem
            {
                Id = id,
                Def = def,
                Value = def == _target ? rng.RangeInt(def.MinValue, def.MaxValue + 1)
                      : (int)MathF.Round(rng.RangeInt(def.MinValue, def.MaxValue + 1) * DistanceBonus(position)),
                State = _collected.Contains(id) ? ItemState.Deposited : ItemState.InWorld,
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
                float floor = world.FloorBelow(it.Position);
                if (it.Position.Y <= floor)
                {
                    it.Position.Y = floor;
                    it.Resting = true;
                }
            }
        }
    }
}
