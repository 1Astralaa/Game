namespace DeepContract.Game.Core
{
    /// <summary>
    /// What changed in each update, newest first. Shown on the title screen under
    /// "What's new". Keep CHANGELOG.md at the repository root in step with this.
    /// </summary>
    public static class Changelog
    {
        public sealed record Entry(string Version, string Date, string Title, string[] Changes);

        /// <summary>The newest update's version.</summary>
        public static string Latest => Entries[0].Version;

        public static readonly Entry[] Entries =
        {
            new("1.2", "2026-12-20", "All hands", new[]
            {
                "Hull Crawlers no longer get stuck in walls. They were starting out inside the lab benches and patrolling to spots on top of them; now they stay on open floor, bump off walls and furniture, and pick a new route if they get stuck.",
                "The boat is a hub: walk up to a labelled station and press E (the touch button says what it does). The specimen lab on the deck (lit tanks) opens the Field guide; the crew lockers open your Survey log; the archive board in the cabin shows the recovered lab logs; the chart table opens the map; the workbench below deck sells gear; the bunks end the expedition; and the galley and the radio have something to say.",
                "The deck feels lived in: string lights from the deckhouse to the A-frame, deck chairs and a cool box by the stern.",
                "More life, none of it dangerous: schools of fish that scatter when you swim close, sea turtles, a pod of dolphins porpoising past, gulls circling over the boat, and a flock of seabirds on the horizon.",
                "Islands on the horizon in every direction, one with a Nereid relay mast and its red light.",
                "A more realistic sky and sea: puffy clouds lit from the sun's side with darker bases, high wispy cirrus, a proper sun glow, haze near the horizon, wind gusts darkening patches of the sea, and whitecaps further out.",
            }),
            new("1.1", "2026-12-20", "Room to breathe", new[]
            {
                "Less clutter on phones (tested at iPhone 16 size in Safari): the survey panel folds down to one line (orders done, RP, anything waiting to upload); tap it to see the full orders. The depth panel is just the number, and the air panel drops the pulse line.",
                "Touch buttons re-laid out: all in the bottom-right corner, sized for a thumb, and no longer hidden under the depth readout or stacked on top of each other. Up and down sit in a column above SCAN; pause and full screen sit beside the depth readout.",
                "The title screen fits a phone in landscape: logo, PLAY and the menus on the left, today's survey on the right, nothing cut off.",
                "The compass's BOAT marker has its own row under the N/E/S/W letters, so the two no longer overlap.",
                "Finds are catalogued on the boat: they're filed the moment you climb aboard, or press E anywhere on deck. No more hunting for the stern hatch.",
                "A clear Back button on every menu screen: a big arrow in the top-left corner that says where it goes (to the title screen, the pause menu, the dive) and which key does the same (Esc, or B on a controller). The old Back rows now have an arrow too.",
                "Controller camera fixed (from the unreleased v0.20 work): the right stick did nothing until it was pushed 40% of the way, then turned slowly, then suddenly fast. Now small movements register, half tilt turns at a useful speed, and holding full tilt speeds up for quick about-turns.",
                "Controller rumble (and a buzz on Android phones) when you're hurt, grabbed or holding your breath. Settings → Controls → Vibration.",
                "Touch: the green action button says what it will do (TAKE, OPEN, READ, GET LOG, HAND IN...), dims when there's nothing to do, and pulses when there is. A MAP button joins pause and full screen, TORCH only shows once you own one, and there's a separate Touch sensitivity setting.",
                "Phones: in the field station, tap an item to see it and tap again (or BUY) to buy. Before, every tap bought straight away.",
                "Add the game to your home screen to play it full screen, like an app.",
            }),
            new("1.0", "2026-12-20", "Nereid", new[]
            {
                "The game is now NEREID: Deep Survey. You're a Recovery Division contract surveyor for Nereid Biogenics, a marine biotech company that abandoned its seafloor programme after the Thetis incident in 2011.",
                "A new ocean every day: the sea is generated from today's date (UTC), so everyone playing on the same day dives the same ocean, and tomorrow there's a new one. No quota, no shift clock, no contracts: dive as long as you like.",
                "The bioscanner: aim at a creature and hold SCAN (R or right mouse, LB, or the new SCAN touch button). New species and mutated strains earn research points (RP).",
                "Mutated strains: some creatures are escaped Nereid experiments (Lumen, Gigas, Pallid and Chimera strains), with their own colours, glow and size, worth far more research.",
                "Abandoned Nereid labs on the seafloor, marked by a red beacon: swim inside and download the research log from the terminal. 16 logs tell what happened; read them in the new Lab archive.",
                "Nereid equipment scattered across the seabed: supply crates with the logo on, chemical drums, sensor tripods still blinking, mooring buoys and dead survey drones. Lab finds (specimen jars, data cores, mutagen vials) are catalogued for RP.",
                "Upload or lose it: scans and logs stay in your scanner until you're back at the boat. Die first and they're gone; you wake up on the boat.",
                "Daily survey orders (scan species, find a strain, reach a depth, recover an item, enter labs) pay bonus RP. Spend RP on gear at the field station, which is also where you end the expedition and file a report.",
                "A new title screen: one big PLAY button, then Single player or Co-op, with today's survey and your profile beside it. The Bestiary is now the Field guide (with strains and Nereid's own files), and Best runs is now the Survey log.",
                "Water and seabed look more realistic: smooth rolling seabed with sand ripples and silt, rounded rocks, wavelength absorption (reds fade first), better caustics, and a new sea surface with Fresnel reflections, sun glint, foam and Snell's window from below, under a sky with drifting clouds. Creatures keep their low-poly look.",
                "Co-op: the crew shares the host's survey; everyone's scanner uploads to it. Old saves from DEEP CONTRACT are not carried over.",
            }),
            new("0.19", "2026-12-19", "Company issue", new[]
            {
                "A new look for the whole interface, styled as Company-issued dive gear and paperwork, with two bundled fonts so it looks the same on every computer.",
                "HUD: a big shift clock and quota up front, a smaller depth panel with the gauge beside the number, and the air percentage.",
                "Wider hand slots, so item names fit, and the load line no longer runs into the controls line.",
                "Hazard tape for real danger: air nearly out, the boat about to leave, something hunting you.",
                "Menus: a bigger title screen, a sliding yellow marker on menu rows, and Company letterhead on reports and letters.",
                "Fixed: How to play didn't fit on smaller screens. Long panels now scroll.",
            }),
            new("0.18", "2026-12-16", "Uncharted", new[]
            {
                "Steer the boat: take the helm at the front of the cabin and pick where the boat sails overnight, from three dive sites. In co-op anyone can set the course.",
                "A new map every day: new seabed, wrecks, salvage and creatures, with the deep water in a different direction each time.",
                "Exploring pays much more: salvage is worth up to 5 times as much far out, wrecks and new zones earn survey fees, and some finds only turn up a long way from the boat.",
                "Ten new kinds of scrap, from a Lost Snorkel Mask to the Drowned Crown.",
                "Two new creatures: the Lure Clam (that glint isn't salvage) and the Stillwater Watcher (it only moves when no one's looking).",
                "The torch is now bought at the terminal ($80), not given.",
                "A smoother terminal: the mouse wheel scrolls, holding up or down repeats, and the list glides.",
                "Fixed: a bright band across the crew-room floor, and sunlight inside the boat.",
                "Fixed (co-op): crewmates' feet sinking into the deck or the cabin floor.",
            }),
            new("0.17.1", "2026-12-16", "Sound for everyone", new[]
            {
                "Fixed: no sound in Brave (and possibly other browsers that aren't Firefox). The sound now starts on your first click or key press and works around privacy shields.",
                "If your browser still blocks the sound, a button at the bottom of the screen says so: click it to turn the sound on.",
            }),
            new("0.17", "2026-12-14", "All hands", new[]
            {
                "Meet the quota and the contract closes that evening, with an early-finish bonus for every day to spare.",
                "Fixed: on Medium or Low quality (or with auto resolution) the view was zoomed in on its bottom-left corner. You now see the whole picture.",
                "Crewmates stand properly on deck, feet on the planks, with their name tag just over their head.",
                "The compass along the top moves smoothly every frame.",
                "Surfacing is smoother: you rise to the top and float there instead of bobbing out of the water.",
                "Anyone in the crew can clock out at the terminal, not just the host.",
                "Walk into the deckhouse through its back door, take the stairs down to the crew room, or swim right under the hull.",
                "A new terminal: quota and days at a glance, upgrades and equipment, a details card and a clear CLOCK OUT button.",
                "Handing in salvage prints an itemised receipt, with the quota bar filling up.",
                "Fixed (co-op): the crew's shift report could show the quota and credits from before the end-of-day collection.",
            }),
            new("0.16", "2026-12-14", "Field notes", new[]
            {
                "A new underwater soundscape: no more hissing wind. The sea is alive with snapping shrimp, dolphins, clicking, grunting fish and far-off whales, and goes quieter and stranger the deeper you dive.",
                "Every few minutes underwater, a short horror piece creeps in: Pressure, Drowned Lullaby or Choir Below. They follow the Music volume setting.",
                "New: a bestiary (title screen or pause menu). Each creature's page unlocks the first time you meet it, and stays between runs.",
                "New: Feedback (title screen or pause menu). Report a bug or suggest an idea; the game fills in a GitHub issue for you, or copies it as text.",
            }),
            new("0.15", "2026-12-14", "Deeper trouble", new[]
            {
                "Three new creatures: the Silt Ray (buried in the sand), the Glass Eel (blind, hunts by sound) and Drift Bells (stinging jellyfish).",
                "More creatures everywhere, and often two Hull Crawlers to a wreck.",
                "The quota no longer rises mid-contract. Each contract starts again from $0, and the next quota is a bit higher.",
                "Anything above the quota pays a third again as overtime at the review.",
                "Exploring pays more: up to 3 times the value far out, and the HUD shows the value where you are.",
                "Lost cargo pods far from the boat are worth a lot. Their beacons show on the map from 150 m away.",
                "The BOAT marker glides smoothly instead of jumping.",
                "A cleaner HUD: rounded, frosted panels, clearer hand slots, and a shorter controls line after the first minute.",
            }),
            new("0.14.2", "2026-12-14", "Crew fix", new[]
            {
                "Fixed: in co-op the screen could flicker between the pause menu and the game. Resume now takes you straight back in.",
            }),
            new("0.14.1", "2026-12-14", "Solid steps", new[]
            {
                "Fixed: jumping on the dive platform or stern steps could drop you through the boat into the deep. The steps are solid now.",
            }),
            new("0.14", "2026-12-14", "Charted waters", new[]
            {
                "New: a map. Press M (D-pad up, or MAP on touch) for a depth chart with you, the boat, your crew, and the wrecks and air vents you've found. Z zooms.",
                "A BOAT marker shows where the boat is and how far, even when it's behind you.",
                "Four ladders on the sides of the boat, with gates in the rails: climb up from either side, or jump in.",
                "Climbing aboard is smoother.",
                "Meet the quota early and the Company raises it for the days left. Every day counts.",
                "Salvage is worth more the further from the boat you find it, up to 2.5 times.",
                "New at the terminal: Tool Belt and Tool Belt II, extra slots at your side for tools only (keys 5 and 6).",
                "The bow is fixed: the hull meets at the front, and the diamonds and anchor line sit properly.",
            }),
            new("0.13", "2026-12-14", "Breathing room", new[]
            {
                "New: choose Full motion or Reduce motion. Reduced keeps the camera steady, the boat still and the title screen from drifting. It's in Settings > Graphics.",
                "Nothing hunts for the first 3 minutes of a shift.",
                "Nothing camps the boat: after 2 minutes nearby, creatures give up and swim away.",
                "Reef Shivers are fewer, stay away from the boat, give up sooner and leave you alone longer after a bite.",
                "A Hull Crawler in every wreck, and more Kelp Stranglers.",
                "More salvage, and it's bigger: at least twice life size.",
                "The zinc blocks on the hull and the bulbous bow no longer float beside the boat.",
                "Only the newest update gets a NEW badge here.",
            }),
            new("0.12", "2026-12-14", "All aboard", new[]
            {
                "The boat is bigger again: 28 m long, with a long open work deck.",
                "Every shift starts on board. Walk around the deck, take the steps down to the dive platform and step off to dive. Swim into the back of the platform to climb out.",
                "Footsteps on deck, a splash when you go in, the engine idling while you're aboard.",
                "The sea sounds and the underwater rumble are gone. Out there it's quiet now, apart from your breathing and the odd distant sound you'd rather not place.",
                "More salvage and more creatures everywhere, and salvage is bigger and easier to spot.",
                "The Company terminal is now always the same size.",
                "What's new shows a NEW badge when there's an update you haven't read.",
            }),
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
