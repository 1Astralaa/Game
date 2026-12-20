# NEREID: Deep Survey

A co-op underwater exploration game that runs in your browser.

**Nereid Biogenics** ("Engineering the living sea.") ran a seafloor biotech programme until the Thetis incident closed it in 2011. Its labs were abandoned, its equipment left where it fell, and some of its experiments got out. You're a Recovery Division contract surveyor: dive today's ocean, scan what lives down there (including the mutated strains), download research logs from the abandoned labs, and get back to the boat before your air runs out, because anything in your scanner is lost if you die.

Written in **C#** with **KNI** (a MonoGame/XNA-compatible framework) compiled to **WebAssembly + WebGL**. All art and sound are generated in code. Hosted free on **GitHub Pages**. Single player or co-op for up to 4, on keyboard and mouse, controller or touch screen. See [CHANGELOG.md](CHANGELOG.md) for what changed in each update (also in the game: title screen → What's new).

**What's in it**

- **A new ocean every day:** the sea is generated from the date (UTC). Everyone playing on the same day dives the same ocean; at midnight it's replaced. There's no edge to the map: shallow reef, kelp forest, wreck plain, cliff and an abyss that never ends.
- **The bioscanner:** hold SCAN on a creature until the ring fills. New species and **mutated strains** (Lumen, Gigas, Pallid and Chimera, escaped Nereid experiments with their own colours, glow and size) earn research points (RP). Everything you scan is filed in the **Field guide**, with Nereid's own notes on how each animal came to be.
- **Abandoned Nereid labs:** concrete stations on the seafloor, marked by a red beacon, with specimen tanks, lockers and a terminal. Download its research log; 16 logs tell the story, kept in the **Lab archive**.
- **Nereid's leftovers everywhere:** supply crates with the logo, chemical drums, sensor tripods still blinking, mooring buoys, dead survey drones, plus lab finds (specimen jars, data cores, mutagen vials) to carry back and catalogue.
- **The boat is your hub:** walk up to a labelled station and press E: the specimen lab (Field guide), crew lockers (Survey log), archive board (lab logs), chart table (map), workbench (gear), bunks (end the expedition), plus the galley and the radio.
- **A living ocean:** harmless fish schools, turtles, dolphins and seabirds, and islands on the horizon.
- **Upload or lose it:** scans and logs sit in your scanner until you're back at the boat. Die and they're gone (you wake up on the boat).
- **Daily survey orders** (scan species, find a strain, reach a depth, recover an item, enter labs) pay bonus RP. Spend RP at the **field station** on tanks, a suit, a scooter, a winch basket and tools, and end the expedition there to file a report.
- **Air is the clock:** surface or find a vent before you drown. Sprinting, depth, weight and fear all burn it faster.
- **Semi-realistic water:** smooth seabed with sand ripples and silt, wavelength absorption (reds fade first), caustics, god rays, and a sea surface with Fresnel reflections, sun glint, foam and Snell's window from below. The creatures keep a low-poly look.
- **Co-op for 1–4 players** with a room code: no accounts, no game server. The crew shares the host's survey.
- **One PLAY button:** choose Single player or Co-op, with today's survey number, orders and your profile on the title screen.
- **Sound** synthesised live in the browser: an uneasy title theme, a living sea, creature calls, breathing and alarms.
- **Feedback from inside the game:** title screen or pause menu → **Feedback** opens a filled-in GitHub issue.

**Play it:** `https://<username>.github.io/<repo-name>/` (for this repo: https://1astralaa.github.io/Game/)

---

## Running it locally

**You need:** the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (the current long-term-support release). The WebAssembly bits are downloaded from NuGet automatically.

Optional: `dotnet workload install wasm-tools` makes a smaller release build, by relinking the WebAssembly runtime. The deploy workflow does this.

```bash
dotnet run --project src/DeepContract
```

Then open http://localhost:5259.

To rebuild automatically while you edit code:

```bash
dotnet watch --project src/DeepContract
```

To make the same build that gets deployed:

```bash
dotnet publish src/DeepContract -c Release -o publish
```

---

## Deploying to GitHub Pages

The workflow in `.github/workflows/deploy.yml` builds and deploys the game on every push to `main`. You can also start it by hand from the **Actions** tab.

**One-time setup:** in your GitHub repo, go to **Settings → Pages → Build and deployment → Source** and choose **GitHub Actions**.

What the workflow does:
1. Installs .NET 10 and the `wasm-tools` workload, then runs `dotnet publish -c Release`. The output is trimmed, relinked and pre-compressed with Brotli.
2. Rewrites `<base href="/">` in `index.html` to `/<repo-name>/` so files load from the project URL.
3. Adds an empty `.nojekyll` file so GitHub Pages serves the `_framework` folder.
4. Copies `index.html` to `404.html` as a fallback.
5. Uploads and deploys with the official `actions/upload-pages-artifact` and `actions/deploy-pages` actions.

GitHub Pages can't serve Brotli-compressed files with the right headers, so the page downloads the small `.br` files and decompresses them in the browser. The whole game is about 2.2 MB to download. To skip this when debugging, add `?nobr` to the URL.

---

## Controls

On first launch the game asks which device you're playing on, then how much the camera should move (**Full motion** or **Reduce motion**). After that it switches automatically to whichever device you last used. Your choices and other settings are saved in your browser.

| Action | Keyboard & mouse | Controller |
|---|---|---|
| Swim (walk, on the boat) | W A S D | Left stick |
| Look | Mouse (the game takes the pointer when you clock in or resume) | Right stick |
| Ascend / descend (jump, on the boat) | Space / C | A / B |
| Sprint-swim (uses almost twice the air) | Shift | LT or click the left stick |
| Torch | F | Y |
| Interact: pick up, hand in, terminal, basket | E | X |
| Drop the item in your hand | Q | RB |
| Use the item in your hand (canister, scooter, basket, flare, noise-maker, harpoon, sonar) | Left click | RT |
| Break free when something grabs you | Mash E | Mash X |
| Inventory slots (5–6 are the tool belt, once bought) | 1–6 or mouse wheel | D-pad left / right |
| Map / zoom the map | M / Z | D-pad up / down |
| Pause (settings, help, quit) | Esc | Start / Menu |
| Menus | Arrow keys or W/S, A/D or ←/→ to change a setting, Enter to choose, Esc to go back, or the mouse | D-pad or left stick, A to choose, B to go back |
| Terminal | W/S or arrows, Enter to buy, E to close | D-pad, A to buy, B to close |
| Cycle graphics quality (Low / Medium / High) | F2 | Back / View |
| Carry on after dying | E or Enter | A |
| Co-op, after dying: switch which crewmate you watch | ← / → or click the "watching" banner | D-pad left / right |

**Touch (phones and tablets).** Play in landscape; the game asks you to turn the phone sideways. The ⛶ button goes full screen. On phones the survey panel folds down to one line; tap it to open the full orders. Every menu screen has a Back button in the top-left corner.

| Action | Touch |
|---|---|
| Swim | Put your left thumb down anywhere on the left side and drag (a stick appears where you touch) |
| Sprint | Push the stick past the dashed ring |
| Look | Drag with your right thumb anywhere on the right side |
| Ascend / descend | ▲ / ▼ (hold) |
| Use the item in your hand | USE (hold for the scooter) |
| Interact | The green button, labelled with what it will do (TAKE, OPEN, READ, GET LOG, HAND IN...) |
| Scan / drop / torch | SCAN (hold) / DROP / TORCH (once you own one) |
| Map | MAP (top right) |
| Inventory slots | Tap a slot at the bottom of the screen |
| Pause | ❚❚ |
| Menus, death screen | Tap |
| Field station | Tap an item to see it, tap again or BUY to buy |
| Co-op, after dying: switch who you watch | Tap the "watching" banner |

Look speed follows **Settings → Controls → Touch sensitivity**. You can add the game to your home screen (Share → Add to Home Screen on an iPhone) to play it full screen.

**Controller feel.** The sticks have one round dead zone, so small movements register. Turning speeds up smoothly with tilt, and holding the right stick at full tilt speeds it up further for quick about-turns. Controllers rumble when you're hurt, grabbed or holding your breath; turn it off in **Settings → Controls → Vibration**.

**Testing tips** (paste these into the browser's developer console, F12):

| What | Command |
|---|---|
| Jump anywhere | `DotNet.invokeMethod('DeepContract', 'DebugTeleport', x, y, z, yawDegrees, pitchDegrees, torchOn)` |
| Example: 345 m east, torch on (the deep lies in a different direction at every site: `DebugRun` gives it as `deep=x,z`) | `DotNet.invokeMethod('DeepContract', 'DebugTeleport', 345, -140, 0, 90, -30, true)` |
| Set your air to N seconds | `DotNet.invokeMethod('DeepContract', 'DebugOxygen', 5)` |
| List air vents (x, y, z, air/lure, reserve) | `DotNet.invokeMethod('DeepContract', 'DebugVents')` |
| List salvage on the seabed (id, name, x, y, z, value) | `DotNet.invokeMethod('DeepContract', 'DebugItems')` |
| List wrecks and labs found so far (name, x, y, z, and for labs the terminal's position) | `DotNet.invokeMethod('DeepContract', 'DebugWrecks')` |
| Add research points (RP) for the field station | `DotNet.invokeMethod('DeepContract', 'DebugCredits', 1000)` |
| List creatures (kind, x, y, z, state) | `DotNet.invokeMethod('DeepContract', 'DebugCreatures')` |
| Put a tool in your hands (`flares`, `noise_maker`, `harpoon`, `sonar`, `canister`, `scooter`) | `DotNet.invokeMethod('DeepContract', 'DebugTool', 'harpoon')` |
| Put N loose salvage items straight into your hands (co-op: asks the host, like a real pick-up) | `DotNet.invokeMethod('DeepContract', 'DebugGrabSalvage', 3)` |
| Press Use once (handy if pointer lock is awkward) | `DotNet.invokeMethod('DeepContract', 'DebugUse')` |
| Hold the scanner down (aim at a creature first) | `DotNet.invokeMethod('DeepContract', 'DebugScan', true)` |
| Give the run a shop upgrade for free | `DotNet.invokeMethod('DeepContract', 'DebugOwn', 'belt')` |
| Stand on the boat at a deck spot (boat space: x fore, z starboard) | `DotNet.invokeMethod('DeepContract', 'DebugBoard', -12, 0, 90)` |
| Stand in the crew room below deck | `DotNet.invokeMethod('DeepContract', 'DebugBoardBelow', 1.5, 0, 90)` |
| Turn the view (yaw 0 north, 90 east; pitch up positive) | `DotNet.invokeMethod('DeepContract', 'DebugLook', 90, -10)` |
| Show the run state (phase, survey, RP, scanner memory...) | `DotNet.invokeMethod('DeepContract', 'DebugRun')` |
| Don't pause when the pointer isn't locked | `DotNet.invokeMethod('DeepContract', 'DebugNoPause', true)` |
| Co-op: your role, slot and where each crewmate is | `DotNet.invokeMethod('DeepContract', 'DebugCrew')` |
| Memory allocated inside the game loop since the last call | `DotNet.invokeMethod('DeepContract', 'DebugAlloc')` |
| Audio state and current loudness | `dcAudio.status()`, `dcAudio.level()` |
| Play a sea-life sound (0 shrimp, 1 dolphin, 2 clicks, 3 fish, 4 whale, 5 bubbles) | `dcAudio.testLife(1)` |
| Start a horror track now (0 Pressure, 1 Drowned Lullaby, 2 Choir Below) | `dcAudio.testHorror(0)` |

The boat is at x = 0 and the seabed falls away towards +x.

---

## Oxygen, pressure and the torch

- **Your tank holds 120 seconds of air** at a calm, shallow breathing rate. It drains faster when you:
  - sprint (about ×1.9)
  - go deeper (×1.5 at 75 m, ×2 at 150 m)
  - are scared (up to ×1.6). Fear builds in deep darkness without your torch, and when your air runs low.
  - carry heavy salvage (×2 at 60 kg).
- **Refill** by putting your head above the water (fast) or by hovering in the bubble column of an **air vent** (slower). Vents hold a limited amount of air and slowly recover after you've drained them.
- **Lures:** below about 70 m, some "vents" aren't vents. Their bubbles rise slowly and evenly and glow faintly in the dark, where real bubbles only show up in your torch beam. They give no air, and something lives at the bottom of each one (see Creatures below).
- **Empty tank:** you get about 10 seconds of held breath (less if you sprint), then you drown.
- **Pressure:** the standard suit is rated to 120 m. Deeper than that, suit pressure builds up. Go back up before the bar fills, or you're crushed.
- **The torch** isn't standard issue: buy the Dive Torch ($80) at the terminal. Without one, F just reminds you. Its **battery** lasts 5 minutes. It flickers when low, dies when empty, and recharges while you float next to the boat.
- **Creature attacks** knock air out of your tank (see Creatures below).
- **Dying** shows an incident report. By default, in single player, that ends the run: you get a termination letter. Switch **Settings → Gameplay → Single-player death** to "Respawn, lose loot" to carry on instead; then everything you were carrying sinks where you died and you can go back for it.

The HUD is styled as a Nereid-issued dive computer: dark panels with clipped corners and a teal tick, labels in Barlow Condensed and numbers in IBM Plex Mono (both bundled with the game, so it looks the same on every computer). It shows:
- today's survey (top left): the orders and their progress, what's waiting in your scanner's memory, your RP and **Find value**; in co-op the crew list sits under it;
- the bioscanner reticle (centre, while you hold SCAN): the creature's name (or UNKNOWN LIFEFORM), its strain and a ring that fills as the scan completes; and the lab terminal prompt with its download bar;
- a compass along the top, with a boat marker (it moves every frame, straight from the game, so it doesn't stutter as you turn);
- depth and zone (top right), with a depth gauge beside it marking the seabed, your deepest point and the suit's rated depth, and suit pressure when it's too deep;
- air left, the drain or refill rate, the percentage and your pulse (bottom left); hazard tape across the top when it's nearly out;
- your hands (bottom centre): the load you're carrying and your swim speed above them, the controls line below;
- torch battery (bottom right, once you own a torch);
- messages from Nereid, stamped NEREID (red when urgent).

All the oxygen numbers live in `Game/Oxygen/OxygenTuning.cs` and `DiveGear.cs`. Shop upgrades change the `DiveGear` values.

---

## The daily survey

- **Today's ocean.** `DailySurvey.SeedFor(date)` turns the UTC date into the world seed, so the seabed, wrecks, labs, items, creatures and strains are the same for everyone that day. The survey number counts days from 1 January 2026. The title screen counts down to the next ocean.
- **Expeditions.** PLAY → Single player (or Co-op) puts you on the boat. Dive for as long as you like; end the expedition at the **field station** in the cabin (or take the helm) to file a report, then dive again or go back to the title.
- **Research points (RP)** are the only currency. Sources: scans (25 RP plus 22 per danger level, ×1.5 for a species you'd never scanned, ×2–3.5 for a mutated strain), lab logs (70–160 RP, more further out), finds catalogued as soon as you climb aboard the boat or sent up in the winch basket (worth more the further from the boat), wreck survey fees, and survey order bonuses.
- **Scanner memory.** Scans and logs are held until you're at the boat, where they upload by themselves. Dying loses them. A scan of a species/strain already filed today, or a log already recovered, earns nothing.
- **Survey orders.** Four a day, from the date: scan N species, recover today's item for Recovery Division, and two of: scan a mutated strain, reach a depth, download logs, enter labs.
- **Mutated strains.** About 1 creature in 8 (more in the deep) is a Nereid strain: **Lumen** (bioluminescent), **Gigas** (1.6× size), **Pallid** (bleached) or **Chimera** (spliced colours). The Leviathan has no strains.
- **Your profile** (RP, gear, days dived, deaths, deepest) is saved in the browser; the Field guide, strains and lab archive are kept with your settings. The Survey log lists each day surveyed.

## Creatures

Every creature runs the same small "brain": a state machine (idle → patrol → investigate → chase → attack → flee, plus stunned) with three senses:
- **Sight:** a cone. A lit torch makes you visible from much further away.
- **Hearing:** you make noise when you swim, more when you sprint, carry heavy salvage or ride the scooter. Harpoon shots and sonar pings are loud.
- **Light:** some creatures hate your torch beam or flares.

There are lots of them: Reef Shivers, Kelp Stranglers and Hull Crawlers (often two to a wreck) are more common than they used to be, and the three newest kinds fill the water in between.

Two house rules apply to all of them:
- **A quiet start:** for the first 3 minutes of every expedition nothing hunts, so you can get your bearings. Nereid tells you when that's over.
- **Nothing camps the boat:** a creature that spends 2 minutes within about 30 m of the boat gives up, swims about 60 m away and makes its home out there.

| Creature | Where | What it does | How to deal with it |
|---|---|---|---|
| **Lanternjaw** | Half-buried beside each lure vent (below ~70 m) | Swim into the glowing column and it lunges and bites: −35 s of air and a shove | Don't trust slow, glowing bubbles. A flare sends it back to its hole; the harpoon stuns it |
| **Reef Shiver** swarm | The reef and the kelp, at least 45 m from the boat | Drawn to your torch and to noise. Swirls round your head nibbling the hoses (−3 s of air every second) for up to 5 s. It gives up after 20 s of chasing, and leaves you alone for over a minute after a bite | Torch off, keep still, swim away. A flare or loud noise scatters it |
| **Kelp Strangler** | Disguised as a dark kelp clump in the kelp forest | A tendril grabs your leg and reels you in, squeezing out air | Mash E / X to tear free, or harpoon it. Sneak past with the torch off and moving slowly |
| **Hull Crawler** | Inside every wreck | Hates light. With your torch off it follows you through the dark and claws (−20 s of air) | Keep the torch on and point it at the crawler: it scuttles away. Flares work too |
| **Leviathan** | The drop-off and the abyss (more than one, the further out you go) | Very long and nearly blind: it hunts by sound, and swallows you whole | You can't stun it or scare it off. Go quiet, or throw a noise-maker somewhere else. The screen shakes when it's close |
| **Silt Ray** | Buried in open sand on the reef and the wreck plain, at least 40 m from the boat | Swim low over it (within about 3 m) and it bursts out of the sand and lashes you with its tail (−18 s of air), then glides off and buries itself somewhere else | Look for two small glints on the sand, and swim a little higher over open ground. The harpoon stuns it |
| **Glass Eel** | Mid-water over the drop-off and the abyss, and now and then on the wreck plain | A long, see-through eel with a faint glowing spine. Blind: it hunts by sound only, chases anything it hears and bites (−22 s of air). The HUD warns "IT CAN HEAR YOU · STOP MOVING" | Keep still and it loses you in a couple of seconds. Light and flares do nothing; a noise-maker draws it off. The harpoon stuns it |
| **Drift Bell** | Groups of 3–5 glowing jellyfish over the kelp, the wreck plain and the drop-off | Its trailing threads sting while you're tangled in them (−4 s of air every second). It drifts towards torchlight shining on it | Swim around the group, and keep your torch off them. The harpoon knocks one out for a while |
| **Lure Clam** | Sunk into the seabed from the kelp outwards, at least 50 m from the boat | Lies open with a gold glint in its mouth, just like salvage. Come within about 2 m and it slams shut (−26 s of air and a shove), then stays shut for 16 s | Real salvage doesn't slowly pulse. Pick things up from above. The harpoon keeps it shut for a while |
| **Stillwater Watcher** | Standing in open water past the drop, now and then on the wreck plain, at least 80 m from the boat | Only moves while nobody is looking at it (within 24 m, or 55 m with your torch on). Look away and it rushes you at 8 m/s; its touch costs −30 s of air, then it backs off | Keep it in front of you and back away. In co-op, one diver watches it. A flare holds it still; the harpoon stuns it |

The creature numbers (speeds, senses, damage) live in `Game/Creatures/CreatureTypes.cs`.

---

## Sound

There are no audio files. Every sound is synthesised live with the browser's Web Audio API, from oscillators, filtered noise and envelopes (`wwwroot/js/audio-bridge.js`).

- **Quiet, mostly.** There's no background bed of sea sound. Out on the water you hear yourself (breathing, footsteps on the deck), the boat's diesel idling while you're near it, the creatures, and the sounds below.
- **Distant sounds:** every half a minute or so (more often the deeper you are), something far away makes a noise: a long moan from something very big, knocking on metal, a sunken hull groaning, a sonar ping that isn't yours, something dragging itself along rock, a heavy thud. Each comes from a random direction through a long, cold reverb. Topside, it's the boat's steel creaking. Underwater, everything is muffled more the deeper you go.
- **You:** a regulator hiss and a stream of bubbles with every breath (faster when you sprint or panic, silent while you hold your breath). A heartbeat when you're scared or short of air. A beeping gauge below 25% air.
- **The world:** each creature has its own call and attack sound, positioned left/right and fading with distance. The Leviathan is a sub-bass you feel before you see it. Flares, harpoons, sonar, the winch, the boat's horn (17:00 and departure) and the Company's "ka-ching" when salvage is handed in, including your crewmates' salvage in co-op.
- **Music:** one track, "Company Hold Music", on the title screen, in the co-op lobby and on the expedition report. It's a slow music box in D minor, played through a long reverb and echo over a low drone, with a tritone that drifts in and out, a deep boom about every 40 seconds and the odd groan from somewhere below. It's generated note by note, so it never loops exactly. The menus play only the music. Out on the water there's no music at all.
- **Volumes:** Settings → Sound → Master / Effects / Ambience (the engine and the distant sounds) / Music. Sound fades out when the tab is hidden.
- Browsers only start audio after a click, tap or key press, so the sound starts on your first one. A controller-only player hears nothing until they press a key or click once.
- It works the same in every browser (Firefox, Chrome, Edge, Safari, Brave, Opera). Samples are written with `copyToChannel`, which privacy shields such as Brave's leave alone, and the game keeps asking the browser to resume the sound if it gets paused.
- If the browser still blocks the sound after you've clicked, a **"Your browser is blocking the sound"** button appears at the bottom of the screen; click it. If that doesn't help, check the site's sound and autoplay permissions in your browser (in Brave: the lion icon, or Settings → Privacy and security → Site settings → Autoplay / Sound).

The C# side (`Game/Audio/GameAudio.cs`) mostly watches the game state for changes. So the same code makes the sounds in single player and for every diver in co-op.

---

## Performance

- **Target: 60 FPS.** Once the nearby seabed is built, the game loop allocates almost no memory per frame (`DebugAlloc` reports a few bytes per frame while you stay in explored water). So the garbage collector never causes stutter. On a desktop CPU a frame of game logic and draw calls takes about 3–6 ms.
- **Quality levels** (F2 / Back, or Settings): Low, Medium and High change draw distance, particle counts, light shafts and render resolution (0.75×, 1×, 1.5×).
- **Keep frame rate smooth** (on by default): if the frame rate stays under 50, the render resolution drops a step (down to 55%). It climbs back when there's headroom. Turn on "Show performance stats" to see FPS, CPU time (with the slowest frame of the last half second) and the resolution in use.
- **Download:** about 2.2 MB, cached by the browser after the first visit.
- **Streaming world:** the seabed around the camera is built a little at a time (at most about 3 ms per frame, each chunk spread over several frames), and chunks far behind you are thrown away. Salvage and creatures for a 128 m region appear when a diver gets within 110 m of it, one region per frame. Creatures more than 230 m from every diver doze: they cost nothing and aren't sent to the crew. While building new terrain the game allocates a few kilobytes per frame. Standing still, it allocates almost nothing.

---

## Project layout

```
src/DeepContract/
  Game/
    Core/        shared game-state service (the bridge to the Blazor UI), settings, run saves and best runs (localStorage)
    Input/       keyboard/mouse/controller actions and device auto-detection
    Player/      the swimming controller, the torch battery, the inventory, and how creature attacks affect you
    Oxygen/      air tank, breathing rates, fear, suit pressure, air vents and lures
    Loot/        item definitions and meshes, salvage spawning, the winch basket, pick-up/hand-in logic
    Company/     Nereid Biogenics: the daily survey and its orders, research points, the shop, the lab logs, the field guide, what Nereid says to you
    World/       seeded noise, the endless seabed (built in chunks as you swim), regions, props (rock, coral, kelp), wrecks, colliders, the boat
    Rendering/   camera, meshes, atmosphere, particles, renderer
      Shaders/   GLSL shaders, packed into KNI effects at startup (no content pipeline)
    Audio/       what you hear: watches game state, positions sounds, feeds the synthesiser
    Creatures/   the shared creature brain and senses, the five creatures, their meshes and renderer, noise, flares and noise-makers
    Net/         co-op: the JS bridge, binary messages, the protocol, crewmates and their remote "prey" proxies
  UI/            Blazor (HTML/CSS) components drawn over the game canvas
  Pages/         the page that hosts the canvas and runs the game loop
  wwwroot/       index.html, CSS, data files
    js/          input-bridge.js (pointer lock, device detection); touch-controls.js (on-screen stick and buttons);
                 audio-bridge.js (the synthesiser); net-bridge.js (rooms and messages);
                 trystero-nostr.js (bundled Trystero, MIT); KNI support scripts
.github/workflows/deploy.yml   build + deploy to GitHub Pages
```

---

## How the graphics work

Everything is built from code at startup: no textures or models, and no content pipeline.

- **Geometry:** the seabed is a noise-based heightmap split into 32 m chunks. Every triangle has its own flat normal, which gives the faceted low-poly look. Rocks, coral, kelp, sponges and the boat are assembled from simple shapes. Everything comes from a single world seed, so every co-op player will see the same world.
- **Shaders:** KNI normally needs effects pre-compiled by its content pipeline. Instead, `ShaderEffectFactory` packs GLSL source text into KNI's effect format at runtime. That gives us custom shaders for depth-based light and fog, a torch spotlight cone, red flare light, procedural caustics, swaying kelp, and GPU-animated marine snow, light shafts and vent bubbles. The CPU does almost no per-frame work.
- **Quality levels** change draw distance, particle counts and render resolution.

---

## Co-op (1–4 players)

**How to play together**

1. Everyone opens the game (the same GitHub Pages link).
2. One person picks **Play with friends → Host a game**. They get a 6-character **room code**, plus a **Copy** button.
3. Everyone else picks **Play with friends**, types the code into **Join a game** and presses Enter.
4. When the crew is in the lobby, the host presses **Start a new run** (or **Continue saved run** to bring their own save along).

Friends can also join in the middle of a shift. They start at the boat.

**How it works**

- **No server.** Matchmaking goes through public [Nostr](https://nostr.com/) relays via [Trystero](https://github.com/dmotz/trystero). After that, the players' browsers talk to each other directly over WebRTC, and game data never goes through a server. The room is protected with the room code.
- **The host runs the dive.** The host's browser decides what the creatures do, the clock, the money, and who holds which item. Everyone else swims their own diver and asks the host before picking something up or handing it in. So **the host must keep the game open**: if the host's tab closes, the session ends for everyone.
- **Shared survey:** the crew uses the host's profile: one RP balance, one shop, one set of survey orders. Each diver has their own scanner; uploads at the boat go to the host. Anyone can end the expedition at the field station; only the host starts the next one.
- **Dying:** your salvage drops where you died and you watch a living crewmate (←/→ switches who). You're back at the boat the next morning. If the whole crew dies, the day ends.
- **18:00:** the boat leaves with whoever is aboard. Salvage in the hands of divers at the boat still counts.
- **Saves:** the run saves on the host's browser. Crewmates keep their own solo save untouched.
- Each diver has a colour, a name tag (with distance) and a torch beam that lights the water for everyone.

**Known limitation: strict networks can block peer-to-peer.** Some school, office, hotel and mobile networks block the direct WebRTC connection or the relay websockets. If someone can't join after about 25 seconds, try another network (for example a home connection or a phone hotspot). Trystero's default setup has no TURN relay server, which is what normally gets around this.

**Testing co-op on one computer**

- Add `?net=local` to the URL and open it in two tabs of the same browser. The tabs talk through a `BroadcastChannel` instead of the internet, which is handy for checking things quickly.
- `?relay=wss://relay.example.com` (comma-separated) uses your own Nostr relays instead of Trystero's default list.
- Online play needs the page served over **https** (GitHub Pages is) or `localhost`, because the browser only offers the encryption Trystero needs on secure pages.

---

## Known limitations

- Needs a browser with WebGL and WebAssembly (any recent Chrome, Edge, Firefox or Safari).
- Co-op uses peer-to-peer WebRTC. Some strict networks (school, office, some mobile data) block it. If joining fails, try another network.
- The co-op host must keep the game open: the dive runs in their browser.
- Touch controls need landscape.
- Controller-only players need one click or key press before sound starts (a browser rule).

---

## Credits and licences

- Game code: this repository.
- [KNI](https://github.com/kniEngine/kni) (MonoGame/XNA-compatible framework) and [.NET](https://github.com/dotnet/runtime): open source, see their repositories for licence terms.
- [Trystero](https://github.com/dmotz/trystero) 0.27.0 and its `@noble` dependencies, bundled in `wwwroot/js/trystero-nostr.js`: MIT licence (the notice is kept at the top of the file).
- Fonts, bundled in `wwwroot/fonts/` (Latin subsets, as served by Google Fonts): [Barlow Condensed](https://github.com/jpt/barlow) by The Barlow Project Authors and [IBM Plex Mono](https://github.com/IBM/plex) by IBM Corp. Both are under the SIL Open Font License 1.1; the licence texts are next to the fonts.
- No other third-party art or audio: every model, texture and sound is generated in code.
