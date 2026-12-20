# Transit Empire

<img src="Docs/Previews/app_icon.png" width="128" align="right" alt="App icon">

A quiet, melancholic railway tycoon for iPhone (and Windows), made in Unity 6 with URP 2D.
You start with one lonely station at the edge of an unknown continent. Each "Explore New City"
reveals a hidden city, which joins your network by a line to its nearest station. Trains run
on their own, passengers pay when they arrive, and the map slowly comes out of the mist.

![World map](Docs/Previews/map_view_mock.png)
![Station dioramas](Docs/Previews/station_dioramas.jpg)
![Story scenes](Docs/Previews/cutscenes.jpg)
![Towns up close, as each country builds them](Docs/Previews/towns_up_close.jpg)

## Snelstart (Nederlands)

1. Installeer **Unity 6000.0.40f1** met **iOS Build Support** (en Windows Build Support als je wilt) via Unity Hub.
2. Open deze map als project. Bij de eerste keer openen draait `Transit Empire > Setup Project` automatisch: player settings, TextMeshPro-resources, URP 2D, de scène en de build-instellingen worden ingesteld. Vraagt Unity om een herstart (Input System), klik dan op *Yes*.
3. Druk op **Play**. De game start vanzelf, er hoeft niets in de scène te staan.
4. iOS: `Transit Empire > Build iOS Xcode Project`, open `Builds/iOS/Unity-iPhone.xcodeproj` in Xcode en kies je team om te signen.
5. Unsigned IPA zonder Mac: voeg de drie secrets toe (zie [Unsigned IPA via GitHub Actions](#unsigned-ipa-via-github-actions)) en start de workflow **iOS unsigned IPA** op het tabblad *Actions*. De `.ipa` staat daarna bij de artifacts van die run.

## Status: what is verified and what is not

| Area | State |
| --- | --- |
| Simulation (world generation, cities, passengers, trains, economy, events, upgrades, research, contracts, achievements, decisions, landmarks, freight, lines, legacy, statistics, story, train classes, station types, logbook, national works, offline earnings, saves) | Implemented, engine-free, covered by 59 headless tests (including old-save compatibility for the atlas and the offline-earnings timing) |
| Procedural art and audio (terrain, towns up close, fog, sprites, dioramas, station buildings, train classes, travellers, story scenes, icons, SFX, generative music) | Implemented, rendered and inspected headlessly (see `Docs/Previews`) |
| Unity layer (map, station view, UI, input, audio playback, boot) | Implemented; compiles in Unity 6000.0.40f1 and builds for iOS in CI without errors or warnings. It has **not yet been played in the Editor or on a device**. Expect some layout and tuning work after the first run. |
| Editor setup and build menu | Runs in CI (batch mode) before every iOS build. Not yet tried interactively. |
| GitHub Actions IPA workflow | Working: produces `TransitEmpire-unsigned.ipa` (about 38 MB) with Xcode 16.4. |

## Features

**Pace and play.** The railway never makes you wait long for the next thing to do:

- **Prices follow your income.** A new city never asks for much more than 2½ minutes of steady income, an expedition for about 9 minutes and a voyage abroad for about 25. Above that the price is softened, not erased (`cap × (list / cap)^0.25`), so a well-run railway still expands faster than a neglected one. The Explore button shows how long until the next city is affordable.
- **Rush hour**: your own lever. Tap it and every fare doubles and trains run 50% faster for 40 seconds, then the crews rest for three minutes.
- **Opportunities**: every minute or so something worth tapping turns up at one of your stations for 15 seconds, marked by a beacon on the map and a card on screen: lost luggage (a small sum), an investor (a large one), a tourist wave (all fares ×3 for 30 s, which stacks with rush hour), a scout's tip (a free city), an inventor's notes (research) or a spare crew (rush hour ready again).
- **Stars**: each station earns up to six stars as you buy upgrades there (at 10, 25, 45, 70, 100 and 140 levels). Each star multiplies its fares by 1.5.
- **Finds**: some sites hold something special (a market town, a silver mine, a royal residence, a gold rush...), fixed by the world seed. About one city in six is notable, one in fourteen rare and one in fifty legendary, with fares ×1.3, ×1.75 or ×3 there. The reveal says so with a banner, and legendary finds with confetti.
- **The survey office**: from twelve stations on, the **Auto** switch beside Explore discovers a city by itself whenever one is affordable, without the cinematic. Expeditions and voyages stay your call.
- **Your railway (overview)**: the list button next to the treasury opens a full-screen view of the company. Totals sit across the top: stations, income, best station, stars, upgrades ready to buy, crowded stations. Below is every station with its income (and share), level, stars, find and crowding, and the upgrade it should get next with a Buy button. Filters show the best, the weakest, the ones ready to upgrade, near a star or crowded, and tapping a row opens its full sheet. On the right, **Best buys** ranks every station, fleet and network upgrade in reach by how soon it pays for itself (estimated extra income per minute and payback time). **Smart upgrade** spends 25%, 50% or all of the treasury in that order.
- **The daily timetable**: a reward for each day you come back, growing through a seven-day week (minutes of income, research, a ready rush hour). Missing a day starts the week over; nothing is taken away.

- **Procedural continents** with fog of war and hidden city sites. Every save has a seed, so a world can be reproduced.
- **More than 300 fictional city names**, never repeated within a save. Data-driven **city themes** (Industrial, Coastal, Technology, Cultural, Rural, Commercial, Capital, Frontier) change demand, fares, VIP chance and growth, and set the city's skyline in the station view.
- **Explore New City**: costs scale (€5k → €15k → €39k → €89k …, tunable in `balance.json`); the discovery is staged on the map with camera, line drawing, a medallion pop and the mist lifting, followed by a city card. **Expeditions** open new continents by ferry.
- **Automatic trains** with acceleration, braking, platform reservation and dwell time. All train motion lives in `TrainSystem`, so a manual driving mode can be added later.
- **Passengers** (normal, VIP, tourist, business, worker) with real destinations, routed over the network (Dijkstra). Fares depend on distance and are **paid on arrival**.
- **Weighted random events**, plus station, fleet and network upgrades.
- **Two views**. The station view (a layered parallax diorama with arriving trains and travellers) is the only view at first. The world map unfolds once you have a second city. The transitions dive into and rise out of the map.
- **Mobile first**: touch gestures through the Input System (legacy fallback included), safe-area aware UI, TextMeshPro, battery-saver mode, autosave and save-on-background with offline earnings, and versioned saves with migration. Offline earnings pay exactly the time you were away: closing and reopening a few seconds later pays nothing, and returning from the home screen (app still in memory) pays the gap once.
- **City levels**: every city grows from level 1 to 10 as travellers pass through, gaining demand, concourse room and fares.
- **Research**: a 21-node tree across five eras (Diesel → Electric → Silver Arrow → Moonline Maglev). It unlocks freight, station shops and hotels, block signalling, cheaper lines, faster research and more (`Resources/Data/research.json`).
- **Contracts**: three short-term jobs at a time (bring travellers to a city, carry VIPs, earn a sum, grow a city, haul freight...) with money and research rewards. They can be swapped after a cooldown.
- **Achievements**: 49 milestones with rewards (`Resources/Data/achievements.json`).
- **Freight**: once researched, every arrival also earns goods revenue. Industry and farms supply, capitals and markets consume.
- **Station shops and hotels**: passive income from travellers and tourists.
- **Build your own lines**: connect any two cities on the same continent (up to 900 km) from the station panel.
- **Legacy (prestige)**: after €2M total earnings, found a new railway in a fresh world. Legacy points permanently raise fares, research speed and starting money.
- **Decisions**: every few minutes a choice pops up, with 14 situations such as a lantern festival, a strike, an investor, a storm warning or a royal visit. Each option has a cost, a reward, timed effects and sometimes a risk (`Resources/Data/decisions.json`).
- **Landmarks**: 8 one-off city buildings (Market Hall, Museum, Works & Foundry, University, Grand Terminal, Stadium, Opera House, Harbour Office). Each city has one slot, with more at city levels 4 and 8.
- **Ledger**: tap the treasury for income and passenger charts over the last 30 minutes, the income sources and the busiest stations.
- **Visible fleet generations**: researched train models change the trains in the station view and on the map. The first engines steam, diesels have exhaust stacks, electric trains carry a pantograph that sparks at the wire, the Silver Arrow is streamlined and the maglev floats on a soft glow.
- **Evening light**: windows switch on one by one at dusk (and some go dark late at night), towns glow around their stations on the night map, and sunrise and sunset warm the sky and the map.
- **Guided tutorial**: a 10-step coach (explore, map, station, upgrades) that waits for you to do each step. It can be skipped and replayed from Settings → Help.
- **Light and weather**: gas lamps flicker and pour light onto the platforms, locomotives switch on headlamps at dusk, the sea glints under the moon, sun shafts slant through the haze by day and stars twinkle at night. Deterministic weather fronts drift across the world (rain, snow, dawn fog, the odd lightning flash in a night storm). Trains rock on the rail joints, steam billows when they pull out, travellers wander along the platforms, ferries bob with a wake, cloud shadows sweep the land, and small flocks of birds cross the map.
- **The atlas: 45 countries (9 × 5), 45× the old map.** Your home country is exactly the world you already had: every station, site, line and price stays where it was (a test checks this bit for bit). Around it lie 44 more countries, each with its own continents, climate, landscape (shires, archipelagos, highlands, drylands, fjords, plains, rain coasts, lake country, the frozen north, ash isles) and manner of building. Countries are generated lazily, one at a time, in a fixed order, so the same seed always grows the same atlas. They sit under thick mist until you open them, and the camera cannot pan into closed countries. Once every continent at home is reached and you run enough stations, **Voyage to ⟨country⟩** links a port abroad by a long sea route. Countries further out are wealthier: fares and local upgrade prices are 1.6×, 2.2×, 2.8× and so on.
- **Late-game progression**: each foreign country adds levels to the classic upgrades. It also unlocks new ones (Metro Interchange, Skyline Concourse, Airport Link, Pressurised Cars, Sleeper Suites, International Alliance, Continental Express, Global Brand, Vacuum Tube Trunk), two new landmarks (Grand Terminus, World Exhibition Hall), three new research eras (Across borders → One World Railway) and country achievements. Prices climb steeply.
- **Zoom right down to the rails**: the map streams detail tiles as you zoom in, from 1.5 km per pixel down to 3 metres per pixel. You see fields and hedgerows, single tree crowns, rivers at their real width, and every city as a real town: an old town inside a tree-lined ring boulevard, avenues with rows of trees and centre lines, pavements and kerbs, terraced houses with two-slope roofs, ridges, chimneys and dormers casting moonlit shadows, courtyards and gardens, parks with ponds, paved squares with statues, a church on its own plaza, a station square with a fountain, and detached houses in gardens at the edge of town. Each country builds differently: radial old towns with slate roofs at home and in the north, a dense terracotta grid in the south, a green-tiled chessboard plan in the east, flat-roofed blocks in modern countries, and rings of canals with bridges in canal country (bigger cities spread further). Up close, the inked lines become real track with ballast, sleepers and steel rails, on the exact path the trains follow.
- **288 station types**: 12 architectures (halt, timber depot, brick station, iron shed, Gothic hall, glass arcade, clock tower, rotunda, harbour station, mountain chalet, arcade, concrete concourse) built in six national manners (steep northern slate with finials, southern hipped roofs, eastern up-turned tiers with lanterns, modern slabs with light strips, canal-house stepped gables, and home gables with chimneys), in four grades that are rebuilt grander as the city grows. Behind them a distant city skyline grows with the city's level, built in its country's style.
- **455 train classes**: every country's railway builds its own engines and coaches across five generations (steam with tenders or tanks and real wheel arrangements, diesel hood and cab units and railcars, electric box-cabs, articulated sets and multiple units, streamliners, maglevs), each with its own name, livery and specifications. About one train in five is a heritage class from an earlier generation. The station view draws the actual class of each train; the map tints it in its livery.
- **The logbook**: every train class and station type you have seen is recorded, country by country, with silhouettes for the ones still to find. Every ten entries raise fares by 1%.
- **Story: "The Long Dusk"**: 14 chapters told as painted, animated scenes (parallax layers, flickering lamps, drifting smoke, snow, embers and birds, a typewriter narration). The prologue plays on first launch and later chapters arrive as the railway grows. Scenes can be skipped, re-read from the **Journal**, or filed silently (Settings). The Journal also introduces the people of the line.
- **National works**: every country has its own seven works (five from its culture, one from its landscape and a wonder), priced against that country's opening price. They stay hidden until you open the country.
- **Living stations**: travellers walk with planted feet (eight-frame gait, swinging arms, coats, dresses, capes, hats, suitcases, umbrellas, children), stand and fidget, step down from arriving trains and walk to the exits, and board at the doors. Station clocks keep game time, smoke curls from the town's chimneys, flocks cross the sky by day, moths circle the lamps on warm nights and clouds drift past.
- **Living map**: boats with wakes sail along the coasts (lanterns lit at night), and lighthouses by your coastal stations sweep the water after dark.
- **Settings**: text size (Normal, Large, Larger, applied live everywhere), story scenes on or off, earnings labels, reduce motion, battery saver, haptics on big moments, keep screen awake, frame rate, and a **photo mode** that hides the interface.
- **Audio is synthesised on the device**: 12 sound effects plus endless generative music and ambience.

## Requirements

- Unity **6000.0.40f1** (any 6000.0 LTS patch should work) with iOS Build Support.
- Packages (already in `Packages/manifest.json`): URP 17, Input System 1.11, uGUI 2.0 (includes TextMeshPro), Newtonsoft JSON, 2D Sprite.
- For local iOS builds: a Mac with Xcode 16 and an Apple ID to sign.

## Manual steps in Unity

The project contains no scenes, prefabs or generated settings. Everything is set up by the editor script `Assets/TransitEmpire/Scripts/Editor/ProjectSetup.cs`:

1. Open the project. Setup runs once automatically; you can run it again any time with **Transit Empire > Setup Project**. It reports what it did in the Console.
2. If Unity asks to restart after **Active Input Handling** is set to *Both*, accept.
3. If the Console says the TextMeshPro essentials were not found, use **Window > TextMeshPro > Import TMP Essential Resources** and run Setup Project again (this adds the TMP shaders to *Always Included Shaders*).
4. If URP setup fails, the game still renders correctly on the built-in pipeline: all world rendering uses the bundled unlit shader `TransitEmpire/Sprite`.
5. Press Play in `Assets/TransitEmpire/Scenes/Main.unity`, or in any scene, because the game boots itself.

Useful menu items: **Delete Save Data**, **Give €100k (Play Mode)**, **Build iOS Xcode Project** and **Build Windows**.

## Building

- **iOS (signed, local):** `Transit Empire > Build iOS Xcode Project` → open `Builds/iOS/Unity-iPhone.xcodeproj` → *Signing & Capabilities* → choose your team → run on a device. The bundle id is `com.transitempire.game`; change it in Player Settings if it is taken.
- **Windows:** `Transit Empire > Build Windows` → `Builds/Windows/TransitEmpire.exe`.

## Unsigned IPA via GitHub Actions

`.github/workflows/ios-unsigned-ipa.yml` runs on every push to `main` that touches the Unity project, and manually through *Actions > iOS unsigned IPA > Run workflow*:

1. **verify** (Ubuntu): runs `Tools/Verify/verify.sh`. This step needs no licence.
2. **unity-ios** (Ubuntu, [GameCI](https://game.ci)): Unity exports the Xcode project through `ProjectSetup.BuildIosBatch`.
3. **ipa** (macOS): `xcodebuild` with `CODE_SIGNING_ALLOWED=NO`, then `Payload/*.app` is zipped into **`TransitEmpire-unsigned.ipa`**. It is uploaded as the artifact `TransitEmpire-unsigned-ipa`.

Add these **repository secrets** under *Settings > Secrets and variables > Actions*:

| Secret | Value |
| --- | --- |
| `UNITY_EMAIL` | The e-mail address of your Unity account |
| `UNITY_PASSWORD` | Your Unity account password |
| `UNITY_LICENSE` | The full contents of your `Unity_lic.ulf` file |

To get `Unity_lic.ulf`, activate a licence (Personal is fine) in Unity Hub on your own computer, then copy the file:

- Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
- macOS: `/Library/Application Support/Unity/Unity_lic.ulf`
- Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`

Without these secrets, the *verify* job still runs and passes, and the Unity job stops early with a clear error. The IPA is **unsigned**: it cannot be installed as-is. Re-sign it with a sideloading tool (for example AltStore or Sideloadly) or with your own certificate.

## Project layout

```
Assets/TransitEmpire/
  Resources/Data/      balance.json, themes.json, events.json, upgrades.json, research.json, story.json,
                       country_works.json, decisions.json, achievements.json, city_names.txt   ← tune the game here
  Resources/Fonts/     Barlow (SIL OFL)
  Resources/Shaders/   TransitEmpireSprite (unlit, pipeline-agnostic), TransitEmpireMist (fog)
  Scripts/Simulation/  engine-free game rules (no UnityEngine references)
  Scripts/Procedural/  engine-free procedural art and audio
  Scripts/Game/        Unity presentation: boot, camera, map, station view, UI, audio, input
  Scripts/Editor/      project setup and build menu
Tools/Verify/          headless tests and Unity type-check harness (outside Assets, ignored by Unity)
Docs/                  architecture, art direction, previews
```

More detail: [Docs/ARCHITECTURE.md](Docs/ARCHITECTURE.md) and [Docs/ART_DIRECTION.md](Docs/ART_DIRECTION.md).

## Headless verification

```bash
./Tools/Verify/verify.sh
```

This needs the .NET 8 SDK. It compiles the engine-free assemblies with warnings treated as errors and runs the test suite (determinism, save round-trips, balance, performance, art and audio sanity). It then type-checks the whole Unity layer twice, with and without `ENABLE_INPUT_SYSTEM`, plus the editor tooling. The type-check uses public Unity reference assemblies and signature stubs for TextMeshPro, uGUI, the Input System and URP, so it proves the code compiles against those APIs, not that it behaves correctly.

Previews and the balance report:

```bash
dotnet run --project Tools/Verify/Tests -c Release -- previews
```

A single group of previews: `previews cutscenes`, `previews trains`, `previews stations`, `previews figures` or `previews tiles` (towns up close in every national style).

```bash
dotnet run --project Tools/Verify/Tests -c Release -- balance
```

## Replacing the procedural art

Every sprite requested through `SpriteFactory.Get(key, …)` first looks for `Resources/ArtOverrides/<key>.png`. Drop in a hand-painted texture with the same key to replace the generated one, with no code changes. Useful keys:

- `icon_<glyph>` (for example `icon_coin`, `icon_explore`)
- `map_station_<glyph>_<hex>`, `map_locomotive`, `map_carriage`, `map_train_dot`
- `map_backdrop`, `map_grain`, `map_cloud_0` to `map_cloud_3`
- `fx_glow`, `fx_vignette`, `fx_mote`
- `ui_rounded`, `ui_outline`, `ui_pill`, `ui_shadow` (sliced; keep the same proportions)

The terrain and the station dioramas are painted per world and per city, so they don't go through overrides. To replace them, change `TerrainRenderer` and `DioramaRenderer`, or add layered art for each theme.

## Credits

- Code, procedural art, music and sound: this project.
- [Barlow](https://github.com/jpt/barlow) typeface by Jeremy Tribby, SIL Open Font License 1.1 (`Assets/TransitEmpire/Resources/Fonts/OFL.txt`).
