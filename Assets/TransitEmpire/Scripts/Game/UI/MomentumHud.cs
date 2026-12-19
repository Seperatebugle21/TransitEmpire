using System;
using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// What keeps the railway moving between big purchases: the rush-hour lever and the survey office
    /// beside the Explore button, the opportunity card that slides in when something worth tapping
    /// appears (with a beacon over its station on the map), the boost banner, and the daily timetable.
    /// </summary>
    public sealed class MomentumHud : MonoBehaviour
    {
        private RectTransform _root;

        private UiButton _rush;
        private Image _rushRing, _rushGlow;
        private TextMeshProUGUI _rushLabel;

        private UiButton _auto;
        private TextMeshProUGUI _autoLabel;
        private bool _autoAnnounced;

        private RectTransform _opp;
        private Image _oppRing, _oppIcon, _oppGlow;
        private TextMeshProUGUI _oppTitle, _oppSub;
        private int _oppSerial = -1;
        private bool _oppShown;

        private RectTransform _boost;
        private TextMeshProUGUI _boostText;

        private Transform _marker;
        private SpriteRenderer _markerGlow, _markerIcon;

        private float _dailyCheck = 3f;

        public RectTransform RushRect => (RectTransform)_rush.transform;

        public static Color RarityColor(FindRarity r)
        {
            switch (r)
            {
                case FindRarity.Legendary: return UiTheme.Accent;
                case FindRarity.Rare: return new Color(0.66f, 0.6f, 0.86f);
                case FindRarity.Notable: return UiTheme.Moonlight;
                default: return UiTheme.TextSecondary;
            }
        }

        public void Build(RectTransform root)
        {
            _root = root;
            BuildRush();
            BuildAuto();
            BuildOpportunity();
            BuildBoost();
            // Players who already had the survey office when it arrived hear about it in the introduction.
            _autoAnnounced = Game.Sim.AutoScoutUnlocked;
        }

        // ------------------------------------------------------------------ construction

        private void BuildRush()
        {
            _rush = UiFactory.Button("Rush", _root, null, "bolt", ButtonStyle.Icon, OnRush);
            RectTransform rt = (RectTransform)_rush.transform;
            rt.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-518f, 28f), new Vector2(128f, 128f));
            _rush.Sound = "whoosh";
            _rushGlow = UiFactory.Image("Glow", rt, Game.Sprites.Glow, UiTheme.Accent.WithAlpha(0f));
            _rushGlow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240f, 240f));
            _rushGlow.transform.SetAsFirstSibling();
            _rushRing = UiFactory.Image("Ring", rt, Game.Sprites.Ring, UiTheme.Accent);
            _rushRing.type = Image.Type.Filled;
            _rushRing.fillMethod = Image.FillMethod.Radial360;
            _rushRing.fillOrigin = (int)Image.Origin360.Top;
            _rushRing.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(84f, 84f));
            if (_rush.IconImage != null)
            {
                _rush.IconImage.rectTransform.sizeDelta = new Vector2(44f, 44f);
                _rush.IconImage.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            }
            _rushLabel = UiFactory.Text("Label", rt, "Rush", 19f, FontWeight.SemiBold, UiTheme.TextSecondary, TextAlignmentOptions.Center);
            _rushLabel.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(124f, 26f));
        }

        private void BuildAuto()
        {
            _auto = UiFactory.Button("Auto", _root, null, "auto", ButtonStyle.Icon, OnAuto);
            RectTransform rt = (RectTransform)_auto.transform;
            rt.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-518f, 172f), new Vector2(128f, 92f));
            if (_auto.IconImage != null)
            {
                _auto.IconImage.rectTransform.sizeDelta = new Vector2(36f, 36f);
                _auto.IconImage.rectTransform.anchoredPosition = new Vector2(0f, 12f);
            }
            _autoLabel = UiFactory.Text("Label", rt, "", 17f, FontWeight.SemiBold, UiTheme.TextSecondary, TextAlignmentOptions.Center);
            _autoLabel.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(124f, 24f));
            _auto.gameObject.SetActive(false);
        }

        private void BuildOpportunity()
        {
            Image panel = UiFactory.Panel("Opportunity", _root, UiTheme.PanelRaised);
            _opp = (RectTransform)panel.transform.parent;
            _opp.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-28f, 40f), new Vector2(420f, 118f));
            var button = _opp.gameObject.AddComponent<UiButton>();
            button.Background = panel;
            button.BaseColor = panel.color;
            button.Sound = "coin";
            button.Clicked += OnCollect;
            _oppGlow = UiFactory.Image("Glow", _opp, Game.Sprites.Glow, UiTheme.Accent.WithAlpha(0.3f));
            _oppGlow.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(62f, 0f), new Vector2(190f, 190f));
            _oppRing = UiFactory.Image("Ring", _opp, Game.Sprites.Ring, UiTheme.Accent);
            _oppRing.type = Image.Type.Filled;
            _oppRing.fillMethod = Image.FillMethod.Radial360;
            _oppRing.fillOrigin = (int)Image.Origin360.Top;
            _oppRing.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(62f, 0f), new Vector2(82f, 82f));
            _oppIcon = UiFactory.Icon("Icon", _opp, "coin", 40f, UiTheme.Accent);
            _oppIcon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(62f, 0f), new Vector2(40f, 40f));
            _oppTitle = UiFactory.Text("Title", _opp, "", 28f, FontWeight.Bold, UiTheme.Text);
            _oppTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(120f, -18f), new Vector2(286f, 40f));
            _oppSub = UiFactory.Text("Sub", _opp, "", 19f, FontWeight.Medium, UiTheme.TextSecondary);
            _oppSub.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(120f, -60f), new Vector2(286f, 44f));
            _oppSub.textWrappingMode = TextWrappingModes.Normal;
            _opp.gameObject.SetActive(false);
        }

        private void BuildBoost()
        {
            Image pill = UiFactory.Image("Boost", _root, Game.Sprites.Pill, UiTheme.Panel, false);
            _boost = pill.rectTransform;
            _boost.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -184f), new Vector2(560f, 50f));
            Image icon = UiFactory.Icon("Bolt", _boost, "bolt", 26f, UiTheme.Accent);
            icon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(26f, 26f));
            _boostText = UiFactory.Text("Text", _boost, "", 21f, FontWeight.SemiBold, UiTheme.Accent, TextAlignmentOptions.Center);
            _boostText.rectTransform.Stretch(52f, 18f, 0f, 0f);
            _boost.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ actions

        private void OnRush()
        {
            GameSimulation sim = Game.Sim;
            if (!sim.TryCallRush())
            {
                _rush.Shake();
                return;
            }
            Game.Audio?.Play("vip", 0.8f);
            Haptics.Pulse();
            Game.Ui.Toasts.Show("bolt", "Rush hour!", $"Every fare ×{sim.Data.Balance.momentum.rushFare:0.#} and trains run faster for {sim.Rush.Duration:0} seconds.", UiTheme.Accent, 3.5f);
            Tweens.To(1.25f, 1f, 0.5f, k => { if (_rush != null) _rush.transform.localScale = new Vector3(k, k, 1f); }, Ease.OutBack, owner: _rush);
        }

        private void OnAuto()
        {
            GameSimulation sim = Game.Sim;
            sim.AutoScout = !sim.AutoScout;
            Game.Ui.Toasts.Show("auto", sim.AutoScout ? "Survey office at work" : "Survey office paused",
                sim.AutoScout ? "A new city is discovered whenever you can afford one. Expeditions and voyages stay yours to call."
                              : "Cities are only discovered when you press Explore.", UiTheme.Moonlight, 4f);
            Game.Session.SaveNow();
        }

        private void OnCollect()
        {
            GameSimulation sim = Game.Sim;
            if (!sim.TryCollectOpportunity(out OpportunityReward r)) return;
            // The card fades away, so the "+€" rises from the same spot on the HUD itself.
            Vector2 local = (Vector2)_root.InverseTransformPoint(_opp.TransformPoint(new Vector3(-_opp.rect.width * 0.5f, 0f, 0f))) - _root.rect.center;
            HideOpportunity(true);
            Haptics.Pulse();
            switch (r.Kind)
            {
                case OpportunityKind.Luggage:
                case OpportunityKind.Investor:
                    Game.Ui.Floating.SpawnCanvas(_root, local, "+" + NumberFormat.MoneyShort(r.Money), UiTheme.Accent, true);
                    Game.Ui.Toasts.Show(OpportunitySystem.Icon(r.Kind), OpportunitySystem.Title(r.Kind),
                        (r.Kind == OpportunityKind.Investor ? "A financier backs the railway: " : "Claimed at the lost-property office: ") + "+" + NumberFormat.Money(r.Money),
                        UiTheme.Accent, 3.5f);
                    if (r.Kind == OpportunityKind.Investor) Game.Ui.Celebrate(40);
                    break;
                case OpportunityKind.TouristWave:
                    Game.Audio?.Play("vip", 0.8f);
                    Game.Ui.Toasts.Show("people", "Tourist wave!", $"Every fare ×{sim.Data.Balance.momentum.frenzyFare:0.#} for {r.FrenzySeconds:0} seconds. Call a rush hour on top of it.", UiTheme.Accent, 4f);
                    break;
                case OpportunityKind.FreeCity:
                    if (!Game.Views.ShowDiscovery(r.Discovery))
                    {
                        // Something else is on screen: the city still joins, quietly.
                        if (Game.Views.Mode == ViewMode.Map) Game.Map.QuickDiscovery(r.Discovery);
                        Game.Ui.Toasts.Show("explore", "Scout's tip", sim.Network.Stations[r.Discovery.StationId].Name + " joins the network, free of charge.", UiTheme.Accent, 4f);
                    }
                    break;
                case OpportunityKind.Inventor:
                    Game.Ui.Toasts.Show("spark", "Inventor's notes", $"+{NumberFormat.Count((long)r.Research)} research points.", UiTheme.Moonlight, 3.5f);
                    break;
                case OpportunityKind.SpareCrew:
                    Game.Ui.Toasts.Show("train", "Spare crew", "Rush hour is ready again.", UiTheme.Moonlight, 3.5f);
                    Tweens.To(1.3f, 1f, 0.6f, k => { if (_rush != null) _rush.transform.localScale = new Vector3(k, k, 1f); }, Ease.OutBack, owner: _rush);
                    break;
            }
        }

        // ------------------------------------------------------------------ behaviour

        private void Update()
        {
            GameSimulation sim = Game.Sim;
            if (sim == null || _root == null) return;
            ViewDirector views = Game.Views;
            bool tutorial = Game.Ui.Tutorial != null && Game.Ui.Tutorial.Active;
            sim.AutoScoutAllowed = views != null && views.CanAct && !tutorial && !Game.Ui.HasModal && !CutscenePlayer.IsPlaying;

            UpdateRush(sim, tutorial);
            UpdateAuto(sim, tutorial);
            UpdateOpportunity(sim, tutorial);
            UpdateBoost(sim);
            UpdateMarker(sim);

            _dailyCheck -= Time.unscaledDeltaTime;
            if (_dailyCheck <= 0f)
            {
                _dailyCheck = 2f;
                bool quiet = !tutorial && sim.TutorialDone && views != null && views.CanAct && !Game.Ui.HasModal && !Game.Ui.HasPopup
                             && !CutscenePlayer.IsPlaying && Game.Ui.Hud != null && Game.Ui.Hud.IsVisible && sim.Network.Stations.Count >= 2;
                if (quiet && Game.Settings != null && !Game.Settings.seenMomentumIntro && sim.Network.Stations.Count >= 3) MomentumIntro.Show();
                else if (quiet && sim.Daily.CanClaim(DateTime.Now)) DailyPopup.Show();
            }
        }

        private void UpdateRush(GameSimulation sim, bool tutorial)
        {
            bool show = sim.Network.Stations.Count >= 2 && !tutorial;
            if (_rush.gameObject.activeSelf != show) _rush.gameObject.SetActive(show);
            if (!show) return;
            RushHour rush = sim.Rush;
            float t = Time.unscaledTime;
            if (rush.Active)
            {
                _rushRing.fillAmount = rush.Remaining / Mathf.Max(1f, rush.Duration);
                _rushRing.color = UiTheme.Accent;
                _rushLabel.text = $"{Mathf.CeilToInt(rush.Remaining)}s";
                _rushLabel.color = UiTheme.Accent;
                _rushGlow.color = UiTheme.Accent.WithAlpha(0.35f + 0.15f * Mathf.Sin(t * 6f));
                if (_rush.IconImage != null) _rush.IconImage.color = UiTheme.Accent;
            }
            else if (rush.Ready)
            {
                _rushRing.fillAmount = 1f;
                _rushRing.color = UiTheme.Accent.WithAlpha(0.85f);
                _rushLabel.text = "Rush";
                _rushLabel.color = UiTheme.Text;
                // A slow breath so the ready lever catches the eye without nagging.
                _rushGlow.color = UiTheme.Accent.WithAlpha(0.12f + 0.1f * (0.5f + 0.5f * Mathf.Sin(t * 2.2f)));
                if (_rush.IconImage != null) _rush.IconImage.color = UiTheme.Accent;
            }
            else
            {
                _rushRing.fillAmount = rush.Charge;
                _rushRing.color = UiTheme.TextMuted;
                _rushLabel.text = NumberFormat.Duration(rush.Cooldown);
                _rushLabel.color = UiTheme.TextMuted;
                _rushGlow.color = Color.clear;
                if (_rush.IconImage != null) _rush.IconImage.color = UiTheme.TextMuted;
            }
            _rush.Interactable = rush.Ready && Game.Views.CanAct;
        }

        private void UpdateAuto(GameSimulation sim, bool tutorial)
        {
            bool show = sim.AutoScoutUnlocked && !tutorial;
            if (_auto.gameObject.activeSelf != show) _auto.gameObject.SetActive(show);
            if (!show) return;
            if (!_autoAnnounced)
            {
                _autoAnnounced = true;
                Game.Ui.Toasts.Show("auto", "The survey office opens", "Tap Auto beside the Explore button and new cities are discovered on their own whenever you can afford them.", UiTheme.Accent, 7f);
                Tweens.To(1.35f, 1f, 0.7f, k => { if (_auto != null) _auto.transform.localScale = new Vector3(k, k, 1f); }, Ease.OutBack, owner: _auto);
            }
            bool on = sim.AutoScout;
            _autoLabel.text = on ? "Auto · on" : "Auto · off";
            _autoLabel.color = on ? UiTheme.Accent : UiTheme.TextMuted;
            if (_auto.IconImage != null)
            {
                _auto.IconImage.color = on ? UiTheme.Accent : UiTheme.TextMuted;
                if (on && !Tweens.ReduceMotion) _auto.IconImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 40f);
                else _auto.IconImage.rectTransform.localRotation = Quaternion.identity;
            }
        }

        private void UpdateOpportunity(GameSimulation sim, bool tutorial)
        {
            Opportunity o = sim.Opportunities.Current;
            bool show = o != null && !tutorial && !Game.Ui.PhotoMode;
            if (!show)
            {
                if (_oppShown) HideOpportunity(false);
                return;
            }
            if (o.Serial != _oppSerial || !_oppShown)
            {
                _oppSerial = o.Serial;
                _oppShown = true;
                _opp.gameObject.SetActive(true);
                _oppTitle.text = OpportunitySystem.Title(o.Kind);
                string where = o.StationId >= 0 && o.StationId < sim.Network.Stations.Count ? sim.Network.Stations[o.StationId].Name : "";
                _oppSub.text = Teaser(o.Kind) + (where.Length > 0 ? $"  ·  {where}" : "");
                _oppIcon.sprite = Game.Sprites.Icon(OpportunitySystem.Icon(o.Kind));
                Game.Audio?.Play("tap", 0.6f);
                float from = Tweens.ReduceMotion ? 0f : 460f;
                Tweens.To(from, 0f, 0.45f, x => { if (_opp != null) _opp.anchoredPosition = new Vector2(-28f + x, 40f); }, Ease.OutBack, owner: _opp);
            }
            float t = Time.unscaledTime;
            _oppRing.fillAmount = 1f - o.Progress;
            _oppGlow.color = UiTheme.Accent.WithAlpha(0.22f + 0.14f * Mathf.Sin(t * 5f));
            // A gentle bob so it reads as something to grab; urgent in the last seconds.
            float urgency = o.Remaining < 4f ? 1f : 0f;
            float k = 1f + (Tweens.ReduceMotion ? 0f : 0.025f * Mathf.Sin(t * (3f + 5f * urgency)));
            _opp.localScale = new Vector3(k, k, 1f);
            _oppRing.color = Color.Lerp(UiTheme.Accent, UiTheme.Negative, urgency * (0.5f + 0.5f * Mathf.Sin(t * 10f)));
        }

        private static string Teaser(OpportunityKind k)
        {
            switch (k)
            {
                case OpportunityKind.Luggage: return "Tap to claim";
                case OpportunityKind.Investor: return "Tap to hear them out";
                case OpportunityKind.TouristWave: return "Tap: fares ×3";
                case OpportunityKind.FreeCity: return "Tap: a free city";
                case OpportunityKind.Inventor: return "Tap for research";
                default: return "Tap: rush ready";
            }
        }

        private void HideOpportunity(bool collected)
        {
            _oppShown = false;
            RectTransform opp = _opp;
            if (opp == null) return;
            if (Tweens.ReduceMotion)
            {
                opp.gameObject.SetActive(false);
                return;
            }
            Tweens.To(0f, 1f, collected ? 0.3f : 0.4f, p =>
            {
                if (opp == null) return;
                if (collected)
                {
                    float s = Mathf.Lerp(1f, 1.15f, p);
                    opp.localScale = new Vector3(s, s, 1f);
                    opp.Group().alpha = 1f - p;
                }
                else opp.anchoredPosition = new Vector2(-28f + 460f * p * p, 40f);
            }, Ease.Linear, () =>
            {
                if (opp == null) return;
                if (!_oppShown) opp.gameObject.SetActive(false);
                opp.Group().alpha = 1f;
                opp.localScale = Vector3.one;
            }, owner: opp);
        }

        private void UpdateBoost(GameSimulation sim)
        {
            bool rush = sim.Rush.Active, wave = sim.Opportunities.FrenzyActive;
            bool show = rush || wave;
            if (_boost.gameObject.activeSelf != show) _boost.gameObject.SetActive(show);
            if (!show) return;
            MomentumConfig cfg = sim.Data.Balance.momentum;
            string text = "";
            if (rush) text += $"RUSH HOUR ×{cfg.rushFare:0.#}  {Mathf.CeilToInt(sim.Rush.Remaining)}s";
            if (wave) text += (text.Length > 0 ? "     " : "") + $"TOURIST WAVE ×{cfg.frenzyFare:0.#}  {Mathf.CeilToInt(sim.Opportunities.FrenzyRemaining)}s";
            if (rush && wave) text += $"     = ×{cfg.rushFare * cfg.frenzyFare:0.#}";
            _boostText.text = text;
            _boost.sizeDelta = new Vector2(Mathf.Max(420f, text.Length * 12.5f * TextScale.Value + 90f), 50f);
        }

        // ------------------------------------------------------------------ map beacon

        private void UpdateMarker(GameSimulation sim)
        {
            Opportunity o = sim.Opportunities.Current;
            bool show = o != null && Game.Views != null && Game.Views.Mode == ViewMode.Map && Game.Map != null
                        && o.StationId >= 0 && o.StationId < sim.Network.Stations.Count && UnityEngine.Camera.main != null;
            if (!show)
            {
                if (_marker != null && _marker.gameObject.activeSelf) _marker.gameObject.SetActive(false);
                return;
            }
            if (_marker == null)
            {
                _marker = new GameObject("Opportunity Beacon").transform;
                _marker.SetParent(Game.Map.transform, false);
                _markerGlow = MapUtil.CreateSprite("Glow", _marker, Game.Sprites.Glow, MapSorting.Opportunity, UiTheme.Accent.WithAlpha(0.5f));
                _markerGlow.sharedMaterial = MaterialLibrary.Glow;
                _markerIcon = MapUtil.CreateSprite("Icon", _marker, Game.Sprites.Icon("coin"), MapSorting.Opportunity + 1, UiTheme.Accent);
            }
            if (!_marker.gameObject.activeSelf) _marker.gameObject.SetActive(true);
            _markerIcon.sprite = Game.Sprites.Icon(OpportunitySystem.Icon(o.Kind));
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            float unitsPerPixel = cam.orthographicSize * 2f / Mathf.Max(1, Screen.height);
            float px = 54f * MapUtil.ScreenScale;
            float t = Time.unscaledTime;
            Vector3 p = Game.Map.StationPosition(o.StationId);
            float bob = Tweens.ReduceMotion ? 0f : Mathf.Sin(t * 3f) * px * 0.12f;
            _marker.position = new Vector3(p.x, p.y + (px * 0.9f + bob) * unitsPerPixel, 0f);
            SetWorldSize(_markerIcon, px * 0.62f * unitsPerPixel);
            SetWorldSize(_markerGlow, px * 3.2f * unitsPerPixel * (1f + 0.12f * Mathf.Sin(t * 5f)));
            _markerGlow.color = UiTheme.Accent.WithAlpha(o.Remaining < 4f ? 0.3f + 0.3f * Mathf.Sin(t * 10f) : 0.5f);
        }

        private static void SetWorldSize(SpriteRenderer r, float size)
        {
            if (r.sprite == null) return;
            float w = Mathf.Max(1e-4f, r.sprite.bounds.size.x);
            float k = size / w;
            r.transform.localScale = new Vector3(k, k, 1f);
        }

        private void OnDestroy()
        {
            if (_marker != null) Destroy(_marker.gameObject);
        }
    }

    /// <summary>Introduces rush hour, opportunities, stars, finds, the survey office and the daily timetable (once).</summary>
    public sealed class MomentumIntro : ModalCard
    {
        public static void Show()
        {
            if (Game.Settings == null || Game.Settings.seenMomentumIntro) return;
            Game.Settings.seenMomentumIntro = true;
            SaveSystem.SaveSettings(Game.Settings);
            GameSimulation sim = Game.Sim;
            MomentumIntro d = Create<MomentumIntro>("Momentum Intro", new Vector2(1180f, 820f), false);
            d.AddText("NEW ON THE LINE", 22f, FontWeight.SemiBold, UiTheme.Accent, -40f, 30f).characterSpacing = 10f;
            d.AddText("Less waiting, more to do", 46f, FontWeight.Bold, UiTheme.Text, -76f, 60f);
            var rows = new (string icon, string title, string text)[]
            {
                ("bolt", "Rush hour", "Tap the lightning button: every fare doubles and trains speed up for 40 seconds."),
                ("coin", "Opportunities", "Something worth tapping turns up at a station every minute or so. Be quick: they leave again."),
                ("star", "Stars", "Every few upgrades at a station earn it a star. Each star: fares ×1.5 there."),
                ("explore", "Finds", "Some towns hold something special: a market, a silver mine, even a gold rush."),
                ("auto", "Survey office", sim.AutoScoutUnlocked ? "Switch on Auto beside Explore and cities are found on their own." : "From twelve stations: an Auto switch that discovers cities on its own."),
                ("gift", "Daily timetable", "A reward each day you come back, growing through the week."),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                float y = -160f - i * 92f;
                Image ic = UiFactory.Icon("Icon", d.Body, rows[i].icon, 44f, UiTheme.Accent);
                ic.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(96f, y - 36f), new Vector2(44f, 44f));
                TextMeshProUGUI t = UiFactory.Text("Row", d.Body, $"<b>{rows[i].title}</b>\n<color=#A7B4BE><size=86%>{rows[i].text}</size></color>", 25f, FontWeight.Medium, UiTheme.Text);
                t.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, y), new Vector2(960f, 80f));
                t.textWrappingMode = TextWrappingModes.Normal;
            }
            d.AddButton("Let's go", "play", ButtonStyle.Primary, d.Close, 0f, 380f);
        }
    }

    /// <summary>The daily timetable: a reward for coming back, growing through the week.</summary>
    public sealed class DailyPopup : ModalCard
    {
        private static bool _open;

        public static void Show()
        {
            if (_open) return;
            GameSimulation sim = Game.Sim;
            DateTime today = DateTime.Now;
            if (!sim.Daily.CanClaim(today)) return;
            DailyReward preview = sim.DailyPreview(today);
            _open = true;
            DailyPopup d = Create<DailyPopup>("Daily", new Vector2(1120f, 620f), false);
            d.Closed += () => _open = false;
            Image icon = UiFactory.Icon("Icon", d.Body, "gift", 64f, UiTheme.Accent);
            icon.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(64f, 64f));
            d.AddText("TODAY'S TIMETABLE", 22f, FontWeight.SemiBold, UiTheme.TextSecondary, -112f, 30f).characterSpacing = 10f;
            string streak = preview.Streak > 1 ? $"Day {preview.Streak} in a row. " : "";
            d.AddText(streak + "Come back every day: the reward grows through the week.", 23f, FontWeight.Regular, UiTheme.TextSecondary, -148f, 34f);

            int days = Mathf.Max(1, sim.Data.Balance.momentum.dailyMinutes.Count);
            float tile = 128f, gap = 14f, total = days * tile + (days - 1) * gap;
            for (int i = 0; i < days; i++)
            {
                int day = i + 1;
                bool current = day == preview.Day, past = day < preview.Day;
                Image bg = UiFactory.Image("Day", d.Body, Game.Sprites.Pill, current ? UiTheme.Accent.WithAlpha(0.22f) : new Color(1f, 1f, 1f, past ? 0.08f : 0.04f));
                bg.type = Image.Type.Sliced;
                bg.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0f, 1f), new Vector2(-total * 0.5f + i * (tile + gap), -204f), new Vector2(tile, 156f));
                TextMeshProUGUI label = UiFactory.Text("Label", bg.rectTransform, $"Day {day}", 21f, FontWeight.SemiBold, current ? UiTheme.Accent : UiTheme.TextMuted, TextAlignmentOptions.Center);
                label.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(tile, 28f));
                string glyph = past ? "check" : day == days ? "gift" : day >= 3 ? "bolt" : "coin";
                Image g = UiFactory.Icon("Glyph", bg.rectTransform, glyph, 46f, current ? UiTheme.Accent : past ? UiTheme.Positive : UiTheme.TextMuted);
                g.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(46f, 46f));
                float minutes = sim.Data.Balance.momentum.dailyMinutes.Count > i ? sim.Data.Balance.momentum.dailyMinutes[i] : 5f;
                TextMeshProUGUI m = UiFactory.Text("Minutes", bg.rectTransform, $"{minutes:0} min", 18f, FontWeight.Medium, current ? UiTheme.Text : UiTheme.TextMuted, TextAlignmentOptions.Center);
                m.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(tile, 26f));
                if (current && !Tweens.ReduceMotion)
                    Tweens.To(0f, 1f, 0.7f, t => { if (bg != null) bg.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(0.8f, 1f, Tweens.Evaluate(Ease.OutBack, t)); }, Ease.Linear, null, 0.25f);
            }

            string extras = "";
            if (preview.Research > 0) extras += $"+{NumberFormat.Count((long)preview.Research)} research";
            if (preview.Rush) extras += (extras.Length > 0 ? "   ·   " : "") + "rush hour ready";
            d.AddText("+" + NumberFormat.Money(preview.Money), 60f, FontWeight.Bold, UiTheme.Accent, -380f, 72f);
            d.AddText(extras, 22f, FontWeight.Medium, UiTheme.Moonlight, -452f, 30f);
            d.AddButton("Collect", "coin", ButtonStyle.Primary, () =>
            {
                if (Game.Sim.TryClaimDaily(DateTime.Now, out DailyReward got))
                {
                    Game.Ui.Celebrate(got.Day >= days ? 90 : 45);
                    Game.Audio?.Play("coin");
                    Game.Session.SaveNow();
                }
                d.Close();
            }, 0f, 380f).Sound = "coin";
        }
    }
}
