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
        public const string Refilled = "Tank refilled at the surface.";

        // ---- Salvage ----
        public const string HandsFull = "Hands full. Drop something (Q) or hand it in.";
        public const string TargetPickedUp = "That's the contract target. Don't drop it. Don't die holding it.";
        public const string HandedIn = "Handed in";
        public const string BasketDelivered = "Basket delivered:";
        public const string BasketEmpty = "The basket came back empty. Bold strategy.";
        public const string BasketSent = "Basket on its way up. Try to be there when it isn't.";
        public const string BasketPlaced = "Basket set down. Load it, then send it up.";
        public const string QuotaMet = "QUOTA MET. The Company is... adequately satisfied.";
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

        public static string Pick(string[] lines, int n) => lines[(n & 0x7fffffff) % lines.Length];
    }
}
