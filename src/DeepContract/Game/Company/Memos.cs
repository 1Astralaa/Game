namespace DeepContract.Game.Company
{
    /// <summary>
    /// Things the Company says to you. Kept as data so the tone lives in one place.
    /// </summary>
    public static class Memos
    {
        public static readonly string[] LowOxygen =
        {
            "O2 at 25%. Please don't die on company time.",
            "Air reserves low. Breathing is a privilege, not a right.",
            "Reminder: the tank is company property. So is the air in it.",
        };

        public static readonly string[] CriticalOxygen =
        {
            "O2 CRITICAL. Surface or find a vent. Or don't. Your call.",
            "O2 CRITICAL. Your next of kin has been pre-notified, for efficiency.",
        };

        public const string OutOfAir = "TANK EMPTY. Hold your breath.";
        public const string VentFound = "Air vent. Breathe while you can.";
        public const string VentDry = "This vent has run dry. It'll recover. Will you?";
        public const string Lure = "That wasn't air.";
        public const string PressureWarning = "Depth exceeds suit rating. The creaking is normal. Probably.";
        public const string BatteryLow = "Torch battery low. Darkness is free, at least.";
        public const string BatteryDead = "Torch battery dead.";
        public const string NoTorch = "You don't have a torch. The terminal sells one, for a modest deduction.";
        public const string Refilled = "Tank refilled at the surface.";

        // ---- Salvage ----
        public const string HandsFull = "Hands full. Drop something (Q) or hand it in.";
        public const string TargetPickedUp = "That's the contract target. Don't drop it. Don't die holding it.";
        public const string HandedIn = "Handed in";
        public const string BasketDelivered = "Basket delivered:";
        public const string BasketEmpty = "The basket came back empty. Bold strategy.";
        public const string BasketSent = "Basket on its way up. Try to be there when it isn't.";
        public const string BasketPlaced = "Basket set down. Load it, then send it up.";
        public const string QuotaMet = "QUOTA MET. The contract closes at the end of today. Anything more you bring in pays overtime.";
        public const string CanisterUsed = "Canister cracked: +45 s of air.";
        public const string ScooterFlat = "Scooter battery flat. Kick.";
        public const string SalvageNotUsable = "Salvage isn't for using. It's for the Company.";

        public static readonly string[] Drowned =
        {
            "Cause of death: forgot to breathe. Noted on your permanent record.",
            "You ran out of air. The tank has been recovered. That's what matters.",
            "Drowning is classified as a voluntary resignation.",
        };

        public static readonly string[] Crushed =
        {
            "Your suit was rated for that depth. You weren't.",
            "Crushed by pressure. Ironic, given your performance reviews.",
            "Depth limit exceeded. The suit is a write-off. Deducting from your estate.",
        };

        public static readonly string[] Eaten =
        {
            "Swallowed whole. HR is treating this as a transfer to another department.",
            "Consumed by local wildlife. Your contract did mention 'competitive environment'.",
            "Eaten. The creature has not signed a non-disclosure agreement. Please don't tell anyone.",
        };

        public static readonly string[] DrownedAfterAttack =
        {
            "Drowned after something bit a hole in your air supply. Wildlife incidents are not covered.",
            "Local fauna let the air out of you. The Company considers this a personal matter.",
        };

        // ---- Creatures and tools ----
        public const string Bitten = "Something bit you. Air lost.";
        public const string Swarmed = "Shivers in your hoses! Turn the torch off and get away.";
        public const string Grabbed = "Something has your leg. MASH interact to break free.";
        public const string BrokeFree = "You tore free.";
        public const string Clawed = "Hull Crawler! Light scares it off.";
        public const string RayStung = "Silt Ray! Watch for eyes in the sand, and swim higher over open ground.";
        public const string ClamSnapped = "Lure Clam! That glint wasn't salvage. Real treasure doesn't breathe.";
        public const string WatcherTouched = "Stillwater Watcher! It only moves when no one's looking. Keep it in front of you.";
        public const string EelBit = "Glass Eel! It's blind and hunts by sound. Keep still and it loses you.";
        public const string BellStung = "Drift Bell threads! Get clear, and keep your torch off them.";
        /// <summary>The quota is met with days to go: the contract closes tonight.</summary>
        public static string ClosedEarly(int daysLeft, int bonus) =>
            $"Quota met with {daysLeft} day{(daysLeft == 1 ? "" : "s")} to spare. The contract closes tonight: early-finish bonus ${bonus} at the review.";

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

        // ---- The working day ----
        public const string BoatLeavesSoon = "16:00. The boat leaves at 18:00. Punctuality is a core value.";
        public const string BoatLeavingNow = "17:30. BOAT LEAVES AT 18:00. Be on it, or be a line item.";
        public const string AutoHandedIn = "The Company collected the salvage in your hands.";
        public const string BasketRecovered = "The winch hauled the basket in overnight.";

        public static readonly string[] LeftBehind =
        {
            "The boat left at 18:00 as scheduled. You were not on it. The schedule was.",
            "Shift ended. Headcount came up one short. Paperwork was filed.",
        };

        public static readonly string[] DayStart =
        {
            "Good morning. The ocean is still there. So is your quota.",
            "Another beautiful day to generate value.",
            "Rise and shine. Mostly rise. The shining is optional and unpaid.",
        };

        public static readonly string[] DayEnd =
        {
            "Your shift has been logged. Your enthusiasm has not.",
            "Good work today. That is not an official assessment.",
            "Please rest. Fatigue is a liability, and liabilities are your responsibility.",
        };

        // ---- Reviews ----
        public static string ReviewRating(float ratio) =>
            ratio >= 2f ? "EXCEEDS EXPECTATIONS"
            : ratio >= 1.5f ? "STRONG PERFORMANCE"
            : ratio >= 1.2f ? "MEETS EXPECTATIONS (WITH INITIATIVE)"
            : "MEETS EXPECTATIONS (BARELY)";

        public static string ReviewComment(float ratio) =>
            ratio >= 2f ? "Exceptional. Expectations have been raised accordingly."
            : ratio >= 1.5f ? "Strong work. Please don't let it go to your head; there isn't room in the helmet."
            : ratio >= 1.2f ? "You showed initiative. Initiative will be monitored."
            : "Quota met. Just. The Company noticed the 'just'.";

        public static readonly string[] LetGoQuota =
        {
            "Following a review of your output, your position has been made redundant. Please return the suit. Dry.",
            "Thank you for your service. It was not enough service. Your contract is terminated, effective immediately.",
            "The Company is restructuring. You are the structure being re-ed.",
        };

        public static readonly string[] LetGoDeceased =
        {
            "Following your death, your contract has been terminated by mutual non-consent.",
            "We regret to inform your next of kin that you are no longer eligible for employment.",
            "Your passing has been processed as a resignation. Exit interview waived.",
        };

        public static string Pick(string[] lines, int n) => lines[(n & 0x7fffffff) % lines.Length];
    }
}
