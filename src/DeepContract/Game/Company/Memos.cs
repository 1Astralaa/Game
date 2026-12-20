namespace DeepContract.Game.Company
{
    /// <summary>
    /// Things Nereid Biogenics says to you, through the Recovery Division's dive computer.
    /// Nereid ran a chain of seafloor research stations until 2011, when "the Thetis
    /// incident" closed the programme overnight. It would now like its research back,
    /// and would prefer you didn't ask about the wildlife. Kept as data so the tone
    /// lives in one place.
    /// </summary>
    public static class Memos
    {
        public const string CompanyName = "Nereid Biogenics";
        public const string Division = "Recovery Division";
        public const string Motto = "Engineering the living sea.";

        public static readonly string[] LowOxygen =
        {
            "O2 at 25%. Nereid reminds you that air is a finite research resource.",
            "Air reserves low. Please return to the surface at your earliest convenience.",
            "O2 at 25%. Your scanner data is only safe once uploaded. So are you.",
        };

        public static readonly string[] CriticalOxygen =
        {
            "O2 CRITICAL. Surface or find a vent.",
            "O2 CRITICAL. Recovery Division has opened an incident report, provisionally.",
        };

        public const string OutOfAir = "TANK EMPTY. Hold your breath.";
        public const string VentFound = "Air vent. Breathe while you can.";
        public const string VentDry = "This vent has run dry. It'll recover. Will you?";
        public const string Lure = "That wasn't air.";
        public const string PressureWarning = "Depth exceeds suit rating. The creaking is normal. Probably.";
        public const string BatteryLow = "Torch battery low.";
        public const string BatteryDead = "Torch battery dead.";
        public const string NoTorch = "You don't have a torch. The field station on the boat can build one (80 RP).";
        public const string Refilled = "Tank refilled at the surface.";

        // ---- Finds ----
        public const string HandsFull = "Hands full. Drop something (Q) or catalogue it at the boat.";
        public const string TargetPickedUp = "That's today's recovery order. Bring it back aboard the boat.";
        public const string HandedIn = "Catalogued";
        public const string BasketDelivered = "Basket catalogued:";
        public const string BasketEmpty = "The basket came back empty.";
        public const string BasketSent = "Basket on its way up.";
        public const string BasketPlaced = "Basket set down. Load it, then send it up.";
        public const string CanisterUsed = "Canister cracked: +45 s of air.";
        public const string ScooterFlat = "Scooter battery flat. Kick.";
        public const string SalvageNotUsable = "Finds aren't for using. Catalogue them at the boat.";

        // ---- The scanner ----
        public const string UnknownLifeform = "Unknown lifeform in view. Hold SCAN (R / right click) to catalogue it.";
        public const string ScanMemoryLost = "Scanner memory lost with you. Unuploaded discoveries: gone.";
        public const string ScanDuplicate = "Already in today's survey. Nereid only pays once a day per species.";
        public const string LogDownloaded = "Research log recovered. Upload it at the boat.";
        public const string LogAlready = "This terminal's log is already in today's survey.";

        public static readonly string[] Drowned =
        {
            "Cause of death: drowning. Recovery Division regrets the loss of your scanner data.",
            "You ran out of air. The tank has been recovered. The research has not.",
            "Drowning has been logged as an equipment-handling issue.",
        };

        public static readonly string[] Crushed =
        {
            "Your suit was rated for that depth. You weren't.",
            "Crushed by pressure. The station builders had the same problem in 2009.",
            "Depth limit exceeded. The suit is a write-off. Please file form N-12.",
        };

        public static readonly string[] Eaten =
        {
            "Consumed by local wildlife. Nereid does not accept liability for its former test subjects.",
            "Eaten. Note: the creature responsible may be Nereid intellectual property.",
            "Swallowed whole. Recovery Division would still like the scanner back.",
        };

        public static readonly string[] DrownedAfterAttack =
        {
            "Drowned after something bit a hole in your air supply. Wildlife incidents are not covered.",
            "Local fauna let the air out of you. Several of them were ours, regrettably.",
        };

        // ---- Creatures and tools ----
        public const string Bitten = "Something bit you. Air lost.";
        public const string Swarmed = "Shivers in your hoses! Turn the torch off and get away.";
        public const string Grabbed = "Something has your leg. MASH interact to break free.";
        public const string BrokeFree = "You tore free.";
        public const string Clawed = "Hull Crawler! Light scares it off.";
        public const string RayStung = "Silt Ray! Watch for eyes in the sand, and swim higher over open ground.";
        public const string ClamSnapped = "Lure Clam! That glint wasn't a find. Real treasure doesn't breathe.";
        public const string WatcherTouched = "Stillwater Watcher! It only moves when no one's looking. Keep it in front of you.";
        public const string EelBit = "Glass Eel! It's blind and hunts by sound. Keep still and it loses you.";
        public const string BellStung = "Drift Bell threads! Get clear, and keep your torch off them.";

        public const string GraceOver = "The water's waking up. Mind the wildlife.";
        public const string LeviathanNear = "Something very large is nearby. Stay quiet.";
        public const string LeviathanHunting = "IT HEARD YOU. Go quiet or throw a noise-maker.";
        public const string FlareThrown = "Flare lit. Most things hate it.";
        public const string FlaresGone = "That was your last flare.";
        public const string NoiseMakerDropped = "Noise-maker armed. Get away from it.";
        public const string HarpoonHit = "Direct hit. It's stunned.";
        public const string HarpoonMiss = "Missed.";
        public const string HarpoonShrug = "It didn't even notice.";
        public const string HarpoonEmpty = "Harpoon empty. Recharges at the boat.";
        public const string SonarPing = "PING. Everything down here heard that too.";
        public const string SonarCharging = "Sonar recharging.";

        // ---- The expedition ----
        public static readonly string[] DayStart =
        {
            "Welcome aboard the Quarterly Outlook. Today's ocean has been charted. It has also been charted by things with teeth.",
            "Good morning, surveyor. Recovery Division thanks you for your discretion.",
            "A new ocean today. The old one has been archived.",
            "Nereid Biogenics: engineering the living sea. Please don't touch the living sea.",
        };

        public static readonly string[] ExpeditionEnd =
        {
            "Expedition logged. Recovery Division appreciates your continued discretion.",
            "Data received. Several board members would like to un-receive it.",
            "Good work. Please do not discuss today's findings with the press, the coastguard or your family.",
            "Thank you. Your research has been filed under 'Pending Review (Indefinitely)'.",
        };

        public static string Pick(string[] lines, int n) => lines[(n & 0x7fffffff) % lines.Length];
    }
}
