using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using DeepContract.Game.Loot;
using DeepContract.Game.Oxygen;
using DeepContract.Game.World;

namespace DeepContract.Game.Creatures
{
    /// <summary>What a sonar ping found.</summary>
    public enum SonarKind { Salvage, Target, Vent, Creature, Leviathan }

    public struct SonarContact
    {
        public Vector3 Position;
        public SonarKind Kind;
    }

    /// <summary>
    /// Owns every creature on the dive site: places them (seeded), runs them each frame,
    /// and answers the tools that affect them (harpoon shots, sonar pings). Also owns the
    /// noise and flare/noise-maker systems they sense.
    /// </summary>
    public sealed class CreatureDirector
    {
        public const float HarpoonRange = 14f;
        public const float HarpoonStun = 6f;
        public const float SonarRange = 60f;
        public const float SonarShowSeconds = 6f;

        public readonly List<Creature> All = new List<Creature>();
        public readonly NoiseSystem Noise = new NoiseSystem();
        public readonly Distractions Distractions = new Distractions();
        public readonly CreatureWorld W = new CreatureWorld();
        public Leviathan Leviathan { get; private set; }

        /// <summary>The last harpoon shot, for drawing the line (from, to, when).</summary>
        public Vector3 ShotFrom, ShotTo;
        public float ShotTime = -100f;

        public readonly SonarContact[] Contacts = new SonarContact[64];
        public int ContactCount;
        public float PingTime = -100f;
        public Vector3 PingOrigin;

        /// <summary>Regions whose creatures have been placed, in order (co-op crew follow the host's list).</summary>
        public readonly List<long> Regions = new List<long>(32);
        private readonly HashSet<long> _regionSet = new HashSet<long>();
        private int _seed;
        private int _contract = 1;

        /// <summary>Creatures further than this from every diver doze (no thinking, not sent to the crew).</summary>
        public const float AwakeRange = 230f;

        /// <summary>The first few minutes of every shift: nothing hunts, so the crew can get their bearings.</summary>
        public const float GraceSeconds = 180f;

        /// <summary>Set each frame by the game: true during the grace period.</summary>
        public bool Calm;

        private Prey[] _prey;
        private static readonly Prey[] NoPrey = Array.Empty<Prey>();

        /// <summary>
        /// A new day (or site): clears the water. Creatures are placed region by region as
        /// divers come near (see <see cref="ActivateRegion"/>), from the seed, so every co-op
        /// peer places the same ones in the same order.
        /// </summary>
        public void Reset(int seed, GameWorld world, Prey[] prey, int contract = 1)
        {
            All.Clear();
            Regions.Clear();
            _regionSet.Clear();
            Noise.Clear();
            Distractions.Clear();
            Leviathan = null;
            W.World = world;
            W.Noise = Noise;
            W.Distractions = Distractions;
            W.Prey = prey;
            _prey = prey;
            _seed = seed;
            _contract = contract;
        }

        public bool HasRegion(long key) => _regionSet.Contains(key);

        /// <summary>Places a region's creatures (once). Busier on later contracts.</summary>
        public void ActivateRegion(int rx, int rz)
        {
            long key = WorldLayout.Key(rx, rz);
            if (!_regionSet.Add(key)) return;
            Regions.Add(key);
            GameWorld world = W.World;
            Region region = world.RegionAt(rx, rz);
            int firstNew = All.Count;
            var rng = SeededRandom.For(_seed ^ 0x7E57, rx, rz, 11);
            int n = Noise_Seed(rx, rz);
            int extra = Math.Min(_contract - 1, 3);
            float x0 = rx * WorldLayout.RegionSize, z0 = rz * WorldLayout.RegionSize;

            // A Lanternjaw beside every lure vent.
            foreach (var v in region.Vents)
            {
                if (!v.IsLure) continue;
                Vector3 lair = Ground(world, v.Position.X + rng.Range(-1f, 1f) * 2.6f, v.Position.Z + rng.Range(-1f, 1f) * 2.6f, 0.4f);
                if (Vector3.Distance(lair, v.Position) < 1.5f) lair = Ground(world, v.Position.X + 2.4f, v.Position.Z, 0.4f);
                All.Add(new Lanternjaw(v, lair, n++));
            }

            // Shiver swarms on the reef and in the kelp, not right under the boat.
            for (int k = 0; k < 9 + extra; k++)
            {
                float x = x0 + rng.Range(6f, WorldLayout.RegionSize - 6f), z = z0 + rng.Range(6f, WorldLayout.RegionSize - 6f);
                float roll = rng.NextFloat();
                Zone zone = WorldLayout.ZoneAt(x, z);
                if (zone > Zone.Kelp || roll > 0.6f || x * x + z * z < 45f * 45f) continue;
                All.Add(new ReefShiver(Ground(world, x, z, 4f), n++));
            }

            // Kelp Stranglers in the kelp forest, not inside a wreck.
            for (int k = 0; k < 28 + extra * 2; k++)
            {
                float x = x0 + rng.Range(4f, WorldLayout.RegionSize - 4f), z = z0 + rng.Range(4f, WorldLayout.RegionSize - 4f);
                float roll = rng.NextFloat();
                if (WorldLayout.ZoneAt(x, z) != Zone.Kelp || roll > 0.85f) continue;
                if (WorldLayout.ProfileX(x, z) < WorldLayout.KelpStartX + 10f) continue;
                Vector3 root = Ground(world, x, z, 0f);
                if (world.InWreck(root, 4f)) continue;
                All.Add(new KelpStrangler(root, n++));
            }

            // A Hull Crawler in every wreck, and often a second one.
            foreach (var w in region.Wrecks)
            {
                All.Add(new HullCrawler(w, n++));
                if (rng.NextFloat() < 0.45f) All.Add(new HullCrawler(w, n++));
            }

            PlaceNewcomers(world, rx, rz, x0, z0, extra, ref n);

            // And now and then, the thing in the abyss.
            {
                float x = x0 + rng.Range(16f, WorldLayout.RegionSize - 16f), z = z0 + rng.Range(16f, WorldLayout.RegionSize - 16f);
                float roll = rng.NextFloat();
                if (WorldLayout.ProfileX(x, z) > Leviathan.TerritoryX + 70f && roll < 0.6f)
                {
                    Vector3 home = new Vector3(x, 0f, z);
                    home.Y = world.Seabed.HeightAt(x, z) + 25f;
                    var levi = new Leviathan(home, n++);
                    All.Add(levi);
                    Leviathan ??= levi;
                }
            }

            // Nereid's experiments got loose: now and then one is a mutated strain. Decided from
            // the seed, so every diver in a crew sees the same ones.
            for (int i = firstNew; i < All.Count; i++)
            {
                Creature c = All[i];
                if (c is Leviathan) continue;
                uint h = (uint)DeepContract.Game.World.Noise.HashInt(rx * 31 + i, rz, 0x57A1, _seed);
                float roll = (h & 0xFFFF) / 65536f;
                // Deeper water was where the labs worked hardest.
                float chance = 0.10f + 0.10f * WorldLayout.SmoothStep(WorldLayout.WreckStartX, WorldLayout.AbyssStartX, WorldLayout.ProfileX(c.Position.X, c.Position.Z));
                if (roll < chance) c.Strain = (byte)(1 + (h >> 16) % Strains.Count);
            }
        }

        /// <summary>
        /// Silt Rays on open sand, Glass Eels in the deep water past the wrecks, and groups of
        /// Drift Bells over the kelp and the wreck plain. (Their own random stream, so adding them
        /// didn't move anything placed above.)
        /// </summary>
        private void PlaceNewcomers(GameWorld world, int rx, int rz, float x0, float z0, int extra, ref int n)
        {
            var rng = SeededRandom.For(_seed ^ 0x5EA5, rx, rz, 13);
            float size = WorldLayout.RegionSize;

            for (int k = 0; k < 7 + extra; k++)
            {
                float x = x0 + rng.Range(5f, size - 5f), z = z0 + rng.Range(5f, size - 5f);
                float roll = rng.NextFloat();
                Zone zone = WorldLayout.ZoneAt(x, z);
                if ((zone != Zone.Reef && zone != Zone.Wreck) || roll > 0.55f || x * x + z * z < 40f * 40f) continue;
                Vector3 at = Ground(world, x, z, 0.1f);
                if (world.InWreck(at, 5f)) continue;
                All.Add(new SiltRay(at, n++));
            }

            for (int k = 0; k < 4 + extra; k++)
            {
                float x = x0 + rng.Range(10f, size - 10f), z = z0 + rng.Range(10f, size - 10f);
                float roll = rng.NextFloat();
                Zone zone = WorldLayout.ZoneAt(x, z);
                bool deep = zone == Zone.Cliff || zone == Zone.Abyss;
                if (!(deep && roll < 0.7f) && !(zone == Zone.Wreck && roll < 0.2f)) continue;
                float ground = world.Seabed.HeightAt(x, z);
                All.Add(new GlassEel(new Vector3(x, MathF.Min(ground + rng.Range(5f, 14f), -4f), z), n++));
            }

            for (int k = 0; k < 3 + extra; k++)
            {
                float x = x0 + rng.Range(10f, size - 10f), z = z0 + rng.Range(10f, size - 10f);
                float roll = rng.NextFloat();
                int count = 3 + (int)(rng.NextFloat() * 3f);
                Zone zone = WorldLayout.ZoneAt(x, z);
                if ((zone != Zone.Kelp && zone != Zone.Wreck && zone != Zone.Cliff) || roll > 0.55f || x * x + z * z < 50f * 50f) continue;
                for (int i = 0; i < count; i++)
                {
                    float bx = x + rng.Range(-4f, 4f), bz = z + rng.Range(-4f, 4f);
                    float ground = world.Seabed.HeightAt(bx, bz);
                    All.Add(new DriftBell(new Vector3(bx, MathF.Min(ground + rng.Range(4f, 10f), -3f), bz), n++));
                }
            }

            // v0.18: lure clams on the seabed from the kelp outwards, watchers past the drop.
            var more = SeededRandom.For(_seed ^ 0x18C1, rx, rz, 17);
            for (int k = 0; k < 4 + extra; k++)
            {
                float x = x0 + more.Range(6f, size - 6f), z = z0 + more.Range(6f, size - 6f);
                float roll = more.NextFloat();
                Zone zone = WorldLayout.ZoneAt(x, z);
                if (zone == Zone.Reef || roll > 0.45f || x * x + z * z < 50f * 50f) continue;
                Vector3 at = Ground(world, x, z, 0f);
                if (world.InWreck(at, 3f)) continue;
                All.Add(new LureClam(at, n++));
            }
            for (int k = 0; k < 2 + extra; k++)
            {
                float x = x0 + more.Range(10f, size - 10f), z = z0 + more.Range(10f, size - 10f);
                float roll = more.NextFloat();
                Zone zone = WorldLayout.ZoneAt(x, z);
                bool deep = zone == Zone.Cliff || zone == Zone.Abyss;
                if (!(deep && roll < 0.5f) && !(zone == Zone.Wreck && roll < 0.08f)) continue;
                if (x * x + z * z < 80f * 80f) continue;
                float ground = world.Seabed.HeightAt(x, z);
                All.Add(new Watcher(new Vector3(x, MathF.Min(ground + more.Range(3f, 8f), -4f), z), n++));
            }
        }

        private int Noise_Seed(int rx, int rz) => World.Noise.HashInt(rx, rz, 0x7E57, _seed);

        /// <summary>The Leviathan nearest a point (there can be several out in the abyss), or null.</summary>
        public Leviathan NearestLeviathan(Vector3 p)
        {
            Leviathan best = null;
            float bestSq = float.MaxValue;
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i] is not Leviathan l) continue;
                float d = Vector3.DistanceSquared(l.Head, p);
                if (d < bestSq) { bestSq = d; best = l; }
            }
            return best;
        }

        private static Vector3 Ground(GameWorld world, float x, float z, float above)
            => new Vector3(x, world.Seabed.HeightAt(x, z) + above, z);

        /// <summary>True if a creature is close enough to any living diver to be worth running.</summary>
        public bool IsAwake(Creature c)
        {
            if (c.Target != null) return true;
            Prey[] prey = _prey;
            if (prey == null) return true;
            Vector3 p = c.Position;
            for (int i = 0; i < prey.Length; i++)
            {
                Prey q = prey[i];
                if (q == null || !q.Alive) continue;
                if (Vector3.DistanceSquared(q.Position, p) < AwakeRange * AwakeRange) return true;
            }
            return false;
        }

        public void Update(float dt, float time)
        {
            W.Time = time;
            // During the grace period creatures sense nobody at all.
            W.Calm = Calm;
            W.Prey = Calm ? NoPrey : _prey;
            Noise.Update(dt);
            Distractions.Update(dt, W.World.Seabed, Noise);
            for (int i = 0; i < All.Count; i++)
                if (IsAwake(All[i])) All[i].Update(dt, W);
        }

        /// <summary>Co-op crew member: creatures follow the host's snapshots instead of thinking.</summary>
        public void UpdatePuppets(float dt, float time)
        {
            W.Time = time;
            Noise.Update(dt);
            Distractions.Update(dt, W.World.Seabed, Noise);
            for (int i = 0; i < All.Count; i++)
                if (IsAwake(All[i])) All[i].UpdatePuppet(dt, W);
        }

        public int IndexOf(Creature c) => c == null ? -1 : All.IndexOf(c);
        public Creature At(int index) => index >= 0 && index < All.Count ? All[index] : null;

        /// <summary>Slot of a prey in the crew array (255 = none).</summary>
        public byte PreySlot(Prey p)
        {
            if (p == null || _prey == null) return 255;
            for (int i = 0; i < _prey.Length; i++) if (_prey[i] == p) return (byte)i;
            return 255;
        }

        public Prey PreyAt(int slot) => _prey != null && slot < _prey.Length ? _prey[slot] : null;

        /// <summary>The strangler holding this diver, if any.</summary>
        public KelpStrangler HolderOf(Prey p) => p.GrabbedBy as KelpStrangler;

        /// <summary>Fires the stun harpoon along a ray. Returns what it hit (null on a miss).</summary>
        public Creature FireHarpoon(Vector3 from, Vector3 dir, float time, out bool stunned)
        {
            stunned = false;
            Creature best = null;
            float bestT = HarpoonRange;
            foreach (var c in All)
            {
                if (c is Leviathan levi)
                {
                    Vector3[] j = levi.Spine;
                    for (int i = 0; i < j.Length; i += 2)
                        if (RaySphere(from, dir, j[i], c.Def.HitRadius, out float tl) && tl < bestT) { bestT = tl; best = c; }
                }
                else if (c is GlassEel eel)
                {
                    Vector3[] j = eel.Spine;
                    for (int i = 0; i < j.Length; i += 2)
                        if (RaySphere(from, dir, j[i], c.Def.HitRadius, out float te) && te < bestT) { bestT = te; best = c; }
                }
                else if (c is ReefShiver)
                {
                    if (RaySphere(from, dir, c.Position, c.Def.HitRadius, out float ts) && ts < bestT) { bestT = ts; best = c; }
                }
                else if (RaySphere(from, dir, c.HitCenter, c.Def.HitRadius, out float t) && t < bestT) { bestT = t; best = c; }
            }

            // Stop at the seabed.
            float end = best != null ? bestT : HarpoonRange;
            for (float t = 0.5f; t < end; t += 0.5f)
            {
                Vector3 p = from + dir * t;
                if (p.Y < W.World.Seabed.HeightAt(p.X, p.Z)) { end = t; best = null; break; }
            }

            ShotFrom = from;
            ShotTo = from + dir * end;
            ShotTime = time;
            Noise.Emit(from, 0.5f);
            if (best != null) stunned = best.Stun(HarpoonStun);
            return best;
        }

        private static bool RaySphere(Vector3 o, Vector3 d, Vector3 c, float r, out float t)
        {
            Vector3 oc = c - o;
            t = Vector3.Dot(oc, d);
            if (t < 0f) return false;
            float distSq = oc.LengthSquared() - t * t;
            return distSq <= r * r;
        }

        /// <summary>A sonar ping: records salvage, vents and creatures within range, and is very loud.</summary>
        public void Ping(Vector3 origin, float time, ItemManager items, ItemDef target)
        {
            ContactCount = 0;
            PingTime = time;
            PingOrigin = origin;
            Noise.Emit(origin, 1.2f, 1.2f);
            float rSq = SonarRange * SonarRange;

            foreach (var c in All)
            {
                if (!c.Detectable) continue;
                Vector3 p = c is Leviathan l ? l.Head : c.HitCenter;
                if (Vector3.DistanceSquared(p, origin) > rSq) continue;
                Add(p, c is Leviathan ? SonarKind.Leviathan : SonarKind.Creature);
            }
            foreach (var v in W.World.Vents.Vents)
            {
                // Lures look exactly like air on sonar. That's the point of them.
                if (Vector3.DistanceSquared(v.Position, origin) > rSq) continue;
                Add(v.Position + new Vector3(0f, 1f, 0f), SonarKind.Vent);
            }
            var list = items.Items;
            for (int i = 0; i < list.Count; i++)
            {
                WorldItem it = list[i];
                if (it.State != ItemState.InWorld || !it.Def.IsSalvage) continue;
                if (Vector3.DistanceSquared(it.Position, origin) > rSq) continue;
                Add(it.Center, it.Def == target || it.Def == ItemCatalog.CargoPod ? SonarKind.Target : SonarKind.Salvage);
            }

            void Add(Vector3 p, SonarKind k)
            {
                if (ContactCount >= Contacts.Length) return;
                Contacts[ContactCount++] = new SonarContact { Position = p, Kind = k };
            }
        }

        /// <summary>For testing: "kind, x, y, z, state" per creature.</summary>
        public string Describe()
        {
            var sb = new System.Text.StringBuilder();
            var colliders = W.World?.Colliders;
            foreach (var c in All)
            {
                // How far the walls would push it out: anything much above zero means it's stuck in one.
                float embedded = 0f;
                if (colliders != null)
                {
                    Vector3 p = c.Position, v = Vector3.Zero;
                    colliders.Resolve(ref p, 0.3f, ref v);
                    embedded = Vector3.Distance(p, c.Position);
                }
                sb.AppendLine(FormattableString.Invariant($"{c.Def.Kind},{c.Position.X:0.0},{c.Position.Y:0.0},{c.Position.Z:0.0},{c.State},{(c.Target != null ? "T" : "-")},{c.NearBoatSeconds:0},emb={embedded:0.00}"));
            }
            return sb.ToString();
        }

        public void Clear()
        {
            Noise.Clear();
            Distractions.Clear();
        }
    }
}
