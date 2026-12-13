# DEEP CONTRACT

A low-poly co-op diving horror game that runs in your browser.

You're a contract diver for a cheerful, faceless deep-sea salvage Company. Swim down through reef, kelp, wrecks and the abyss, recover what the Company wants, watch your oxygen, and avoid the things that live down there. Meet the quota or get "let go".

Written in **C#** with **KNI** (a MonoGame/XNA-compatible framework) compiled to **WebAssembly + WebGL**. All art is generated in code. Hosted free on **GitHub Pages**.

> **Status: Milestone 3 of 8.** You can swim around a procedurally generated dive site: a shallow reef, a kelp forest, a wreck plain, a cliff and the abyss. There's the Company boat, a torch with a battery, fog and darkness that deepen with depth, light shafts, caustics and marine snow. Your air runs out: surface or find an air vent before you drown, and don't go deeper than your suit is rated for. Loot and creatures come in later milestones.

**Play it:** `https://<username>.github.io/<repo-name>/` (for this repo: https://1astralaa.github.io/Game/)

---

## Running it locally

**You need:** the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (the current long-term-support release). No extra workloads are needed; the WebAssembly bits are downloaded from NuGet automatically.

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
1. Installs .NET 10 and runs `dotnet publish -c Release` (trimmed, with pre-compressed Brotli files).
2. Rewrites `<base href="/">` in `index.html` to `/<repo-name>/` so files load from the project URL.
3. Adds an empty `.nojekyll` file so GitHub Pages serves the `_framework` folder.
4. Copies `index.html` to `404.html` as a fallback.
5. Uploads and deploys with the official `actions/upload-pages-artifact` and `actions/deploy-pages` actions.

GitHub Pages can't serve Brotli-compressed files with the right headers, so the page downloads the small `.br` files and decompresses them in the browser. The download is about 2.5 MB instead of about 7 MB. To skip this when debugging, add `?nobr` to the URL.

---

## Controls

On first launch the game asks which device you're playing on. After that it switches automatically to whichever device you last used. Your choice and other settings are saved in your browser.

| Action | Keyboard & mouse | Controller |
|---|---|---|
| Swim | W A S D | Left stick |
| Look | Mouse (click the game to lock the pointer, Esc to release) | Right stick |
| Ascend / descend | Space / C | A / B |
| Sprint-swim (uses almost twice the air) | Shift | LT or click the left stick |
| Torch | F | Y |
| Interact / pick up *(Milestone 4)* | E | X |
| Drop *(Milestone 4)* | Q | RB |
| Inventory slots *(Milestone 4)* | 1–4 | D-pad left / right |
| Cycle graphics quality (Low / Medium / High) | F2 | Back / View |
| Respawn after dying | E or Enter | A |

Touch controls (phones and tablets) are planned for a later milestone. For now, touch players see a note asking them to use a keyboard or controller.

**Testing tips** (paste these into the browser's developer console, F12):

| What | Command |
|---|---|
| Jump anywhere | `DotNet.invokeMethod('DeepContract', 'DebugTeleport', x, y, z, yawDegrees, pitchDegrees, torchOn)` |
| Example: the abyss, torch on | `DotNet.invokeMethod('DeepContract', 'DebugTeleport', 345, -140, 0, 90, -30, true)` |
| Set your air to N seconds | `DotNet.invokeMethod('DeepContract', 'DebugOxygen', 5)` |
| List air vents (x, y, z, air/lure, reserve) | `DotNet.invokeMethod('DeepContract', 'DebugVents')` |

The boat is at x = 0 and the seabed falls away towards +x.

---

## Oxygen, pressure and the torch

- **Your tank holds 120 seconds of air** at a calm, shallow breathing rate. It drains faster when you:
  - sprint (about ×1.9)
  - go deeper (×1.5 at 75 m, ×2 at 150 m)
  - are scared (up to ×1.6). Fear builds in deep darkness without your torch, and when your air runs low.
  - carry heavy salvage (from Milestone 4).
- **Refill** by putting your head above the water (fast) or by hovering in the bubble column of an **air vent** (slower). Vents hold a limited amount of air and slowly recover after you've drained them.
- **Lures:** below about 70 m, some "vents" aren't vents. Their bubbles rise slowly and evenly and glow faintly in the dark, where real bubbles only show up in your torch beam. They give no air. In Milestone 5 something will be waiting at the bottom of them.
- **Empty tank:** you get about 10 seconds of held breath (less if you sprint), then you drown.
- **Pressure:** the standard suit is rated to 120 m. Deeper than that, suit pressure builds up. Go back up before the bar fills, or you're crushed.
- **Torch battery** lasts 5 minutes. It flickers when low, dies when empty, and recharges while you float next to the boat.
- **Dying** shows an incident report. For now you respawn at the boat. Milestone 6 adds the full run loop, including the "end the run" setting for single player.

The HUD shows:
- a compass along the top, with a boat marker;
- air left, the drain or refill rate, and your pulse (bottom left);
- depth, zone, seabed depth, the suit's rated depth and suit pressure (right);
- torch battery (bottom right);
- messages from the Company.

All the oxygen numbers live in `Game/Oxygen/OxygenTuning.cs` and `DiveGear.cs`. The shop upgrades in Milestone 4 change the `DiveGear` values: a bigger tank, spare canisters, a rebreather, a reinforced suit.

---

## Project layout

```
src/DeepContract/
  Game/
    Core/        shared game-state service (the bridge to the Blazor UI) and saved settings
    Input/       keyboard/mouse/controller actions and device auto-detection
    Player/      the swimming controller and the torch battery
    Oxygen/      air tank, breathing rates, fear, suit pressure, air vents and lures
    Company/     what the Company says to you
    World/       seeded noise, seabed, props (rock, coral, kelp), colliders, the boat
    Rendering/   camera, meshes, atmosphere, particles, renderer
      Shaders/   GLSL shaders, packed into KNI effects at startup (no content pipeline)
    Creatures/ Loot/ Net/   (filled in by later milestones)
  UI/            Blazor (HTML/CSS) components drawn over the game canvas
  Pages/         the page that hosts the canvas and runs the game loop
  wwwroot/       index.html, CSS, data files
    js/          input-bridge.js (pointer lock, touch detection); KNI support scripts
.github/workflows/deploy.yml   build + deploy to GitHub Pages
```

---

## How the graphics work

Everything is built from code at startup: no textures or models, and no content pipeline.

- **Geometry:** the seabed is a noise-based heightmap split into 32 m chunks. Every triangle has its own flat normal, which gives the faceted low-poly look. Rocks, coral, kelp, sponges and the boat are assembled from simple shapes. Everything comes from a single world seed, so every co-op player will see the same world.
- **Shaders:** KNI normally needs effects pre-compiled by its content pipeline. Instead, `ShaderEffectFactory` packs GLSL source text into KNI's effect format at runtime. That gives us custom shaders for depth-based light and fog, a torch spotlight cone, procedural caustics, swaying kelp, and GPU-animated marine snow, light shafts and vent bubbles. The CPU does almost no per-frame work.
- **Quality levels** change draw distance, particle counts and render resolution.

---

## Co-op (planned for Milestone 7)

Peer-to-peer over WebRTC using [Trystero](https://github.com/dmotz/trystero), so there's no game server. The host gets a short room code and friends type it in to join. The host's browser runs the world and the others follow along.

**Known limitation:** some strict networks (school, office, some mobile carriers) block peer-to-peer connections. If joining fails, try another network.

---

## Known limitations

- Needs a browser with WebGL and WebAssembly (any recent Chrome, Edge, Firefox or Safari).
- The first load downloads about 2.5 MB. After that the browser caches it.
