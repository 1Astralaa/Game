# Changelog

What changed in each update of NEREID (formerly DEEP CONTRACT), newest first. The same list is in the game: title screen → **What's new**. (It lives in `src/DeepContract/Game/Core/Changelog.cs`; keep the two in step.)

## v1.2: All hands (2026-12-20)

- Hull Crawlers no longer get stuck in walls. They were starting out inside the lab benches and patrolling to spots on top of them; now they stay on open floor, bump off walls and furniture, and pick a new route if they get stuck.
- The boat is a hub: walk up to a labelled station and press E (the touch button says what it does). The specimen lab on the deck (lit tanks) opens the Field guide; the crew lockers open your Survey log; the archive board in the cabin shows the recovered lab logs; the chart table opens the map; the workbench below deck sells gear; the bunks end the expedition; and the galley and the radio have something to say.
- The deck feels lived in: string lights from the deckhouse to the A-frame, deck chairs and a cool box by the stern.
- More life, none of it dangerous: schools of fish that scatter when you swim close, sea turtles, a pod of dolphins porpoising past, gulls circling over the boat, and a flock of seabirds on the horizon.
- Islands on the horizon in every direction, one with a Nereid relay mast and its red light.
- A more realistic sky and sea: puffy clouds lit from the sun's side with darker bases, high wispy cirrus, a proper sun glow, haze near the horizon, wind gusts darkening patches of the sea, and whitecaps further out.

## v1.1: Room to breathe (2026-12-20)

- Less clutter on phones (tested at iPhone 16 size in Safari): the survey panel folds down to one line (orders done, RP, anything waiting to upload); tap it to see the full orders. The depth panel is just the number, and the air panel drops the pulse line.
- Touch buttons re-laid out: all in the bottom-right corner, sized for a thumb, and no longer hidden under the depth readout or stacked on top of each other. Up and down sit in a column above SCAN; pause and full screen sit beside the depth readout.
- The title screen fits a phone in landscape: logo, PLAY and the menus on the left, today's survey on the right, nothing cut off.
- The compass's BOAT marker has its own row under the N/E/S/W letters, so the two no longer overlap.
- Finds are catalogued on the boat: they're filed the moment you climb aboard, or press E anywhere on deck. No more hunting for the stern hatch.
- A clear Back button on every menu screen: a big arrow in the top-left corner that says where it goes (to the title screen, the pause menu, the dive) and which key does the same (Esc, or B on a controller). The old Back rows now have an arrow too.
- Controller camera fixed (from the unreleased v0.20 work): the right stick did nothing until it was pushed 40% of the way, then turned slowly, then suddenly fast. Now small movements register, half tilt turns at a useful speed, and holding full tilt speeds up for quick about-turns.
- Controller rumble (and a buzz on Android phones) when you're hurt, grabbed or holding your breath. Settings → Controls → Vibration.
- Touch: the green action button says what it will do (TAKE, OPEN, READ, GET LOG, HAND IN...), dims when there's nothing to do, and pulses when there is. A MAP button joins pause and full screen, TORCH only shows once you own one, and there's a separate Touch sensitivity setting.
- Phones: in the field station, tap an item to see it and tap again (or BUY) to buy. Before, every tap bought straight away.
- Add the game to your home screen to play it full screen, like an app.

## v1.0: Nereid (2026-12-20)

- The game is now NEREID: Deep Survey. You're a Recovery Division contract surveyor for Nereid Biogenics, a marine biotech company that abandoned its seafloor programme after the Thetis incident in 2011.
- A new ocean every day: the sea is generated from today's date (UTC), so everyone playing on the same day dives the same ocean, and tomorrow there's a new one. No quota, no shift clock, no contracts: dive as long as you like.
- The bioscanner: aim at a creature and hold SCAN (R or right mouse, LB, or the new SCAN touch button). New species and mutated strains earn research points (RP).
- Mutated strains: some creatures are escaped Nereid experiments (Lumen, Gigas, Pallid and Chimera strains), with their own colours, glow and size, worth far more research.
- Abandoned Nereid labs on the seafloor, marked by a red beacon: swim inside and download the research log from the terminal. 16 logs tell what happened; read them in the new Lab archive.
- Nereid equipment scattered across the seabed: supply crates with the logo on, chemical drums, sensor tripods still blinking, mooring buoys and dead survey drones. Lab finds (specimen jars, data cores, mutagen vials) are catalogued for RP.
- Upload or lose it: scans and logs stay in your scanner until you're back at the boat. Die first and they're gone; you wake up on the boat.
- Daily survey orders (scan species, find a strain, reach a depth, recover an item, enter labs) pay bonus RP. Spend RP on gear at the field station, which is also where you end the expedition and file a report.
- A new title screen: one big PLAY button, then Single player or Co-op, with today's survey and your profile beside it. The Bestiary is now the Field guide (with strains and Nereid's own files), and Best runs is now the Survey log.
- Water and seabed look more realistic: smooth rolling seabed with sand ripples and silt, rounded rocks, wavelength absorption (reds fade first), better caustics, and a new sea surface with Fresnel reflections, sun glint, foam and Snell's window from below, under a sky with drifting clouds. Creatures keep their low-poly look.
- Co-op: the crew shares the host's survey; everyone's scanner uploads to it. Old saves from DEEP CONTRACT are not carried over.

## v0.19: Company issue (2026-12-19)

- **A new look for the whole interface,** styled as Company-issued dive gear and paperwork:
  - two bundled fonts: Barlow Condensed for labels and headings and IBM Plex Mono for numbers and text. Before, the game used Consolas, which only Windows has, so most other computers fell back to Courier;
  - every HUD panel and menu shares one style: dark smoked panels with clipped corners, a hairline edge and a yellow Company tick, and hazard tape for real danger (air nearly out, the boat about to leave, something hunting you).
- **HUD:**
  - the contract panel now leads with a big shift clock and the quota; the "DEEP CONTRACT" label in the corner is gone (the performance line, if you turn it on, moves to the bottom right);
  - the depth panel is smaller, with the gauge beside the number instead of a tall, mostly empty box;
  - the air panel shows the percentage too;
  - the hand slots are wider, so item names fit ("Outboard Propeller", not "Outboard P…");
  - the load and swim-speed line moved above the slots, so it no longer runs into the controls line;
  - Company messages are stamped COMPANY, prompts show proper key caps, and the compass has a pointer with north in yellow.
- **Menus:** a bigger title screen, menu rows with a sliding yellow marker, and Company letterhead on shift reports, reviews and termination letters.
- **Fixed: How to play didn't fit on smaller screens.** Its top was cut off; long panels now scroll instead.

## v0.18: Uncharted (2026-12-16)

- **Steer the boat:** there's a ship's wheel at the front of the cabin. Take the helm (E) to choose where the boat sails overnight, from three dive sites. Each one says which way the deep water lies, what the boat anchors over (reef or kelp), how rich the salvage is and how dangerous it is. If nobody chooses, the boat picks one of the three at random. In co-op anyone can set the course, and the crew is told. The shift report says where you're sailing. The same three courses are also on the terminal, under COURSE.
- **A new map every day:** every day is a new dive site, with new seabed, wrecks, salvage, vents and creatures. The deep water lies in a different direction each time, and some sites put the boat out over the kelp, close to the wrecks (riskier, richer), while others keep it far back on the reef.
- **Exploring pays much more:**
  - salvage is worth up to **5 times** as much far from the boat (twice at about 220 m, 3 times at 400 m, 5 times at 760 m and beyond), and some sites are richer than others;
  - **survey fees:** the first diver into each wreck earns the crew a fee (more for wrecks further out), and the first to reach each deeper zone each day earns a bonus ($15 for the kelp up to $90 for the abyss);
  - **finds only far out:** an Unmarked Hard Drive (220 m and further), a Meteorite (300 m) and the Drowned Crown (380 m, in wrecks and the abyss).
- **More scrap:** Lost Snorkel Mask, Wind-up Toy Robot, Coral-Crusted Pistol, Brass Diving Helmet, Jewellery Box, Bronze Statuette and Satellite Fragment, as well as the three far-out finds above.
- **Two new creatures:**
  - the **Lure Clam:** a giant clam lying open on the seabed with a gold glint in its mouth, just like salvage. Reach in and it slams shut on you. Real salvage doesn't slowly pulse;
  - the **Stillwater Watcher:** a tall, pale thing past the drop that only moves while nobody is looking at it. Keep it in front of you (your torch holds it still from further away) and back off. A flare holds it still too.
- **The torch is now bought, not given:** the Dive Torch is $80 at the terminal (upgrades). Without one, F just reminds you that the terminal sells one. The Lithium Torch Cell now needs the torch. Older saves that had the battery upgrade keep their torch.
- **A smoother terminal:** the mouse wheel scrolls the list, holding ↑ or ↓ repeats, the list and selection glide instead of jumping, and the screen updates as soon as you press a key.
- **Fixed: a bright band across the crew-room floor.** Sunlight and the wavy underwater light no longer reach inside the boat, and the cabin floor has matting all the way to the front.
- **Fixed (co-op): feet in the deck.** Each player's boat bobs on its own clock, so a crewmate standing on deck could look sunk into it. They now stand on the boat's floor as you see it (deck, cabin or crew room) and lean with it as it rolls.

## v0.17.1: Sound for everyone (2026-12-16)

- **Fixed: no sound outside Firefox.** In Brave, and possibly Chrome, Edge and other browsers, the game could stay silent. Two things changed:
  - the sound now starts on your first click or key press, the way these browsers require, and the game keeps asking to resume it if the browser pauses it;
  - the game's noise and echo are now built in a way that privacy shields (like Brave's) don't interfere with.
- If your browser still blocks the sound after you've clicked, a button at the bottom of the screen says so; click it to turn the sound on.
- How to play: salvage far out is worth up to 3 times as much (it said 2.5).

## v0.17: All hands (2026-12-14)

- **The quota closes the contract:** once you meet the quota, the contract ends that evening with your performance review. You don't have to sit through the rest of the days. Every day you finish early pays an **early-finish bonus** (15% of the quota per day, so $100 a day on contract #1), on top of the overtime for anything above the quota. The contract panel, the shift report and the terminal all say when the contract closes tonight.
- **Fixed: a zoomed-in, off-centre view.** On Medium or Low quality, or once "keep frame rate smooth" lowered the resolution, the game drew only the bottom-left part of the picture, blown up to fill the screen. That's why crewmates' feet seemed to sink into the deck and name tags floated off to one side. You now see the whole view at every quality.
- **Crewmates stand properly on deck:** feet on the planks, arms by their sides, fins on their feet, with the name tag just over their head.
- **A smooth compass:** the strip along the top now moves every frame instead of ten times a second, so it no longer stutters as you turn.
- **Surfacing feels better:** you rise smoothly to the top without bouncing out of the water, and then float there. Swimming forward at the surface keeps you at the surface; look down and swim, or press C, to dive.
- **Anyone can clock out:** any diver in the crew can end the shift at the terminal, not just the host. Everyone sees who did it.
- **Inside the boat:**
  - walk into the deckhouse through the door at the back: lockers, a mess table, a galley with a coffee machine and the chart table;
  - take the stairs down to the crew room below deck: bunks, a workbench, crates and a table;
  - you can swim right under the hull.
- **A new terminal:** credits, the quota bar, the days left and the target at the top; the shop split into upgrades and equipment, each marked with its price, OWNED or LOCKED; a details card with a BUY button; and a clear CLOCK OUT button. The list scrolls to follow your selection.
- **Salvage receipts:** handing in at the hatch, or sending up the winch basket, prints an itemised receipt: each item and its value, any target bonus, the total, and the quota bar filling from before to after (with a stamp when you meet it). In co-op, the diver who handed in gets the receipt and the rest of the crew gets a message.
- **Fixed (co-op):** the crew's shift report could show the quota and credits from just before the end-of-day collection.

## v0.16: Field notes (2026-12-14)

- **A new underwater soundscape:**
  - the hissing "wind" is gone. Swimming hard now makes only a soft, low rush, and the regulator's in-breath is quieter;
  - the sea sounds alive: snapping shrimp crackling on the reef, dolphins whistling and clicking, grunting fish, whales singing far off, streams of bubbles, all under a deep, slow swell;
  - the deeper you go, the fewer friendly voices, and the more of the old knocks, groans and scrapes.
- **Horror tracks:** every few minutes underwater (the first after a minute or two), a short piece of music creeps in for about a minute: *Pressure* (a crushing drone and a slow heartbeat), *Drowned Lullaby* (a music box out of tune) or *Choir Below* (voices that shouldn't be down here). They're made on the fly, so never quite the same twice, and follow the **Music volume** setting.
- **Bestiary:** title screen or pause menu → **Bestiary**. Every creature has a page: what it is, where it lives, how dangerous it is, and the Company's advice. Pages unlock the first time you meet each creature (get a good look at it, or get hurt by it), with a message when you do and a NEW badge until you read it. What you've found stays between runs.
- **Feedback:** title screen or pause menu → **Feedback**. Choose bug report or feature idea, write a title and a few lines, then **Send on GitHub** to open a filled-in issue on the game's GitHub page (it needs a free GitHub account), or **Copy as text** to paste it anywhere. Your build number, browser, controls and quality are added for you, nothing else.

## v0.15: Deeper trouble (2026-12-14)

- **Three new creatures:**
  - **Silt Ray:** lies buried in open sand with only its eyes showing. Swim low over it and it bursts out and lashes you with its tail. Watch for glints on the sand, and swim a little higher over open ground.
  - **Glass Eel:** a long, see-through eel in the deep water past the wrecks. It's blind and hunts by sound: keep still and it loses you. A noise-maker draws it off.
  - **Drift Bells:** groups of glowing jellyfish over the kelp and the wreck plain. Their threads sting, and they drift towards your torchlight.
- **More creatures everywhere:** more Reef Shivers and Kelp Stranglers, and often two Hull Crawlers to a wreck.
- **The quota works like a proper cycle:** no more raising it mid-contract. Each contract starts again from $0 handed in, and the next quota is a bit higher than the last ($600, $825, $1,075, $1,350...). Anything above the quota pays a third again as overtime at the review.
- **Exploring pays much more:**
  - salvage is worth up to 3 times as much far out (it was 2.5 times), and the bonus starts sooner;
  - the contract panel shows **Value here ×N** for where you are;
  - there's less salvage near the boat, and more in far-off wrecks;
  - far from the boat, **lost cargo pods** are worth a lot. Their beacons show on the map from 150 m away.
- **Smoother BOAT marker:** it glides around the screen instead of jumping, the arrow turns smoothly, and the diamond and arrow fade into each other.
- **A cleaner HUD:**
  - frosted, rounded panels with soft shadows;
  - clearer hand slots with key-cap numbers, and the one in use lifts and glows;
  - eased bars and memo-style Company messages;
  - the controls line shortens to the essentials after the first minute of each shift.
- **"IT CAN HEAR YOU"** now also warns you when a Glass Eel is on your trail.

## v0.14.2: Crew fix (2026-12-14)

- **Fixed co-op flickering between the pause menu and the game:** in co-op, the game stopped asking for the mouse whenever the pause menu was up. So the moment you got the mouse back, it let go of it again, and the screen flipped between the pause menu and the dive. Now clicking **Resume** takes you straight back into the dive and you stay there.

## v0.14.1: Solid steps (2026-12-14)

- **Fixed falling through the boat:** jumping on the dive platform or the stern steps could carry you into the side of a step, and you'd fall through the boat and keep sinking while the game still thought you were standing on deck. The steps and decks are now solid all the way down: you slide along them instead. If you ever do end up inside the boat, you're put back on top or dropped safely into the water.

## v0.14: Charted waters (2026-12-14)

- **A map:** M (D-pad up, or MAP on touch screens) opens a survey chart around you, north up, coloured by depth with contour lines. It marks you, the boat, your crew, and the wrecks and air vents you've found. Z (D-pad down) zooms: 240 m, 600 m or 1.5 km across.
- **Boat marker:** a yellow BOAT marker with the distance shows where the boat is. When it's off screen the marker sits on the edge and points the way.
- **More ways aboard:** four yellow ladders on the sides of the boat (two each side), with gates in the rails. Swim into a ladder to climb up, or walk through a gate to jump in. The stern platform still works.
- **Smoother climbing:** climbing out follows a smooth curve up the ladder and over the edge, taking a bit longer for the taller side ladders.
- **The quota goes up:** meet it with days to spare and the Company raises it at the end of that day: to what you've handed in plus 40% of the original quota for each day left. Every day of the contract counts now.
- **Exploring pays:** salvage is worth more the further from the boat you find it (full price within 60 m, up to 2.5 times at about 660 m), and there's less of it within 90 m of the boat.
- **Tool belt:** two new upgrades at the terminal, Tool Belt ($120) and Tool Belt II ($260), each add a slot off to the side of your hands that holds only tools (keys 5 and 6). Tools go on the belt first, so your hands stay free for salvage.
- **Bow fixes:** the two sides of the hull now meet at a proper stem, the Company diamonds lie flat on the hull instead of sticking out, and the anchor line leaves over the bow instead of through it.

## v0.13: Breathing room (2026-12-14)

- **Camera motion choice:** on first launch (and once for existing players) the game asks whether you want **Full motion** or **Reduce motion**. Reduced keeps the camera steady: no swimming sway or bob, no camera roll or shake, a boat that sits still in the water, an eased head height when floating on the waves, and a title screen that doesn't drift. Change it any time in Settings → Graphics → Camera motion.
- **A quiet start:** nothing hunts for the first 3 minutes of a shift. The Company tells you when the water wakes up.
- **Nothing camps the boat:** any creature that hangs around within about 30 m of the boat for 2 minutes gives up and swims off about 60 m, and makes its home out there.
- **Reef Shivers are less clingy:** fewer swarms, none within 45 m of the boat, shorter sight and hearing, shorter bites, and they give up after 20 s of chasing and leave you alone for over a minute after a bite.
- **More of everything else:** a Hull Crawler in every wreck, and more Kelp Stranglers in the kelp.
- **More and bigger salvage:** about 75% more loose salvage, up to 14 items in a big wreck and 8 in a small one, and salvage is drawn at least 2 times larger and never smaller than 70 cm.
- **Boat fixes:** the zinc blocks on the hull sit on the plating instead of floating beside it, and the bulbous bow is joined to the hull.
- **What's new** only puts the NEW badge on the newest update.
- Saved runs from before this update keep their money and upgrades, but salvage you'd already handed in reappears (item numbering changed). Co-op players need the same version.

## v0.12: All aboard (2026-12-14)

- **A bigger boat, and you start on it:** the *Quarterly Outlook* is now 28 m long and 8.6 m wide, with a long open work deck. Every shift (and every crew member in co-op) starts standing on that deck, each in their own spot.
- **Walking on board:** walk around the deck with WASD, jump with Space. Steps at the back lead down to the dive platform. Step off its edge to dive, and swim into the back of it to climb out. The rails keep you from falling over the side.
- **The terminal** has moved onto the work deck, against the deckhouse. The salvage hatch stays on the dive platform.
- **Crewmates** stand upright on deck instead of floating sideways.
- **Sound:** the sea sounds and the underwater rumble and hum are gone. Out on the water it's mostly quiet: your breathing, your footsteps on the deck, the boat's engine idling while you're near it, the creatures, and every half a minute or so a distant sound (a moan, knocking, a far-off sonar ping, metal groaning), more often the deeper you go. Music only plays on the menus.
- **More salvage and more creatures:** about 50% more loose salvage, up to 11 items in a big wreck, more shivers and stranglers, a Hull Crawler in half the small wrecks too, and the abyss is busier. Salvage is drawn at least 1.6 times larger and never smaller than half a metre.
- **The terminal is always one size,** whatever is selected or written on it.
- **NEW badge:** What's new shows a NEW badge when there's an update you haven't read, and marks the new entries in the list.
- Saved runs from before this update keep their money and upgrades, but the salvage you'd already handed in reappears (item numbering changed). Co-op players need the same version.

## v0.11: Tidier menus (2026-12-14)

- **Settings in sections:** Graphics (quality, field of view, frame rate, performance stats), Sound (master, effects, ambience, music), Controls (device, mouse and controller sensitivity, invert look) and Gameplay (single-player death). Pick a section to see its settings.
- **What's new is a list:** every update is listed newest first. Pick one to read what it changed, and step to newer or older updates from there.
- **Menus play only the music:** the sea and the deep hum no longer play under the title screen, the lobby or the end-of-day screens.

## v0.10: A bigger boat and something to listen to (2026-12-14)

- **New boat:** the *Quarterly Outlook*, a 21 m dive-support vessel (the old boat was about 13 m). It has a bridge with wraparound windows, a radar mast, a funnel, life rafts, a working deck with a Company container and a rack of tanks, and a yellow A-frame at the stern that lowers the winch basket.
- **Dive platform:** divers come up onto a grating platform at the stern, with two ladders into the water. The salvage hatch is in the middle of it, and the Company terminal kiosk is on its left (port) side.
- **"At the boat"** (torch charging, handing in, the 18:00 departure) is now measured from the hull, not the middle of the boat, so it works the same along the whole length of the bigger boat.
- **Title music, "Company Hold Music":** a slow, uneasy music box over a low drone, with a distant boom and the odd groan from below. It plays on the title screen, in the lobby and between shifts. Out on the water there's only the sea.
- **New setting:** Music volume.
- **New:** this changelog, and a What's new screen on the title menu.

## v0.9: The endless sea (2026-12-14)

- The sea no longer has an edge. Wrecks, vents, salvage and creatures keep appearing as you explore.
- More salvage and more creatures everywhere.
- The settings panel stays the same size whichever row is selected.
- How to play opens the first time someone starts a run or opens Play with friends.

## v0.8: Sound, touch and speed (2026-12-13)

- Sound synthesised live in the browser: ambience, breathing, a heartbeat, alarms and creature calls.
- Touch controls for phones and tablets.
- Low / Medium / High quality, and automatic resolution to hold 60 FPS.

## v0.7: Co-op (2026-12-13)

- Play with 1–4 friends using a room code. No accounts and no game server.

## v0.6: The full run (2026-12-13)

- 12-hour shifts, 3-day contracts and a performance review.
- Title screen, pause menu, saved runs, best runs and settings.

## v0.5: Something down there (2026-12-13)

- Five creatures, each with its own senses and weakness.
- Flares, noise-makers, a stun harpoon and sonar.

## v0.4: Salvage (2026-12-13)

- Salvage to carry, a quota to meet, wrecks to search and a shop on the boat.

## v0.3: Air is the clock (2026-12-13)

- Oxygen, air vents, pressure and the torch battery, with a diving HUD.

## v0.2: Into the water (2026-12-13)

- Swimming, underwater light and fog, the seabed and the first boat.

## v0.1: First light (2026-12-13)

- The game runs in the browser and deploys to GitHub Pages.
