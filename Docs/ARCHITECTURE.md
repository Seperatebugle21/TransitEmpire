# Architecture

## Assemblies

| Assembly | Engine | Purpose |
| --- | --- | --- |
| `TransitEmpire.Simulation` | none (`noEngineReferences`) | All game rules: world generation, cities, network, passengers, trains, economy, events, upgrades, saves. Deterministic and fully testable outside Unity. |
| `TransitEmpire.Procedural` | none | Pure C# painter (SDF shapes, blur, gradients), terrain, fog, sprites, glyphs, station dioramas, and synthesised SFX and music. Produces `Image` and `float[]` buffers. |
| `TransitEmpire.Game` | Unity | Presentation only. Mirrors the simulation, turns buffers into textures and clips, handles input and UI. |
| `TransitEmpire.Editor` | Unity Editor | Project setup and the build menu. |

The Game layer never changes simulation state directly. It calls commands on the `GameSimulation` facade (`TryExplore`, `TryOpenContinent`, `TryPurchaseUpgrade`) and listens to its C# events (`CityDiscovered`, `TrainArrived`, `UpgradePurchased`, `MoneyChanged`, and `Events.Started`/`Ended`).

## Runtime flow

```
GameBootstrap (auto-boot, RuntimeInitializeOnLoadMethod)
 ├─ SpriteFactory, UiTheme (runtime TMP font assets), InputRouter, Map Camera
 ├─ UiRoot.CreateShell → LoadingScreen
 └─ Boot coroutine
     1. GameData from Resources/Data, save → GameSimulation.Load (or NewGame with a fresh seed)
     2. GameSession (ticks the sim, autosave every 30 s, save on pause/background)
     3. WorldMapView.Build (terrain painted on a worker thread, fog, layers)
     4. AudioManager (SFX rendered on a worker thread, streaming music and ambience)
     5. StationSceneView, HUD and panels, ViewDirector.Begin
```

`Game` is a small static registry (`Game.Sim`, `Game.Map`, `Game.Ui` …), so references stay explicit without a DI framework.

## Views

- **ViewDirector** owns the mode (`Station` or `Map`), every transition and input routing. With one station only the station view exists. From the second city the map unlocks, and every discovery is told on the map (camera move → line inks in → medallion pops → mist lifts → city card).
- **WorldMapView** composes `RouteLayer`, `StationLayer`, `TrainLayer`, `FogLayer` and `AtmosphereLayer`. World units are kilometres (1 unit = 1 km, world 6400 × 4000). Markers, labels and line widths are scaled from the camera so they keep a constant size on screen. Labels are decluttered greedily by population every 0.12 s. Trains switch between dots and locomotive-plus-carriages by zoom level, and everything is culled to the camera rectangle.
- **StationSceneView** renders a city's six diorama layers as RawImages in a screen-space canvas. They get parallax panning, a drifting mist band and day/night tinting. Trains are placed from the simulation state: approaching within 4.5 km, dwelling at the platform, or departing within 4.5 km. Travellers follow the station's waiting count and walk to the doors when a train arrives.

## Simulation notes

- PCG32 RNG. Discovery randomness is seeded by `Hash(seed, discoveryIndex)`, so the same seed always grows the same world in the same order.
- Passengers travel in `PassengerGroup` structs queued per outgoing route at each station. Next hops come from all-pairs Dijkstra, recomputed only when the network changes. Destinations use a gravity model (population ÷ distance^k).
- Trains accelerate, cruise and brake to stop exactly at the platform. They reserve a platform before entering and hold at the signal when every platform is busy. Dwell time grows with the number of passengers handled.
- Fares are distance-based and scaled by passenger type, origin theme, overseas trips, upgrades and events. They are paid only when the passenger reaches their destination.
- Weather (`WeatherModel`) is sampled, not simulated: noise fronts drift east at about 38 km per game hour. Climate decides rain or snow, and fog pools at dawn in humid places. The map samples it at the camera centre and the station view at the station.
- The simulation ticks in fixed 0.1 s substeps. A 251-station, 750-train network costs about 0.04–0.12 ms per frame on a desktop CPU.

## Progression

All progression lives in `Simulation/Progression` and is engine-free:

- `CityLevels` derives a level from each station's saved traffic (no extra storage).
- `ResearchSystem` reads `research.json`. Points come from network size and deliveries. One project runs at a time, and the office moves on to the cheapest available node when one finishes.
- `ContractSystem` keeps three contracts, scaled to the network at the time they are posted.
- `AchievementSystem` checks `achievements.json` metrics once a second.
- `LegacyBonus` holds prestige points (kept in `SettingsData` so they survive a new world, and copied into the save).

- `DecisionSystem` reads `decisions.json`. Its timer pauses while a decision is open, unanswered ones lapse, and chosen options add timed effects (an `IModifierSource`) or permanent population.
- Landmarks are station upgrades with `"category": "landmark"` and `maxLevel` 1. `GameSimulation.LandmarkSlots` limits them by city level.
- `GameSimulation` samples income and passengers per minute every 10 s (180 samples are saved) and keeps income totals per source.

Permanent stat changes go through `Modifiers` via `IModifierSource` (research, city levels and legacy), next to upgrades and events. Rewards and grants do not count as income, so they never inflate the offline-earnings rate or fare contracts. Freight is computed per arrival from the leg's theme pair and distance. Shop and hotel income is paid once a second.

## Pace and play

`Simulation/Progression/Momentum.cs` holds what keeps the loop moving between big purchases. All of it is engine-free and tuned in the `momentum` section of `balance.json`.

- **Price ceilings** (`ExplorationSystem.Ceiling`): city, expedition and voyage prices are softened above a number of seconds of *steady income* (`GameSimulation.SteadyIncome`, a 45 s smoothing of `BaseIncome`, which leaves out rush-hour and tourist-wave boosts so calling a boost never raises prices). The formula `cap × (price / cap)^softness` keeps more income meaning a shorter wait. The ceiling applies from six stations on, and the list price stays available as `NextCityListPrice`.
- `RushHour`, `OpportunitySystem`, `StationStars` and `CityFinds` are `IModifierSource`s. Finds are rolled from `(seed, site)`, so existing saves get theirs without new data; stars are counted from the station's saved upgrade levels.
- `DailyTimetable` takes the device's local date from the game layer (the simulation never reads the clock).
- The survey office (`GameSimulation.AutoScout`) buys a city at most once a second, only while the presentation allows it (`AutoScoutAllowed` is false during cinematics, modals, story scenes and the tutorial). It raises `AutoScouted`; the map draws the new line in without moving the camera.
- New save fields are all optional, so older saves load with fresh momentum state (tested).

Why these systems: the old loop was "wait for money, explore, repeat", with each city costing 18% more while income grew more slowly, so waits grew to a quarter of an hour. Engagement in idle games comes from short, varied goals and from choices that pay off at once. The ceilings keep the next goal minutes away. Rush hour and the tourist wave are active choices that combine. Opportunities give variable rewards worth checking in for. Stars give each station its own visible goal, and finds make every discovery a small draw. The survey office takes the repetitive tap away once it stops being interesting, and the daily timetable rewards coming back without punishing absence.

The game layer is `Game/UI/MomentumHud.cs`: the rush and Auto buttons beside Explore, the opportunity card with its map beacon, the boost banner and the daily popup.

## Company overview

`Simulation/Progression/StationAdvisor.cs` reads the network for the overview screen (`Game/UI/OverviewScreen.cs`). For each upgrade that could be bought, it raises the level by one for a moment and measures how every affected stat changes, with stars and finds included (so a purchase that earns a star shows its ×1.5). It weighs those changes by how strongly each stat drives income where it applies: fares fully, demand less at a crowded station, room only where travellers are being turned away, fleet stats against the whole railway's income. Shop and hotel takings are computed exactly. The result is an estimated gain per minute and a payback time. Per-station advice takes the quickest payback, with room first at crowded stations. Best buys rank everything in reach, and `UpgradeMany` buys best payback first within a budget, re-estimating after each purchase. One pass builds both reports and best buys, in a few milliseconds for 120 stations (tested).

## App icon

`Procedural/Sprites/AppIconArt.cs` draws the icon at any size: a night engine coming down the line under a pale moon. `previews icon` writes it to `Tools/Verify/out/app_icon.png`, and it is committed as `Assets/TransitEmpire/Art/AppIcon.png`. `ProjectSetup.ConfigureIcon` imports it opaque and uncompressed and fills every iOS and desktop icon slot, so CI builds carry it.

## Atlas (countries)

`AtlasGenerator` builds the world as a grid of region-sized countries (9×5, `balance.json → atlas`; saves made on the earlier 5×3 grid keep their layout through the `legacy*` fields). Countries are generated lazily and in a fixed order (`AtlasGenerator.EnsureThrough`), on a worker thread at boot, so opening the game does not pay for countries nobody has reached. The home country is generated by the unchanged `WorldGenerator.Generate(seed, …)` and keeps world coordinates (0,0)–(6400,4000), site ids `0…n-1` and continent ids `0…4`. Other countries come from derived seeds (`AtlasGenerator.RegionSeed`) in parallel and are stitched into one grid, with their ids appended in unlock order. `WorldMap` has `MinX/MinY` and an integer cell origin. The cell offset is added *after* the fractional part is taken, so sampling inside the home country is bit-identical to the old single world. `AtlasTests` checks elevation, land tests, site positions and route geometry for several seeds, and loads a save with the new field stripped (exactly an old save).

Opened countries are stored in `SaveData.unlockedRegions`; a missing field means home only. `ExplorationSystem` only offers continents of opened countries, and `TryOpenRegion` founds a port on the new country's main continent with an overseas route. `Region.Wealth` scales fares (`ComputeFare`) and station-upgrade prices (`UpgradeSystem.StationPriceScale`). It is exactly 1 at home. Upgrades and research can need foreign countries (`requiresRegions`), and `extraLevelsPerRegion` raises upgrade level caps per country.

The map paints each opened country's base texture (RGB24, on a worker thread) and streams 256 px detail tiles (`TerrainLayer`, levels 0–8, 400 km → 1.6 km tiles, LRU-recycled, nearest first) from `TerrainRenderer.RenderTile` (levels 0–9, down to 3 m per pixel), which shares the colour model with the base. Towns in tiles are painted by `TownPainter`: an analytic street lattice per town (radio-concentric or grid old town inside a ring boulevard, an irregular straight grid beyond), perimeter blocks of lots with two-slope roofs lit from the upper left and shadows cast by distance to the street, plus parks, squares, a church and a station square. The country's `Style` picks palette and plan. Detail fades into block averages above about 20 m per pixel so coarser levels do not alias. The fog covers the atlas plus a margin, opaque over closed countries with a soft 500 km border. The camera centre is limited to the union of opened countries (`CameraController.ConfigureRegions`). `ZoomT` keeps fixed reference sizes (55–2480 km) so existing zoom effects keep their tuning, and `DeepZoomT` drives the new close range (rails, grain and glints fade).

## Story

`Resources/Data/story.json` holds the chapters (trigger, pages with scene names and narration, a small gift) and the cast. `StorySystem` (engine-free) decides which chapter is due from the simulation's state, marks chapters told in the save and lets older saves catch up by filing past chapters without replaying them. `StoryDirector` (Game) waits for a quiet moment (no transition, no open panel, the tutorial finished) and plays the chapter with `CutscenePlayer`, or files it to the Journal when story scenes are switched off. `CutscenePainter` paints the 16 scenes as parallax layers with light, smoke and weather points on a worker thread; the player animates drift, zoom, flickering lights, particles and a typewriter narration.

## Catalogues and the logbook

`TrainCatalog` defines 455 train classes (country × generation × family) with names, liveries and specifications; `GameSimulation.ClassOf(train)` picks a train's class from a hash (about one in five is a heritage class). `StationCatalog` defines 288 station types (culture × architecture × grade); `GameSimulation.StationTypeOf(station)` derives the type from the country, the city's theme and landscape and its level, so no extra state is stored. `TrainArt` and `StationArchitecture` draw them; `FigureArt` draws the travellers' walk and idle sheets. `Logbook` records what the player has seen (saved as two id lists) and is an `IModifierSource` for its fare bonus. `CountryWorks` expands `country_works.json` into seven works per country, invisible until the country opens.

## Living scenes

`StationSceneView` moves travellers by distance walked (one gait cycle per 0.8 body heights) so feet stay planted, sorts them by depth on the platform, and sends them to train doors or the platform ends. `StationAmbience` adds lamp light, steam, sparks, weather, live clock hands on painted faces (`DioramaLayers.Clocks`), chimney smoke (`DioramaLayers.Smoke`), clouds, birds and moths. On the map, `SeaLifeLayer` runs boats that steer away from land in opened countries and lighthouses at the shore by coastal stations.

## Settings

`SettingsData` lives outside the save (it survives a new world). `TextScale` registers every interface text made by `UiFactory` with its designed size and resizes them all live; larger sizes auto-size between the designed and the larger size so text never leaves its box. Photo mode disables the HUD and overlay canvases and leaves one faint button to return; opening any modal brings the interface back.

## Saves

JSON (Newtonsoft) with a `version` field and a migration chain. Saves from a newer version are refused rather than corrupted. Only state is stored: stations, routes, upgrade levels, events, money, statistics and used names. Terrain and route geometry are regenerated from the seed, so a 10-station save is about 4 KB. Writes are atomic (temp file + replace) and keep a backup. Offline earnings are a capped fraction of the recent income rate, paid for the real time away: the save's timestamp is read without time-zone conversion (`DateParseHandling.None`), a reopen within a minute pays nothing, and returning to the app while it was still in memory pays the background gap once (`GameSession` tracks the time away and what the simulation already ran).

## Extending

- **Content**: themes, events, upgrades, passenger types and balance live in `Resources/Data/*.json`, and new entries need no code. An upgrade effect names a stat (`Stats.*`) and a `mult` or `add` mode.
- **Manual train mode**: all train motion is in `TrainSystem.Move`/`Arrive`/`Depart`. A future manual mode can set a target speed or hold flag on `Train` and let `TrainSystem` respect it. The views already render from the simulation state alone.
- **Art**: see the override path in the README and `Docs/ART_DIRECTION.md`.
