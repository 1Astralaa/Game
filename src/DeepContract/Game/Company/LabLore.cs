using System;
using System.Collections.Generic;
using DeepContract.Game.Core;

namespace DeepContract.Game.Company
{
    /// <summary>One research log, recovered from a lab terminal.</summary>
    public sealed class LabLog
    {
        public string Station = "";
        public string Title = "";
        public string Author = "";
        public string Date = "";
        public string Body = "";
    }

    /// <summary>
    /// What happened to Nereid Biogenics, told by the people who worked in its seafloor
    /// stations. Each abandoned lab holds one log on its terminal; the lab is named after
    /// the station the log came from. Recovered logs are kept in the player's Archive.
    /// </summary>
    public static class LabLore
    {
        public static readonly LabLog[] Logs =
        {
            new LabLog { Station = "Thetis Deep", Title = "Welcome aboard", Author = "Dr. Ines Varga, Station Director", Date = "3 March 2008",
                Body = "Thetis is open. Eleven of us, nine modules, one hundred and forty metres of water overhead. The board calls it 'the future of marine biotechnology'. I call it the quietest office in the world. Our brief: engineer organisms that clean, light and feed the stations themselves. Self-sustaining sea. Engineering the living sea, as the posters say." },
            new LabLog { Station = "Psamathe Hatchery", Title = "Feeding trial 12", Author = "R. Okafor, aquaculture tech", Date = "19 June 2008",
                Body = "Batch 12 of the hull-cleaner fish did exactly what we asked: stripped the algae off module C in four days. Then they started on the rubber seals. Then the hose lagging. They're drawn to the work lights. Recommend we stop calling them 'cleaners' in the reports." },
            new LabLog { Station = "Doris Kelp Farm", Title = "Growth rates", Author = "Dr. Hal Brennan", Date = "2 September 2008",
                Body = "The biofuel kelp is growing at nine times the wild rate. Excellent. Some clumps are darker than the rest and grow towards movement rather than light. Less excellent. Lost a fin to one this morning. Just the fin. Filing it as a supply issue." },
            new LabLog { Station = "Amphitrite Array", Title = "Project LANTERN", Author = "M. Delacroix, bioengineer", Date = "11 November 2008",
                Body = "LANTERN works. The jellyfish carry the photophore genes stably and glow for weeks. We switched off the corridor lights in module B and read by jellyfish all evening. Note for the board: they drift towards any other light source, including divers' torches. The threads sting. Note for the divers: wear the gloves." },
            new LabLog { Station = "Galatea Annex", Title = "Pearl yield", Author = "Dr. Sun-hee Park", Date = "28 January 2009",
                Body = "The giant clam splice is producing pearls in eight months instead of eight years. The board is delighted. The clams have also learned to hold the pearl out on a fleshy stalk, like bait. I have not told the board that the clams appear to have learned anything." },
            new LabLog { Station = "Kymo Outflow", Title = "Outflow sampling", Author = "J. Whitlock, environmental compliance", Date = "6 April 2009",
                Body = "Growth factor concentrations at the outflow pipe are three hundred times the permitted limit. The local lanternjaws are now the size of a car. I have raised this four times. Management says the outflow is 'within corporate tolerance'. I have asked what corporate tolerance is. No reply." },
            new LabLog { Station = "Thetis Deep", Title = "The NB-strains", Author = "Dr. Ines Varga, Station Director", Date = "17 July 2009",
                Body = "The board wants product lines, so the lines have names now. NB-L7, the glowing one. NB-G2, the big one. NB-P4, the white marker line we use to tell our animals from wild ones. And NB-X1, which officially doesn't exist, which Galatea won't discuss, and which I saw through the module E porthole last night looking back at me." },
            new LabLog { Station = "Speio Station", Title = "Night shift", Author = "T. Amari, night technician", Date = "2 October 2009",
                Body = "Something tall standing outside the moon pool again. It doesn't move when I look at it. I looked away to log it and when I looked back it was closer to the glass. I have put a lamp on it and I'm not taking my eyes off the screen until the day shift comes down. If this log ends mid-sentence please don't" },
            new LabLog { Station = "Galatea Annex", Title = "Containment notice", Author = "Nereid Biogenics Legal", Date = "14 December 2009",
                Body = "Effective immediately, the terms 'escape', 'release', 'loose' and 'oh no' are not to be used in station logs. Specimens that are not in their tanks are to be described as 'in the extended habitat'. Thank you for your cooperation." },
            new LabLog { Station = "Doris Kelp Farm", Title = "Storm damage", Author = "Dr. Hal Brennan", Date = "9 March 2010",
                Body = "The March storm cracked three tanks in module D and the moon pool grate. Most of the LANTERN jellies are gone. So are the eels from G-row. The kelp got into the cable ducts. Head office says repairs are 'under review'. Head office is on dry land." },
            new LabLog { Station = "Glauke Observatory", Title = "Sonar contact", Author = "L. Fischer, acoustics", Date = "30 May 2010",
                Body = "Long return on the deep array at 03:12. Two hundred metres of something, moving slowly along the drop. It went silent when our pumps were off and turned towards us when they came back on. I've shut down every pump I can. It hunts by sound. I am typing very quietly." },
            new LabLog { Station = "Thetis Deep", Title = "The Asset", Author = "Board memo (forwarded)", Date = "21 August 2010",
                Body = "The board has reviewed the acoustics report concerning the large organism near the Thetis drop. Going forward it will be referred to as 'the Asset'. Under no circumstances is the Asset to be harmed, studied by third parties, or mentioned to the insurers. Productivity targets are unchanged." },
            new LabLog { Station = "Psamathe Hatchery", Title = "Last batch", Author = "R. Okafor, aquaculture tech", Date = "4 January 2011",
                Body = "Released the last hull-cleaner batch outside rather than destroy them. Probably a mistake. They're a cloud of silver around the hatchery now and they go for anyone with a light on. If you're reading this: torch off, keep still, they lose interest. Sorry." },
            new LabLog { Station = "Speio Station", Title = "Evacuation order", Author = "Station tannoy (transcript)", Date = "11 February 2011",
                Body = "This is not a drill. All personnel to the surface by the nearest moon pool. Leave samples. Leave data cores. Leave everything. The Thetis incident is not to be discussed on open channels. Nereid Biogenics thanks you for your service and reminds you of your non-disclosure agreement." },
            new LabLog { Station = "Amphitrite Array", Title = "Left behind", Author = "M. Delacroix, bioengineer", Date = "11 February 2011",
                Body = "The boat came for the others. I stayed to save the LANTERN cores. The jellies are lighting the corridor for me, the way they used to. It's very beautiful down here, actually. Somebody should come back for the data one day. Somebody should come back for me." },
            new LabLog { Station = "Kymo Outflow", Title = "Recovery Division", Author = "Nereid Biogenics, internal", Date = "1 September 2026",
                Body = "Recovery Division is hereby established to retrieve proprietary research from the decommissioned seafloor programme. Contract surveyors will catalogue specimens and recover data cores. Surveyors are to be told the stations were closed for 'commercial reasons'. Surveyors are not to be told about the Asset." },
        };

        public static int Count => Logs.Length;

        public static LabLog Get(int i) => Logs[((i % Logs.Length) + Logs.Length) % Logs.Length];

        /// <summary>The plaque by a lab's hatch, shown when you swim in.</summary>
        public static string Plaque(int log) => Get(log).Station switch
        {
            "Thetis Deep" => "NEREID BIOGENICS · THETIS DEEP · MODULE E · AUTHORISED STAFF ONLY.",
            "Psamathe Hatchery" => "NEREID BIOGENICS · PSAMATHE HATCHERY · KEEP LIGHTS LOW.",
            "Doris Kelp Farm" => "NEREID BIOGENICS · DORIS KELP FARM · MIND THE DARK CLUMPS.",
            "Amphitrite Array" => "NEREID BIOGENICS · AMPHITRITE ARRAY · PROJECT LANTERN.",
            "Galatea Annex" => "NEREID BIOGENICS · GALATEA ANNEX · THIS FACILITY DOES NOT EXIST.",
            "Kymo Outflow" => "NEREID BIOGENICS · KYMO OUTFLOW · WITHIN CORPORATE TOLERANCE.",
            "Speio Station" => "NEREID BIOGENICS · SPEIO STATION · DON'T LOOK AWAY.",
            "Glauke Observatory" => "NEREID BIOGENICS · GLAUKE OBSERVATORY · QUIET PLEASE.",
            _ => "NEREID BIOGENICS · ENGINEERING THE LIVING SEA.",
        };

        private static HashSet<int> Parse(string list)
        {
            var set = new HashSet<int>();
            if (string.IsNullOrEmpty(list)) return set;
            foreach (var part in list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (int.TryParse(part, out int n)) set.Add(n);
            return set;
        }

        private static string Join(HashSet<int> set)
        {
            var list = new List<int>(set);
            list.Sort();
            return string.Join(",", list);
        }

        public static bool Found(Settings s, int i) => Parse(s.LogsFound).Contains(i);
        public static int FoundCount(Settings s) => Parse(s.LogsFound).Count;
        public static bool Unread(Settings s, int i) => Found(s, i) && !Parse(s.LogsRead).Contains(i);

        public static bool AnyUnread(Settings s)
        {
            var found = Parse(s.LogsFound);
            var read = Parse(s.LogsRead);
            foreach (int i in found) if (!read.Contains(i)) return true;
            return false;
        }

        /// <summary>Adds a log to the archive. True if it's new.</summary>
        public static bool Unlock(Settings s, int i)
        {
            i = ((i % Logs.Length) + Logs.Length) % Logs.Length;
            var found = Parse(s.LogsFound);
            if (!found.Add(i)) return false;
            s.LogsFound = Join(found);
            return true;
        }

        public static void MarkRead(Settings s, int i)
        {
            var read = Parse(s.LogsRead);
            if (read.Add(i)) s.LogsRead = Join(read);
        }
    }
}
