# FLOOR STORIES

[Play Solkajen](https://enkeldesign.github.io/FLOOR/) · [Design and architecture](docs/design.md) · [Cloudflare setup](docs/cloudflare.md) · [Story engine and evaluation](docs/stories.md)

Build a small Swedish waterfront tower. Follow a neighbour on the way home, see who gets stuck at the lift, and decide whether the next rent payment should go towards soundproofing, a second lift or a winter garden. The first playable tower has a lobby, eight upper floors and a five-star goal. The game is in Swedish.

## A first morning

1. Choose **Bygg lobby**. Try **Bostad**, **Kontor**, then **Kafé**. Tap a room to inspect it. Drag up and down to move between floors.
2. Open **Huset**. A café above a home can prompt a noise complaint. Insulate the home or change the layout. Under **Folk**, look for Alva’s memories.
3. Use **12×** to see a day pass. Open **Kajbladet** in **Huset** after midnight. Compare the morning rush with staggered shifts before spending money on another lift.

The list icon opens the full text interface. Use **P** to pause, **1–5** to switch panels, left and right to browse, and **+** and **−** to change speed. Single-key shortcuts can be disabled. Tab and Enter operate the controls.

## Keeping a tower

The public browser build runs on the device. It saves in the current browser and pauses while closed. Wait for the offline confirmation in the text view’s help before travelling. Clearing site data, private browsing and opening the game in a separate home-screen app can leave you without that save.

Under **Flytta eller säkerhetskopiera tornet**, download a JSON file before switching browsers or devices. On the other device choose the file, check the day and population, then confirm. The previous tower is kept locally for undo. Keep separate file copies for longer history.

## Development

Requirements include .NET 10 SDK, Node 24, Python 3.12 and Playwright. From the repository root, run the following in a clean checkout.

~~~sh
npm ci
npm run check
npm test
npm run dry
dotnet run -c Release --project tests/Simulation
dotnet publish web/Floor.Web.csproj -c Release -o dist/game
python web/offline.py dist/game/wwwroot
python -m pip install playwright==1.56.0
python -m playwright install chromium webkit
python web/smoke.py dist/game/wwwroot chromium webkit
python -m http.server 8080 --bind 127.0.0.1 --directory dist/game/wwwroot
~~~

Open [localhost](http://127.0.0.1:8080/). Use `npm run generate` after changing `contracts/game.ts`. CI checks the generated Unity DTOs and JSON schemas for drift. Build output goes in `dist/`.

For Unity, add `unity/` in Unity Hub with 6000.3.26f1. Allow package resolution, open an empty scene and enter Play. The camera, game view and input handlers are created in code. The local package in `src/Floor.Simulation` is also the engine used by the browser player. The browser build uses .NET WebAssembly and Canvas. It runs without a Unity license or the Editor. Native Unity builds and on-device accessibility still need separate testing.

## Deployment boundary

The [checks workflow](.github/workflows/verify.yml) independently tests the game and Worker. A passing push of code to main publishes only the browser build to GitHub Pages. Pull requests produce a downloadable web artifact. No Cloudflare credentials, live inference, analytics, background sync or remote deployment are part of this workflow.

This is an early playable release. The isolated Cloudflare backend and Unity client are available for development. Public accounts, automatic sync, generational households and live generated stories remain future work.
