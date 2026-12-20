using System;
using System.Collections.Generic;
using DeepContract.Game.Creatures;
using DeepContract.Game.Loot;
using DeepContract.Game.World;

namespace DeepContract.Game.Company
{
    /// <summary>What a survey order asks for.</summary>
    public enum OrderKind { ScanSpecies, ScanStrain, DownloadLogs, ReachDepth, RecoverTarget, EnterLabs }

    /// <summary>One of the day's survey orders from Nereid Recovery Division.</summary>
    public sealed class SurveyOrder
    {
        public OrderKind Kind;
        public int Goal;
        public int Progress;
        public int Reward;
        public string Text = "";
        public bool Done => Progress >= Goal;
    }

    /// <summary>
    /// The ocean of the day. Every real-world day (UTC) the sea is generated again from a
    /// seed made from the date, so everyone diving on the same day explores the same water,
    /// and tomorrow it's all new. Each day also comes with a few survey orders.
    /// </summary>
    public sealed class DailySurvey
    {
        /// <summary>Survey number: day 1 was the first of January 2026.</summary>
        public int Number;
        /// <summary>The UTC date of this ocean, "yyyy-MM-dd".</summary>
        public string Date = "";
        public int Seed;
        public readonly List<SurveyOrder> Orders = new List<SurveyOrder>(4);

        /// <summary>The Nereid item Recovery wants back today (placed somewhere in the ocean).</summary>
        public ItemDef Target;
        public int TargetsRequired = 1;
        public int TargetsDeposited;

        /// <summary>Species (and strains) whose scans have been uploaded today: kind * 8 + strain.</summary>
        public readonly HashSet<int> Scanned = new HashSet<int>();
        /// <summary>Lab terminals whose logs have been uploaded today (by lab id).</summary>
        public readonly HashSet<int> Logs = new HashSet<int>();
        /// <summary>Labs entered today (by lab id).</summary>
        public readonly HashSet<int> LabsEntered = new HashSet<int>();
        public float Deepest;
        public int ResearchToday;

        public bool TargetsDone => TargetsDeposited >= TargetsRequired;
        public bool AllDone
        {
            get
            {
                foreach (var o in Orders) if (!o.Done) return false;
                return Orders.Count > 0;
            }
        }

        private static readonly DateTime Epoch = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>Today's date (UTC) as "yyyy-MM-dd".</summary>
        public static string TodayKey() => DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Time until the ocean changes (UTC midnight).</summary>
        public static TimeSpan UntilTomorrow() => DateTime.UtcNow.Date.AddDays(1) - DateTime.UtcNow;

        /// <summary>The world seed for a date.</summary>
        public static int SeedFor(string date)
        {
            unchecked
            {
                int h = (int)2166136261;
                foreach (char c in date) h = (h ^ c) * 16777619;
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return h & 0x7fffffff;
            }
        }

        /// <summary>Items Recovery Division asks for, by how deep they are.</summary>
        private static readonly string[] Targets = { "specimen_jar", "data_core", "sample_case", "prototype_regulator", "mutagen_vial", "nereid_badge" };

        /// <summary>The survey for a date (orders, target and seed all follow from it).</summary>
        public static DailySurvey For(string date)
        {
            var s = new DailySurvey { Date = date, Seed = SeedFor(date) };
            if (DateTime.TryParseExact(date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out DateTime d))
                s.Number = Math.Max(1, (int)(d.Date - Epoch).TotalDays + 1);
            else s.Number = 1;

            var rng = new SeededRandom(s.Seed ^ 0x0DE5);
            s.Target = ItemCatalog.Get(Targets[rng.RangeInt(0, Targets.Length)]);
            s.TargetsRequired = 1;

            int species = rng.RangeInt(3, 6);
            s.Orders.Add(new SurveyOrder { Kind = OrderKind.ScanSpecies, Goal = species, Reward = 60 + species * 30, Text = $"Scan {species} different species" });
            s.Orders.Add(new SurveyOrder { Kind = OrderKind.RecoverTarget, Goal = 1, Reward = 220, Text = $"Recover a {s.Target.Name} for Recovery Division" });
            if (rng.Chance(0.5f))
                s.Orders.Add(new SurveyOrder { Kind = OrderKind.ScanStrain, Goal = 1, Reward = 260, Text = "Scan a mutated strain" });
            else
            {
                int depth = rng.RangeInt(6, 15) * 10;
                s.Orders.Add(new SurveyOrder { Kind = OrderKind.ReachDepth, Goal = depth, Reward = depth * 2, Text = $"Reach {depth} m" });
            }
            if (rng.Chance(0.5f))
            {
                int logs = rng.RangeInt(1, 3);
                s.Orders.Add(new SurveyOrder { Kind = OrderKind.DownloadLogs, Goal = logs, Reward = 120 + logs * 80, Text = logs == 1 ? "Recover a research log from a Nereid lab" : $"Recover {logs} research logs from Nereid labs" });
            }
            else
            {
                int labs = rng.RangeInt(1, 4);
                s.Orders.Add(new SurveyOrder { Kind = OrderKind.EnterLabs, Goal = labs, Reward = 90 + labs * 60, Text = labs == 1 ? "Enter an abandoned Nereid lab" : $"Enter {labs} abandoned Nereid labs" });
            }
            return s;
        }

        public static int ScanKey(CreatureKind kind, int strain) => (int)kind * 8 + strain;

        /// <summary>
        /// Brings each order's progress up to date. Returns the reward for any order that
        /// has just been completed (and fills <paramref name="completed"/> with its text).
        /// </summary>
        public int Refresh(List<string> completed)
        {
            int species = 0, strains = 0;
            var seen = new HashSet<int>();
            foreach (int k in Scanned)
            {
                if (seen.Add(k / 8)) species++;
                if (k % 8 != 0) strains++;
            }
            int reward = 0;
            foreach (var o in Orders)
            {
                bool was = o.Done;
                o.Progress = o.Kind switch
                {
                    OrderKind.ScanSpecies => species,
                    OrderKind.ScanStrain => strains,
                    OrderKind.DownloadLogs => Logs.Count,
                    OrderKind.ReachDepth => (int)Deepest,
                    OrderKind.RecoverTarget => TargetsDeposited,
                    OrderKind.EnterLabs => LabsEntered.Count,
                    _ => 0,
                };
                if (!was && o.Done)
                {
                    reward += o.Reward;
                    completed?.Add(o.Text);
                }
            }
            return reward;
        }
    }

    /// <summary>One discovery held in the scanner's memory until it's uploaded at the boat.</summary>
    public struct ResearchEntry
    {
        public const byte Scan = 0, Log = 1;
        /// <summary>Co-op only (crew to host): entered a lab (key = lab id), or reached a depth (key = metres).</summary>
        public const byte Lab = 2, Depth = 3;
        public byte Type;
        /// <summary>Scan: <see cref="DailySurvey.ScanKey"/>. Log: the lab's id.</summary>
        public int Key;
        public int Value;
    }
}
