using System;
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

        public event Action<GameSimulation> Started;

        public void Begin(GameSimulation simulation, OfflineReport offline)
        {
            Simulation = simulation;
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
            Simulation.Tick(Mathf.Min(Time.deltaTime, 0.25f));

            _autosaveTimer += Time.unscaledDeltaTime;
            if (_autosaveTimer >= AutosaveInterval)
            {
                _autosaveTimer = 0f;
                SaveNow();
            }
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
            if (paused) SaveNow();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) SaveNow();
        }

        private void OnApplicationQuit() => SaveNow();
    }
}
