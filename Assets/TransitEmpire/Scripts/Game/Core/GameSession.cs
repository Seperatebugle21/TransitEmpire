using System;
using System.Threading.Tasks;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Owns the running <see cref="GameSimulation"/>: ticks it every frame, autosaves, saves when
    /// the app is backgrounded (the reliable moment on iOS) and applies frame-rate settings.
    /// </summary>
    public sealed class GameSession : MonoBehaviour
    {
        private const float AutosaveInterval = 30f;

        public GameSimulation Simulation { get; private set; }
        public OfflineReport Offline { get; private set; }
        public bool Paused { get; set; }

        private float _autosaveTimer;
        // Background bookkeeping: when the app went away, and how much it still simulated since
        // (a desktop player may keep running unfocused). Only the gap that was NOT simulated is paid.
        private DateTime? _awaySinceUtc;
        private double _simulatedWhileAway;

        // Atlas streaming: countries that came into view are generated on a worker thread and
        // attached here, on the main thread, in id order.
        private Task<WorldMap[]> _atlasTask;
        private GameSimulation _atlasFor;
        private int _atlasFrom;

        public event Action<GameSimulation> Started;

        public void Begin(GameSimulation simulation, OfflineReport offline)
        {
            Simulation = simulation;
            simulation.ExtendWorldSynchronously = false;
            Offline = offline;
            ApplyFrameRate();
            Started?.Invoke(simulation);
        }

        public void ApplyFrameRate()
        {
            bool saver = Game.Settings != null && Game.Settings.batterySaver;
            Application.targetFrameRate = saver ? 30 : 60;
            QualitySettings.vSyncCount = 0;
        }

        private void Update()
        {
            if (Simulation == null || Paused) return;
            // Clamp long frames (e.g. after a hitch) so the simulation never jumps wildly.
            float dt = Mathf.Min(Time.deltaTime, 0.25f);
            Simulation.Tick(dt);
            if (_awaySinceUtc.HasValue) _simulatedWhileAway += dt;
            StreamAtlas();

            _autosaveTimer += Time.unscaledDeltaTime;
            if (_autosaveTimer >= AutosaveInterval)
            {
                _autosaveTimer = 0f;
                SaveNow();
            }
        }

        /// <summary>Generates countries that should be visible but are not yet (after a new country opened).</summary>
        private void StreamAtlas()
        {
            if (_atlasTask != null)
            {
                if (!_atlasTask.IsCompleted) return;
                Task<WorldMap[]> task = _atlasTask;
                _atlasTask = null;
                if (task.Exception != null) { Debug.LogException(task.Exception); return; }
                // Ignore results for a world that was replaced meanwhile.
                if (_atlasFor == Simulation && Simulation != null) Simulation.AttachGeneratedRegions(_atlasFrom, task.Result);
                return;
            }
            if (Simulation == null || !Simulation.WorldBehind) return;
            WorldMap world = Simulation.World;
            int from = world.GeneratedRegions, to = Simulation.WorldRequiredThrough;
            _atlasFor = Simulation;
            _atlasFrom = from;
            _atlasTask = Task.Run(() => AtlasGenerator.GenerateData(world, from, to));
        }

        /// <summary>Detaches the simulation so nothing is ticked or saved any more (New World).</summary>
        public void Stop()
        {
            Simulation = null;
            enabled = false;
        }

        public void SaveNow()
        {
            if (Simulation != null) SaveSystem.Save(Simulation);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) GoingAway();
            else CameBack();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) GoingAway();
            else CameBack();
        }

        private void OnApplicationQuit() => SaveNow();

        /// <summary>The app is being backgrounded (home screen, app switcher, another window).</summary>
        private void GoingAway()
        {
            if (!_awaySinceUtc.HasValue)
            {
                _awaySinceUtc = DateTime.UtcNow;
                _simulatedWhileAway = 0;
            }
            SaveNow();
        }

        /// <summary>
        /// Back from the background without a restart: pays the time the trains were not simulated,
        /// exactly as a cold start would, then saves so the same stretch can never be paid twice.
        /// </summary>
        private void CameBack()
        {
            if (!_awaySinceUtc.HasValue) return;
            double gap = (DateTime.UtcNow - _awaySinceUtc.Value).TotalSeconds - _simulatedWhileAway;
            _awaySinceUtc = null;
            _simulatedWhileAway = 0;
            if (Simulation == null) return;
            OfflineReport report = Simulation.GrantOfflineEarnings(gap);
            if (report.Earnings <= 0) return;
            SaveNow();
            if (Game.Ui != null) OfflinePopup.Show(report.Earnings, report.Seconds);
        }
    }
}
