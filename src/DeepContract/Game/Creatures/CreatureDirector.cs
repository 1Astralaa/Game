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

        public void Spawn(int seed, GameWorld world, Prey[] prey, int contract = 1)
        {
            All.Clear();
            Noise.Clear();
            Distractions.Clear();
            W.World = world;
            W.Noise = Noise;
            W.Distractions = Distractions;
            W.Prey = prey;
            var rng = new SeededRandom(seed ^ 0x7E57);
            int n = 0;

            // A Lanternjaw beside every lure vent.
            foreach (var v in world.Vents.Vents)
            {
                if (!v.IsLure) continue;
                Vector3 lair = Ground(world, v.Position.X + rng.Range(-1f, 1f) * 2.6f, v.Position.Z + rng.Range(-1f, 1f) * 2.6f, 0.4f);
                if (Vector3.Distance(lair, v.Position) < 1.5f) lair = Ground(world, v.Position.X + 2.4f, v.Position.Z, 0.4f);
                All.Add(new Lanternjaw(v, lair, seed + n++));
            }

            // Shiver swarms: two on the reef (away from the boat), one in the kelp.
            // Later contracts are busier: an extra swarm and strangler per contract (capped).
            int extra = Math.Min(contract - 1, 3);
            float[] swarmX = { rng.Range(16f, 36f), rng.Range(-60f, -30f), rng.Range(60f, 100f), rng.Range(40f, 120f), rng.Range(-40f, 30f), rng.Range(70f, 140f) };
            for (int s = 0; s < 3 + extra; s++)
            {
                float x = swarmX[s];
                float z = rng.Range(-70f, 70f);
                All.Add(new ReefShiver(Ground(world, x, z, 4f), seed + n++));
            }

            // Kelp Stranglers in the kelp forest, not inside the wreck.
            for (int i = 0, tries = 0; i < 7 + extra && tries < 200; tries++)
            {
                float x = rng.Range(WorldLayout.KelpStartX + 12f, WorldLayout.WreckStartX - 6f), z = rng.Range(-90f, 90f);
                Vector3 root = Ground(world, x, z, 0f);
                if (world.InWreck(root, 4f)) continue;
                All.Add(new KelpStrangler(root, seed + n++));
                i++;
            }

            // A Hull Crawler in each of the big wrecks.
            for (int i = 1; i < world.Wrecks.Count; i++)
                All.Add(new HullCrawler(world.Wrecks[i], seed + n++));

            // And the thing in the abyss.
            Vector3 home = new Vector3(340f, 0f, rng.Range(-40f, 40f));
            home.Y = world.Seabed.HeightAt(home.X, home.Z) + 25f;
            Leviathan = new Leviathan(home, seed + n++);
            All.Add(Leviathan);
        }

        private static Vector3 Ground(GameWorld world, float x, float z, float above)
        {
            x = MathHelper.Clamp(x, WorldLayout.MinX + 10f, WorldLayout.MaxX - 10f);
            z = MathHelper.Clamp(z, WorldLayout.MinZ + 10f, WorldLayout.MaxZ - 10f);
            return new Vector3(x, world.Seabed.HeightAt(x, z) + above, z);
        }

        public void Update(float dt, float time)
        {
            W.Time = time;
            Noise.Update(dt);
            Distractions.Update(dt, W.World.Seabed, Noise);
            for (int i = 0; i < All.Count; i++) All[i].Update(dt, W);
        }

        /// <summary>Co-op crew member: creatures follow the host's snapshots instead of thinking.</summary>
        public void UpdatePuppets(float dt, float time)
        {
            W.Time = time;
            Noise.Update(dt);
            Distractions.Update(dt, W.World.Seabed, Noise);
            for (int i = 0; i < All.Count; i++) All[i].UpdatePuppet(dt, W);
        }

        public int IndexOf(Creature c) => c == null ? -1 : All.IndexOf(c);
        public Creature At(int index) => index >= 0 && index < All.Count ? All[index] : null;

        /// <summary>Slot of a prey in the crew array (255 = none).</summary>
        public byte PreySlot(Prey p)
        {
            if (p == null || W.Prey == null) return 255;
            for (int i = 0; i < W.Prey.Length; i++) if (W.Prey[i] == p) return (byte)i;
            return 255;
        }

        public Prey PreyAt(int slot) => W.Prey != null && slot < W.Prey.Length ? W.Prey[slot] : null;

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
                Add(it.Center, it.Def == target ? SonarKind.Target : SonarKind.Salvage);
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
            foreach (var c in All)
                sb.AppendLine(FormattableString.Invariant($"{c.Def.Kind},{c.Position.X:0.0},{c.Position.Y:0.0},{c.Position.Z:0.0},{c.State}"));
            return sb.ToString();
        }

        public void Clear()
        {
            Noise.Clear();
            Distractions.Clear();
        }
    }
}
