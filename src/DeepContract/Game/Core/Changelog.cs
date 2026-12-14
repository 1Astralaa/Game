namespace DeepContract.Game.Core
{
    /// <summary>
    /// What changed in each update, newest first. Shown on the title screen under
    /// "What's new". Keep CHANGELOG.md at the repository root in step with this.
    /// </summary>
    public static class Changelog
    {
        public sealed record Entry(string Version, string Date, string Title, string[] Changes);

        public static readonly Entry[] Entries =
        {
            new("0.11", "2026-12-14", "Tidier menus", new[]
            {
                "Settings are split into sections: Graphics, Sound, Controls and Gameplay.",
                "What's new is now a list of updates. Pick one to see what it changed.",
                "The menus play only the music now: no sea underneath it.",
            }),
            new("0.10", "2026-12-14", "A bigger boat and something to listen to", new[]
            {
                "New boat: the Quarterly Outlook, a 21 m dive-support vessel with a bridge, mast, funnel, working deck and a stern A-frame for the winch basket.",
                "Divers now climb out onto a dive platform at the stern. The salvage hatch and the Company terminal are both on it.",
                "New title music, \"Company Hold Music\": a slow, uneasy music box over a low drone. It also plays between shifts.",
                "New setting: Music volume.",
                "New: this What's new screen.",
            }),
            new("0.9", "2026-12-14", "The endless sea", new[]
            {
                "The sea no longer has an edge. Wrecks, vents, salvage and creatures keep appearing as you explore.",
                "More salvage and more creatures everywhere.",
                "The settings panel stays one size.",
                "How to play opens the first time you start a run.",
            }),
            new("0.8", "2026-12-13", "Sound, touch and speed", new[]
            {
                "Sound synthesised live: ambience, breathing, heartbeat, alarms, creature calls.",
                "Touch controls for phones and tablets.",
                "Quality levels and automatic resolution to hold 60 FPS.",
            }),
            new("0.7", "2026-12-13", "Co-op", new[]
            {
                "Play with 1-4 friends using a room code. No accounts, no game server.",
            }),
            new("0.6", "2026-12-13", "The full run", new[]
            {
                "12-hour shifts, 3-day contracts and a performance review.",
                "Title screen, pause menu, saved runs, best runs and settings.",
            }),
            new("0.5", "2026-12-13", "Something down there", new[]
            {
                "Five creatures, each with its own senses and weakness.",
                "Flares, noise-makers, a stun harpoon and sonar.",
            }),
            new("0.4", "2026-12-13", "Salvage", new[]
            {
                "Salvage to carry, a quota to meet, wrecks to search and a shop on the boat.",
            }),
            new("0.3", "2026-12-13", "Air is the clock", new[]
            {
                "Oxygen, air vents, pressure and the torch battery, with a diving HUD.",
            }),
            new("0.2", "2026-12-13", "Into the water", new[]
            {
                "Swimming, underwater light and fog, the seabed and the first boat.",
            }),
            new("0.1", "2026-12-13", "First light", new[]
            {
                "The game runs in the browser and deploys to GitHub Pages.",
            }),
        };
    }
}
