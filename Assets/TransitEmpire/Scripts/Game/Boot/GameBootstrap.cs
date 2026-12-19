using System;
using System.Collections;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Entry point. Boots automatically after the first scene loads (no scene wiring needed),
    /// builds every system in order behind the loading screen, then hands over to the
    /// <see cref="ViewDirector"/>. Also implements "New World" by tearing everything down and
    /// booting again.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        private static GameBootstrap _instance;
        private SpriteFactory _sprites;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBoot()
        {
            if (_instance != null || FindAnyObjectByType<GameBootstrap>() != null) return;
            Create();
        }

        private static void Create()
        {
            var go = new GameObject("Transit Empire");
            _instance = go.AddComponent<GameBootstrap>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            Application.runInBackground = false;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;

            Game.Settings = SaveSystem.LoadSettings();
            Tweens.ReduceMotion = Game.Settings.reduceMotion;
            TextScale.Set(TextScale.StepValue(Game.Settings.textSize));
            Screen.sleepTimeout = Game.Settings.keepAwake ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            Tweens.Ensure(gameObject);
            _sprites = new SpriteFactory();
            Game.Sprites = _sprites;
            UiTheme.Initialize();

            SetupCamera();
            Game.Input = gameObject.AddComponent<InputRouter>();

            UiRoot ui = new GameObject("UI").AddComponent<UiRoot>();
            ui.transform.SetParent(transform, false);
            Game.Ui = ui;
            ui.CreateShell();
            ui.Loading.Show();
        }

        private void Start() => StartCoroutine(Boot());

        private void SetupCamera()
        {
            foreach (Camera existing in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                if (existing.transform.IsChildOf(transform)) continue;
                // The game renders with its own camera; a default scene camera would draw twice.
                existing.gameObject.SetActive(false);
            }
            var camGo = new GameObject("Map Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(transform, false);
            camGo.transform.position = new Vector3(0f, 0f, -100f);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Abyss.ToColor();
            cam.orthographic = true;
            cam.orthographicSize = 300f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            camGo.AddComponent<AudioListener>();
            Game.Camera = camGo.AddComponent<CameraController>();
        }

        private IEnumerator Boot()
        {
            UiRoot ui = Game.Ui;
            ui.Loading.SetProgress(0.02f, "Reading the timetables");
            yield return null;

            // 1. Data and simulation. Building the atlas takes a moment, so it runs on a worker
            //    thread while the loading screen keeps animating.
            GameData data;
            SaveData save;
            try
            {
                data = LoadData();
                Game.Data = data;
                save = SaveSystem.Load();
            }
            catch (Exception e)
            {
                Fail(e);
                yield break;
            }

            GameSimulation sim = null;
            OfflineReport offline = default;
            bool restoreFailed = false;
            int salt = Environment.TickCount, legacy = Game.Settings.legacyPoints;
            DateTime now = DateTime.UtcNow;
            var build = System.Threading.Tasks.Task.Run(() =>
            {
                if (save != null)
                {
                    try
                    {
                        sim = GameSimulation.Load(data, save, now, out offline, salt);
                    }
                    catch (Exception e)
                    {
                        Debug.LogError($"[TransitEmpire] Save could not be restored, starting a new world: {e}");
                        sim = null;
                        restoreFailed = true;
                    }
                }
                if (sim == null)
                {
                    int seed = (int)(now.Ticks & 0x7FFFFFFF);
                    sim = GameSimulation.NewGame(data, seed, now, salt, legacy);
                }
            });
            float shown = 0.02f;
            while (!build.IsCompleted)
            {
                shown = Mathf.Min(0.09f, shown + Time.unscaledDeltaTime * 0.03f);
                ui.Loading.SetProgress(shown, "Charting the atlas");
                yield return null;
            }
            if (build.Exception != null)
            {
                Fail(build.Exception.InnerException ?? build.Exception);
                yield break;
            }
            // Never let a fresh world silently overwrite progress that failed to load.
            if (restoreFailed) SaveSystem.Quarantine();

            GameSession session = gameObject.AddComponent<GameSession>();
            Game.Session = session;
            session.Paused = true;
            session.Begin(sim, offline);
            ui.Loading.SetProgress(0.1f, "Surveying the continents");
            yield return null;

            // 2. World map (terrain painting runs on a worker thread).
            WorldMapView map = new GameObject("World Map View").AddComponent<WorldMapView>();
            map.transform.SetParent(transform, false);
            Game.Map = map;
            map.Initialize(sim, _sprites, Game.Camera);
            yield return map.Build(p => ui.Loading.SetProgress(0.1f + p * 0.65f, p < 0.75f ? "Painting the land" : "Gathering the mist"));

            // 3. Audio.
            ui.Loading.SetProgress(0.8f, "Tuning the station bells");
            AudioManager audio = new GameObject("Audio").AddComponent<AudioManager>();
            audio.transform.SetParent(transform, false);
            Game.Audio = audio;
            yield return audio.Initialize(Game.Settings, sim.Seed);

            // 4. Station scene, UI and view director.
            ui.Loading.SetProgress(0.92f, "Lighting the lanterns");
            try
            {
                StationSceneView scene = new GameObject("Station Scene View").AddComponent<StationSceneView>();
                scene.transform.SetParent(transform, false);
                Game.StationScene = scene;
                scene.Initialize(sim, _sprites, ui.SceneRoot);
                ui.CreateGameUi();
                ui.Hud.SettingsPanel.NewWorldRequested += NewWorld;
                ui.Hud.GoalsPanel.FoundRailwayRequested += FoundRailway;

                ViewDirector views = gameObject.AddComponent<ViewDirector>();
                Game.Views = views;
                views.Begin();
            }
            catch (Exception e)
            {
                Fail(e);
                yield break;
            }
            yield return null;

            session.Paused = false;
            ui.Loading.SetProgress(1f, "All aboard");
            ui.Loading.Hide();
            // The story starts once the loading screen is gone (the prologue plays before the tutorial).
            gameObject.AddComponent<StoryDirector>();

            if (offline.Earnings > 0) OfflinePopup.Show(offline.Earnings, offline.Seconds);
        }

        /// <summary>Shows a boot failure on the loading screen (with the cause) instead of hanging.</summary>
        private static void Fail(Exception e)
        {
            Debug.LogException(e);
            string where = e.StackTrace != null ? e.StackTrace.Split('\n')[0].Trim() : "";
            Game.Ui.Loading.ShowError($"Something went wrong while loading.\n{e.GetType().Name}: {e.Message}\n{where}");
        }

        private static GameData LoadData()
        {
            string Text(string name)
            {
                TextAsset asset = Resources.Load<TextAsset>("Data/" + name);
                if (asset == null) throw new InvalidOperationException($"Missing Resources/Data/{name}");
                return asset.text;
            }
            return GameData.FromText(Text("balance"), Text("themes"), Text("events"), Text("upgrades"), Text("city_names"),
                Text("research"), Text("achievements"), Text("decisions"), Text("country_works"), Text("story"));
        }

        /// <summary>Prestige: bank the legacy points, then start a new world that inherits them.</summary>
        public void FoundRailway()
        {
            GameSimulation sim = Game.Sim;
            if (sim == null) return;
            int gain = sim.PendingLegacyPoints;
            if (gain <= 0) return;
            SettingsData settings = Game.Settings;
            settings.legacyPoints = Math.Max(settings.legacyPoints, sim.Legacy.Points) + gain;
            settings.railwaysFounded++;
            SaveSystem.SaveSettings(settings);
            NewWorld();
        }

        /// <summary>Discards the current world and boots a fresh one.</summary>
        public void NewWorld()
        {
            SaveSystem.Delete();
            Game.Session.Stop();
            _sprites.ReleaseAll();
            Game.Data = null;
            Game.Session = null;
            Game.Camera = null;
            Game.Map = null;
            Game.StationScene = null;
            Game.Views = null;
            Game.Ui = null;
            Game.Audio = null;
            Game.Input = null;
            _instance = null;
            Destroy(gameObject);
            Create();
        }
    }
}
