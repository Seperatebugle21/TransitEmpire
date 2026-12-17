using System.Collections.Generic;
using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    public enum ViewMode { Station, Map }

    /// <summary>
    /// Orchestrates the two views and every transition between them, routes input to whichever
    /// is active, and turns simulation events into presentation (toasts, popups, floating income).
    /// The world starts in the station view; the map unfolds once a second city exists.
    /// </summary>
    public sealed class ViewDirector : MonoBehaviour
    {
        public ViewMode Mode { get; private set; } = ViewMode.Station;
        public int FocusStation { get; private set; } = -1;
        public bool Transitioning { get; private set; }

        public bool MapUnlocked => Game.Sim.Network.Stations.Count >= 2;
        public bool CanAct => !Transitioning;
        public bool MapInteractive => Mode == ViewMode.Map && !Transitioning;

        private readonly Dictionary<int, float> _lastFloat = new Dictionary<int, float>();
        private int _stationInScene = -1;

        public void Begin()
        {
            GameSimulation sim = Game.Sim;
            InputRouter input = Game.Input;
            input.Tapped += OnTapped;
            input.Dragged += OnDragged;
            input.DragReleased += OnDragReleased;
            input.BackPressed += OnBack;
            Game.Camera.Bind(input);
            Game.Map.StationTapped += OnStationTapped;
            Game.Map.EmptyTapped += () => Select(-1);

            sim.TrainArrived += OnTrainArrived;
            sim.Events.Started += OnEventStarted;
            sim.UpgradePurchased += OnUpgradePurchased;
            sim.CityLevelUp += OnCityLevelUp;
            sim.ContractCompleted += OnContractCompleted;
            sim.AchievementUnlocked += OnAchievement;
            sim.ResearchCompleted += OnResearchCompleted;
            sim.LineBuilt += OnLineBuilt;
            sim.DecisionPosed += OnDecisionPosed;

            if (MapUnlocked)
            {
                Mode = ViewMode.Map;
                Game.Map.Show(true);
                Game.Map.FrameNetwork(false);
                SetMapInput(true);
            }
            else
            {
                Mode = ViewMode.Station;
                FocusStation = 0;
                Game.Map.Show(false);
                Game.Camera.SetView(Game.Map.StationPosition(0), 120f);
                ShowScene(0, true);
                SetMapInput(false);
            }
            Game.Ui.Hud.SetVisible(true);
        }

        private void SetMapInput(bool enabled)
        {
            Game.Camera.SetInputEnabled(enabled);
            Game.Input.MapInputEnabled = !Game.Ui.HasModal;
        }

        // ------------------------------------------------------------------ input

        private void OnTapped(Vector2 screen)
        {
            if (Transitioning || Game.Ui.HasModal) return;
            if (Mode == ViewMode.Map) Game.Map.HandleTap(screen);
        }

        private void OnDragged(Vector2 delta)
        {
            if (Mode == ViewMode.Station && !Transitioning) Game.StationScene.Pan(delta.x);
        }

        private void OnDragReleased(Vector2 velocity)
        {
            if (Mode == ViewMode.Station && !Transitioning) Game.StationScene.Release(velocity.x);
        }

        private void OnBack()
        {
            if (Game.Ui.Back()) return;
            if (Transitioning) return;
            if (Mode == ViewMode.Station && MapUnlocked) ShowMap();
            else if (Mode == ViewMode.Map && FocusStation >= 0) Select(-1);
        }

        private void OnStationTapped(int id)
        {
            if (id == FocusStation)
            {
                EnterStation(id);
                return;
            }
            Select(id);
        }

        private void Select(int id)
        {
            FocusStation = id;
            Game.Map.Select(id);
            if (id >= 0) Game.Audio?.Play("tap", 0.7f);
        }

        // ------------------------------------------------------------------ transitions

        public void ToggleView()
        {
            if (Transitioning) return;
            if (Mode == ViewMode.Map) EnterStation(FocusStation >= 0 ? FocusStation : Mathf.Max(0, _stationInScene));
            else if (MapUnlocked) ShowMap();
        }

        /// <summary>Dives from the map into a station: the camera zooms into the city as the scene fades up.</summary>
        public void EnterStation(int id)
        {
            if (Transitioning || id < 0) return;
            Game.Ui.CloseAll();
            if (Mode == ViewMode.Station)
            {
                FocusStation = id;
                ShowScene(id, true);
                return;
            }
            Transitioning = true;
            SetMapInput(false);
            FocusStation = id;
            Game.Map.Select(id);
            Game.Audio?.Play("open");
            Game.Camera.FocusOn(Game.Map.StationPosition(id), Mathf.Max(Game.Camera.MinSize, 30f), 0.75f, Ease.InCubic);
            Tweens.To(0f, 1f, 0.01f, _ => { }, Ease.Linear, () =>
            {
                ShowScene(id, true);
                Mode = ViewMode.Station;
            }, 0.35f);
            Tweens.To(0f, 1f, 0.01f, _ => { }, Ease.Linear, () =>
            {
                Game.Map.Show(false);
                Transitioning = false;
            }, 0.85f);
        }

        /// <summary>Rises out of the station back to the map.</summary>
        public void ShowMap(System.Action done = null)
        {
            if (!MapUnlocked) { done?.Invoke(); return; }
            Game.Ui.CloseAll();
            if (Mode == ViewMode.Map) { done?.Invoke(); return; }
            Transitioning = true;
            int from = Mathf.Max(0, FocusStation);
            Game.Map.Show(true);
            Game.Map.Select(from);
            Game.Camera.SetView(Game.Map.StationPosition(from), Mathf.Max(Game.Camera.MinSize, 30f));
            ShowScene(from, false);
            Mode = ViewMode.Map;
            Game.Audio?.Play("close");
            Game.Audio?.SetCrowd(0f);
            Game.Camera.FocusOn(Game.Map.StationPosition(from), 260f, 0.85f, Ease.OutCubic, () =>
            {
                Transitioning = false;
                SetMapInput(true);
                done?.Invoke();
            });
        }

        private void ShowScene(int id, bool show)
        {
            if (show) _stationInScene = id;
            Game.StationScene.Show(id, show);
        }

        // ------------------------------------------------------------------ commands

        public void Explore()
        {
            if (Transitioning) return;
            GameSimulation sim = Game.Sim;
            ExploreBlocker blocker = sim.CanExplore();
            if (blocker != ExploreBlocker.None) return;
            if (!sim.TryExplore(out DiscoveryResult result)) return;
            PlayDiscovery(result);
        }

        public void OpenContinent()
        {
            if (Transitioning) return;
            GameSimulation sim = Game.Sim;
            int next = sim.NextContinent;
            DiscoveryResult result;
            if (next >= 0)
            {
                if (!sim.TryOpenContinent(next, out result)) return;
            }
            else
            {
                int region = sim.NextRegion;
                if (region <= 0 || !sim.TryOpenRegion(region, out result)) return;
                Game.Ui.Toasts.Show("globe", "A new country: " + sim.World.Regions[region].Name,
                    "The mist lifts over new land. Prices and fares here are " + sim.World.Regions[region].Wealth.ToString("0.#") + "× higher.", UiTheme.Accent, 7f);
            }
            PlayDiscovery(result);
        }

        private void PlayDiscovery(DiscoveryResult result)
        {
            Game.Session.SaveNow();
            Game.Audio?.Duck(0.6f, 3f);
            Game.Ui.CloseAll();
            bool firstReveal = Game.Sim.Network.Stations.Count == 2;
            if (firstReveal) Game.Ui.Toasts.Show("map", "The map unfolds", "Your railway now spans more than one city. Tap the map button to see it.", UiTheme.Accent, 6f);

            // Always tell the story on the map.
            Game.Map.PrepareDiscovery(result);
            ShowMap(() =>
            {
                Transitioning = true;
                SetMapInput(false);
                Game.Map.PlayDiscovery(result, () =>
                {
                    Transitioning = false;
                    SetMapInput(true);
                    FocusStation = result.StationId;
                    Game.Map.Select(result.StationId);
                    DiscoveryPopup.Show(result, () => EnterStation(result.StationId));
                });
            });
        }

        // ------------------------------------------------------------------ simulation events

        private void OnTrainArrived(TrainArrival arrival)
        {
            double total = arrival.Revenue + arrival.FreightRevenue;
            if (total <= 0 || Mode != ViewMode.Map || Transitioning) return;
            if (Game.Camera.ZoomT > 0.55f) return;
            float now = Time.unscaledTime;
            if (_lastFloat.TryGetValue(arrival.StationId, out float last) && now - last < 0.8f) return;
            _lastFloat[arrival.StationId] = now;
            Vector3 p = Game.Map.StationPosition(arrival.StationId);
            if (!Game.Camera.VisibleRect().Contains(p)) return;
            bool vip = arrival.VipDelivered > 0;
            Game.Ui.Floating.SpawnWorld(p, "+" + NumberFormat.MoneyShort(total), vip ? UiTheme.Accent : UiTheme.Moonlight, vip);
        }

        private void OnCityLevelUp(Station s, int level)
        {
            Game.Ui.Toasts.Show("upgrade", $"{s.Name} reached level {level}", "More travellers, a bigger concourse and better fares.", UiTheme.Accent);
            Game.Audio?.Play("vip", 0.7f);
        }

        private void OnContractCompleted(Contract c)
        {
            Game.Ui.Toasts.Show(ContractSystem.Icon(c), "Contract complete",
                $"{ContractSystem.Describe(Game.Sim, c)}  ·  +{NumberFormat.MoneyShort(c.Reward)}", UiTheme.Positive);
            Game.Audio?.Play("purchase", 0.8f);
        }

        private void OnAchievement(AchievementDefinition a)
        {
            string reward = a.reward > 0 ? $"  ·  +{NumberFormat.MoneyShort(a.reward)}" : "";
            Game.Ui.Toasts.Show(a.icon, "Achievement: " + a.name, a.description + reward, UiTheme.Accent, 5.5f);
            Game.Audio?.Play("discover", 0.6f);
        }

        private void OnResearchCompleted(ResearchDefinition r)
        {
            string body = !string.IsNullOrEmpty(r.trainModel) ? $"Your fleet is now the {r.trainModel}." : ResearchPanel.Effects(r);
            Game.Ui.Toasts.Show(r.icon, "Research complete: " + r.name, body, UiTheme.Moonlight, 5f);
            if (!string.IsNullOrEmpty(r.trainModel)) Game.StationScene?.Reload();
            Game.Audio?.Play("event", 0.6f);
        }

        private void OnDecisionPosed(PendingDecision d)
        {
            // Open straight away when nothing else is happening; otherwise the HUD chip waits.
            bool tutorial = Game.Ui.Tutorial != null && Game.Ui.Tutorial.Active;
            if (!Transitioning && !Game.Ui.HasPopup && !Game.Ui.HasModal && !tutorial) DecisionPopup.Show();
            else Game.Audio?.Play("event", 0.5f);
        }

        private void OnLineBuilt(Route route)
        {
            GameSimulation sim = Game.Sim;
            string a = sim.Network.Stations[route.A].Name, b = sim.Network.Stations[route.B].Name;
            Game.Ui.Toasts.Show("signal", "New line opened", $"{a} – {b}  ·  {NumberFormat.Distance(route.Length)}", UiTheme.Accent);
            Game.Audio?.Play("horn", 0.7f);
            Game.StationScene?.Reload();
        }

        private void OnEventStarted(ActiveEvent e)
        {
            string where = e.StationId >= 0 && e.StationId < Game.Sim.Network.Stations.Count ? Game.Sim.Network.Stations[e.StationId].Name + " · " : "";
            Game.Ui.Toasts.Show(e.Definition.icon, e.Definition.name, where + e.Definition.description, Conversions.Hex(e.Definition.color));
            Game.Audio?.Play(e.Definition.negative ? "event_bad" : "event");
        }

        private void OnUpgradePurchased(string id, int stationId)
        {
            UpgradeDefinition def = Game.Sim.Data.Upgrade(id);
            if (def == null) return;
            bool reshapes = def.effects.Exists(fx => fx.stat == Stats.Platforms || fx.stat == Stats.TrainCapacity);
            if (reshapes && Mode == ViewMode.Station && (stationId < 0 || stationId == _stationInScene)) Game.StationScene.Reload();
        }

        private void Update()
        {
            if (Mode == ViewMode.Station && _stationInScene >= 0 && Game.Sim != null)
            {
                Station s = Game.Sim.Network.Stations[_stationInScene];
                int cap = Game.Sim.Passengers.WaitingCapacity(s);
                Game.Audio?.SetCrowd(cap > 0 ? Mathf.Clamp01(s.Waiting / (float)cap * 1.4f) : 0f);
            }
        }
    }
}
