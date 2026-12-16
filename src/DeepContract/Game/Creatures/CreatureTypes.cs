using Microsoft.Xna.Framework;

namespace DeepContract.Game.Creatures
{
    public enum CreatureKind { Lanternjaw, ReefShiver, KelpStrangler, HullCrawler, Leviathan, SiltRay, GlassEel, DriftBell, LureClam, Watcher }

    /// <summary>The shared behaviour states every creature moves between.</summary>
    public enum CreatureState { Idle, Patrol, Investigate, Chase, Attack, Flee, Stunned }

    /// <summary>
    /// Tunable numbers for one kind of creature. All the balancing lives in
    /// <see cref="CreatureCatalog"/>; the behaviour code only reads these.
    /// </summary>
    public sealed class CreatureDef
    {
        public CreatureKind Kind;
        public string Name;
        public float PatrolSpeed;
        public float ChaseSpeed;
        /// <summary>How quickly velocity follows the desired velocity (per second).</summary>
        public float Agility;
        /// <summary>How far it can see a lit diver (m). In the dark it sees only <see cref="DarkSight"/> of that.</summary>
        public float SightRange;
        /// <summary>Cosine of half the sight cone.</summary>
        public float SightCos;
        public float DarkSight = 0.35f;
        /// <summary>A noise of loudness 1 is heard from this far away (m).</summary>
        public float HearingRange;
        /// <summary>Radius the harpoon has to pass within to hit it.</summary>
        public float HitRadius;
        /// <summary>Stays this far above the seabed.</summary>
        public float Clearance;
        /// <summary>Air knocked out of the diver per attack (tank seconds).</summary>
        public float AirDamage;
        public bool StunImmune;
        public bool FlareImmune;
    }

    public static class CreatureCatalog
    {
        public static readonly CreatureDef Lanternjaw = new CreatureDef
        {
            Kind = CreatureKind.Lanternjaw, Name = "Lanternjaw",
            PatrolSpeed = 2f, ChaseSpeed = 5.6f, Agility = 3f,
            SightRange = 16f, SightCos = 0.5f, HearingRange = 14f, HitRadius = 1.4f, Clearance = 0.4f,
            AirDamage = 35f,
        };

        public static readonly CreatureDef ReefShiver = new CreatureDef
        {
            Kind = CreatureKind.ReefShiver, Name = "Reef Shiver swarm",
            PatrolSpeed = 1.8f, ChaseSpeed = 4.2f, Agility = 2.2f,
            SightRange = 18f, SightCos = 0.2f, DarkSight = 0.3f, HearingRange = 10f, HitRadius = 2.2f, Clearance = 1.5f,
            AirDamage = 3f, // per second while swarming
        };

        public static readonly CreatureDef KelpStrangler = new CreatureDef
        {
            Kind = CreatureKind.KelpStrangler, Name = "Kelp Strangler",
            PatrolSpeed = 0f, ChaseSpeed = 0f, Agility = 0f,
            SightRange = 6f, SightCos = -1f, HearingRange = 12f, HitRadius = 1.4f, Clearance = 0f,
            AirDamage = 1.2f, // per second while held
            FlareImmune = true,
        };

        public static readonly CreatureDef HullCrawler = new CreatureDef
        {
            Kind = CreatureKind.HullCrawler, Name = "Hull Crawler",
            PatrolSpeed = 1.4f, ChaseSpeed = 3.4f, Agility = 4f,
            SightRange = 30f, SightCos = -0.2f, DarkSight = 1f, HearingRange = 10f, HitRadius = 1.1f, Clearance = 0.35f,
            AirDamage = 20f,
        };

        public static readonly CreatureDef Leviathan = new CreatureDef
        {
            Kind = CreatureKind.Leviathan, Name = "Leviathan",
            PatrolSpeed = 3.2f, ChaseSpeed = 6.4f, Agility = 0.7f,
            SightRange = 10f, SightCos = 0.3f, DarkSight = 1f, HearingRange = 60f, HitRadius = 3f, Clearance = 6f,
            AirDamage = 0f, StunImmune = true, FlareImmune = true,
        };

        public static readonly CreatureDef SiltRay = new CreatureDef
        {
            Kind = CreatureKind.SiltRay, Name = "Silt Ray",
            PatrolSpeed = 1.6f, ChaseSpeed = 7f, Agility = 4f,
            SightRange = 0f, SightCos = 1f, HearingRange = 0f, HitRadius = 1.3f, Clearance = 0.1f,
            AirDamage = 18f,
        };

        public static readonly CreatureDef GlassEel = new CreatureDef
        {
            Kind = CreatureKind.GlassEel, Name = "Glass Eel",
            PatrolSpeed = 2.2f, ChaseSpeed = 5.2f, Agility = 2.4f,
            // Blind: it finds you by sound alone.
            SightRange = 0f, SightCos = 1f, DarkSight = 0f, HearingRange = 26f, HitRadius = 1.0f, Clearance = 1.5f,
            AirDamage = 22f, FlareImmune = true,
        };

        public static readonly CreatureDef DriftBell = new CreatureDef
        {
            Kind = CreatureKind.DriftBell, Name = "Drift Bell",
            PatrolSpeed = 0.45f, ChaseSpeed = 0.9f, Agility = 0.8f,
            SightRange = 0f, SightCos = 1f, HearingRange = 0f, HitRadius = 0.9f, Clearance = 3f,
            AirDamage = 4f, // per second while tangled
            FlareImmune = true,
        };

        public static readonly CreatureDef LureClam = new CreatureDef
        {
            Kind = CreatureKind.LureClam, Name = "Lure Clam",
            PatrolSpeed = 0f, ChaseSpeed = 0f, Agility = 0f,
            SightRange = 0f, SightCos = 1f, HearingRange = 0f, HitRadius = 1.1f, Clearance = 0f,
            AirDamage = 26f, FlareImmune = true,
        };

        public static readonly CreatureDef Watcher = new CreatureDef
        {
            Kind = CreatureKind.Watcher, Name = "Stillwater Watcher",
            PatrolSpeed = 1.1f, ChaseSpeed = 8f, Agility = 5f,
            SightRange = 46f, SightCos = -1f, DarkSight = 1f, HearingRange = 0f, HitRadius = 1.2f, Clearance = 1.5f,
            AirDamage = 30f,
        };
    }

    /// <summary>A diver as creatures see them. One per player (co-op adds more in Milestone 7).</summary>
    public sealed class Prey
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public bool Alive;
        public bool Surfaced;
        /// <summary>How much noise they're making right now (0 = still, ~0.3 swimming, ~0.8 sprinting, 1+ scooter).</summary>
        public float Noise;
        public float TorchPower;
        public Vector3 TorchPos;
        public Vector3 TorchDir;
        /// <summary>Currently held by a strangler (so others don't double up).</summary>
        public Creature GrabbedBy;
        /// <summary>What creatures can do to this diver.</summary>
        public IPreyEffects Effects;
    }

    /// <summary>Hooks creatures use to hurt, grab or eat a diver.</summary>
    public interface IPreyEffects
    {
        /// <summary>A hit: knocks air out of the tank and shoves the diver.</summary>
        void Hit(Creature by, float airLoss, Vector3 shove);
        /// <summary>Continuous air drain (tank seconds this frame).</summary>
        void Drain(Creature by, float airLoss);
        void Scare(float amount);
        void Grab(Creature by, Vector3 anchor);
        void Release(Creature by);
        /// <summary>Instant death.</summary>
        void Swallow(Creature by);
    }
}
