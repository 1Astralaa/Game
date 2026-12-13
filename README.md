# DEEP CONTRACT

A low-poly co-op diving horror game that runs in your browser.

You're a contract diver for a cheerful, faceless deep-sea salvage Company. Swim down through reef, kelp, wrecks and the abyss, recover what the Company wants, watch your oxygen, and avoid the things that live down there. Meet the quota or get "let go".

Written in **C#** with **KNI** (a MonoGame/XNA-compatible framework) compiled to **WebAssembly + WebGL**. All art is generated in code. Hosted free on **GitHub Pages**.

> **Status: Milestone 1 of 8.** The project builds, a spinning low-poly cube renders in fog with an HTML overlay on top, and GitHub Actions deploys it to GitHub Pages. Gameplay starts in Milestone 2.

**Play it:** `https://<username>.github.io/<repo-name>/` (for this repo: https://1astralaa.github.io/game/)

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

## Controls (planned)

| Action | Keyboard & mouse |
|---|---|
| Swim | W A S D |
| Look | Mouse (click the game to lock the pointer) |
| Ascend / descend | Space / C |
| Sprint-swim (uses more O2) | Shift |
| Interact / pick up | E |
| Drop | Q |
| Torch | F |
| Inventory slots | 1–4 |

Gamepad and touch controls are also planned. The game will detect which device you're using and switch automatically.

---

## Project layout

```
src/DeepContract/
  Game/
    Core/        shared game-state service (the bridge to the Blazor UI)
    Rendering/   camera, mesh builder, vertex format
    Player/ Oxygen/ Creatures/ Loot/ World/ Company/ Net/ Input/   (filled in by later milestones)
  UI/            Blazor (HTML/CSS) components drawn over the game canvas
  Pages/         the page that hosts the canvas and runs the game loop
  wwwroot/       index.html, CSS, JS interop, data files
.github/workflows/deploy.yml   build + deploy to GitHub Pages
```

---

## Co-op (planned for Milestone 7)

Peer-to-peer over WebRTC using [Trystero](https://github.com/dmotz/trystero), so there's no game server. The host gets a short room code and friends type it in to join. The host's browser runs the world and the others follow along.

**Known limitation:** some strict networks (school, office, some mobile carriers) block peer-to-peer connections. If joining fails, try another network.

---

## Known limitations

- Needs a browser with WebGL and WebAssembly (any recent Chrome, Edge, Firefox or Safari).
- The first load downloads about 2.5 MB. After that the browser caches it.
