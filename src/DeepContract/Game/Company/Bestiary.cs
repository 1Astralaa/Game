using System;
using System.Collections.Generic;
using DeepContract.Game.Core;
using DeepContract.Game.Creatures;

namespace DeepContract.Game.Company
{
    /// <summary>One creature's page in the Company's field guide.</summary>
    public sealed class BestiaryEntry
    {
        public CreatureKind Kind;
        public string Name = "";
        /// <summary>The Company's filing name, Latin-ish.</summary>
        public string Filed = "";
        public string Habitat = "";
        /// <summary>1 (nuisance) to 5 (do not engage).</summary>
        public int Danger;
        public string Notes = "";
        public string[] Advice = Array.Empty<string>();
        /// <summary>A line from a contractor who met it.</summary>
        public string Quote = "";
        /// <summary>What Nereid Biogenics' own files say about it.</summary>
        public string Origin = "";
    }

    /// <summary>
    /// The bestiary: one entry per kind of creature, unlocked the first time you meet one
    /// (see it up close in your light, or get hurt by it). What you've found is kept in the
    /// settings, so it stays between runs and in co-op each diver fills in their own.
    /// </summary>
    public static class Bestiary
    {
        public static readonly BestiaryEntry[] Entries =
        {
            new BestiaryEntry
            {
                Kind = CreatureKind.ReefShiver, Name = "Reef Shiver", Filed = "Argentum vorax (swarm)",
                Habitat = "The reef and the kelp, near the boat.", Danger = 1,
                Notes = "A cloud of small silver fish. Attracted to torchlight and noise. Once it reaches you it circles your head and nibbles the hoses, which bleeds air slowly but steadily.",
                Advice = new[] { "Turn your torch off and keep still: it loses interest.", "A flare or a loud noise scatters it.", "Do not try to outswim it while carrying heavy salvage." },
                Origin = "Escaped from the Psamathe feeding trials, where they were bred to strip algae off station hulls. They moved on to hoses.",
                Quote = "\"It's like being inside a snow globe that wants your air.\"",
            },
            new BestiaryEntry
            {
                Kind = CreatureKind.DriftBell, Name = "Drift Bell", Filed = "Campana errans",
                Habitat = "Drifting in loose groups over the kelp and the wreck plain.", Danger = 2,
                Notes = "A glowing jellyfish trailing long, thin threads. The threads sting on contact and air leaks while you're tangled in them. Bells drift slowly toward light, so a group can close around a diver who keeps a torch on them.",
                Advice = new[] { "Give the threads a wide berth: they hang further down than you think.", "Point your torch away and the group stops following.", "Swim up and out, not through." },
                Origin = "A Project LANTERN test line: jellyfish engineered to light the stations for free. Released by the storm of 2010, along with their manners.",
                Quote = "\"Pretty. Very pretty. Then you're itching for a week.\"",
            },
            new BestiaryEntry
            {
                Kind = CreatureKind.SiltRay, Name = "Silt Ray", Filed = "Raia sepulta",
                Habitat = "Buried in open sand between the reef and the wrecks.", Danger = 2,
                Notes = "A broad, sand-coloured ray that lies under the silt with only its eyes showing. Swim low over it and it bursts up, lashes you with its barbed tail, then glides off to bury itself somewhere else.",
                Advice = new[] { "Watch the sand for two small glints.", "Cross open seabed a few metres higher up.", "It doesn't chase. Once it has struck, it's gone." },
                Origin = "Native. Nereid surveyors filed it as a nuisance, then as a hazard, then stopped filing it and started avoiding the sand.",
                Quote = "\"The floor stood up and slapped me.\"",
            },
            new BestiaryEntry
            {
                Kind = CreatureKind.Lanternjaw, Name = "Lanternjaw", Filed = "Esca fallax",
                Habitat = "Half-buried beside a fake vent, below about 70 m.", Danger = 3,
                Notes = "Its lure looks exactly like an oxygen vent: a column of glowing bubbles. Swim into it and the jaw underneath lunges and bites a hole in your air supply, then sulks back to its lair.",
                Advice = new[] { "Fake bubbles rise too slowly and too evenly, and glow faintly in the dark. Real ones only show in your torch.", "A flare drives it off; a harpoon stuns it.", "It stays home. Don't go back for seconds." },
                Origin = "Native, but larger than any pre-2009 record. Station Kymo's outflow pipes fed it for two years.",
                Quote = "\"Free air, I thought. Nereid policy is that nothing is free.\"",
            },
            new BestiaryEntry
            {
                Kind = CreatureKind.KelpStrangler, Name = "Kelp Strangler", Filed = "Laminaria strangulans",
                Habitat = "In the kelp forest, looking like the kelp forest.", Danger = 3,
                Notes = "A dark clump of kelp with a bulb at its root. Get too close and a tendril wraps your leg and hauls you in, squeezing air out as it goes.",
                Advice = new[] { "Mash interact to tear free.", "A crewmate can pull you loose, or put a harpoon in it.", "Clumps that are darker than the rest are not kelp." },
                Origin = "Catalogued by the Doris kelp farm, which was supposed to grow fast-growing biofuel kelp. Something else grew fast too.",
                Quote = "\"Kelp doesn't hold hands.\"",
            },
            new BestiaryEntry
            {
                Kind = CreatureKind.HullCrawler, Name = "Hull Crawler", Filed = "Isopoda naufragii",
                Habitat = "Inside the big wrecks, in the dark.", Danger = 3,
                Notes = "A dog-sized isopod that lives in wrecks and hates light. In the torch beam it scuttles off. In the dark it follows you, and it bites.",
                Advice = new[] { "Keep your torch on, and keep spare batteries.", "Shine it straight at them: they run.", "Never let the battery die inside a wreck." },
                Origin = "Native isopods that moved into the wrecks and labs. Nereid's growth hormone ended up in the water. So did they.",
                Quote = "\"I heard it clicking behind me the whole way out.\"",
            },
            new BestiaryEntry
            {
                Kind = CreatureKind.GlassEel, Name = "Glass Eel", Filed = "Anguilla vitrea",
                Habitat = "Deep water past the wrecks.", Danger = 4,
                Notes = "A long, see-through eel with a faint glowing spine. It's blind, so light means nothing to it, but it hears very well. Swimming makes noise, sprinting a lot, and keeping still none at all.",
                Advice = new[] { "When you see the spine, freeze and let it drift past.", "A noise-maker draws it away.", "A harpoon anywhere along its body stuns it." },
                Origin = "Specimen G-14 from Thetis Deep. The tank log shows it was in there on Friday and not on Monday.",
                Quote = "\"I only saw it because it went through my light. Then I didn't see it.\"",
            },
            new BestiaryEntry
            {
                Kind = CreatureKind.LureClam, Name = "Lure Clam", Filed = "Tridacna mendax",
                Habitat = "Sunk into the seabed from the kelp outwards, often near real salvage.", Danger = 2,
                Notes = "A clam as big as a dinghy, lying open with a fleshy knob in its mouth that glints gold like treasure. Reach in for it and the shell slams shut on you. It stays shut for a while afterwards, sulking.",
                Advice = new[] { "Real salvage doesn't breathe: watch for a glint that slowly pulses.", "A harpoon stun keeps it shut while you pass.", "Pick things up from above, not from in front of something with a lip." },
                Origin = "A Galatea annex sample: giant clams spliced for pearl yield. The pearls were real. The rest of the plan was not.",
                Quote = "\"Gold, I thought. Gold with teeth, it turned out.\"",
            },
            new BestiaryEntry
            {
                Kind = CreatureKind.Watcher, Name = "Stillwater Watcher", Filed = "Spectator immotus",
                Habitat = "Standing in open water past the drop. Now and then on the wreck plain.", Danger = 4,
                Notes = "Tall, pale, with arms that are far too long. It never moves while anyone is looking at it. Look away, or swim with your back to it, and it covers the distance faster than you can turn round. Its touch knocks the air out of you.",
                Advice = new[] { "Keep it in front of you and back away. Your torch beam holds it still from further off.", "In co-op, one diver watches while the others work.", "A flare holds it still too." },
                Origin = "No Nereid record exists. Several logs from Thetis Deep stop mid-sentence.",
                Quote = "\"Every time I checked, it was exactly where it had been. Just closer.\"",
            },
            new BestiaryEntry
            {
                Kind = CreatureKind.Leviathan, Name = "Leviathan", Filed = "[REDACTED]",
                Habitat = "The drop-off and the abyss.", Danger = 5,
                Notes = "Something very long. Nearly blind; it hunts by sound. Sprinting, scooters, harpoons and sonar pings all bring it in. It cannot be stunned or scared off.",
                Advice = new[] { "Go quiet: stop sprinting, stop the scooter.", "Throw a noise-maker somewhere else.", "If the water starts shaking, you are already too close." },
                Origin = "File sealed by the board. Referred to in memos only as 'the Asset'.",
                Quote = "Nereid Biogenics does not acknowledge this entry.",
            },
        };

        public static BestiaryEntry For(CreatureKind kind)
        {
            foreach (var e in Entries) if (e.Kind == kind) return e;
            return Entries[0];
        }

        public static int Total => Entries.Length;

        private static HashSet<string> Parse(string list)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(list)) return set;
            foreach (var part in list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                set.Add(part);
            return set;
        }

        private static string Join(HashSet<string> set)
        {
            var list = new List<string>(set);
            list.Sort(StringComparer.Ordinal);
            return string.Join(",", list);
        }

        private static string _foundSrc;
        private static HashSet<string> _foundSet;

        public static bool Found(Settings s, CreatureKind kind)
        {
            // Asked every frame by the scanner: parse the list only when it changes.
            if (!ReferenceEquals(_foundSrc, s.BestiaryFound)) { _foundSrc = s.BestiaryFound; _foundSet = Parse(s.BestiaryFound); }
            return _foundSet.Contains(kind.ToString());
        }

        /// <summary>Mutated strains of this kind the player has scanned.</summary>
        public static bool StrainFound(Settings s, CreatureKind kind, int strain) =>
            Parse(s.StrainsFound).Contains(((int)kind * 8 + strain).ToString());

        public static int StrainCount(Settings s) => Parse(s.StrainsFound).Count;

        /// <summary>Records a scanned strain. True if it's new.</summary>
        public static bool DiscoverStrain(Settings s, CreatureKind kind, int strain)
        {
            var found = Parse(s.StrainsFound);
            if (!found.Add(((int)kind * 8 + strain).ToString())) return false;
            s.StrainsFound = Join(found);
            return true;
        }

        public static int FoundCount(Settings s)
        {
            var found = Parse(s.BestiaryFound);
            int n = 0;
            foreach (var e in Entries) if (found.Contains(e.Kind.ToString())) n++;
            return n;
        }

        /// <summary>Found but not yet opened in the bestiary.</summary>
        public static bool Unread(Settings s, CreatureKind kind) =>
            Found(s, kind) && !Parse(s.BestiaryRead).Contains(kind.ToString());

        public static bool AnyUnread(Settings s)
        {
            foreach (var e in Entries) if (Unread(s, e.Kind)) return true;
            return false;
        }

        /// <summary>Records a sighting. True if this is the first one (the caller saves and tells the player).</summary>
        public static bool Discover(Settings s, CreatureKind kind)
        {
            var found = Parse(s.BestiaryFound);
            if (!found.Add(kind.ToString())) return false;
            s.BestiaryFound = Join(found);
            return true;
        }

        public static void MarkRead(Settings s, CreatureKind kind)
        {
            var read = Parse(s.BestiaryRead);
            if (read.Add(kind.ToString())) s.BestiaryRead = Join(read);
        }
    }
}
