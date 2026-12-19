using System;
using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>Audio, comfort and performance options, game statistics, and starting a new world.</summary>
    public sealed class SettingsPanel : SidePanel
    {
        public event Action NewWorldRequested;

        public static SettingsPanel Create(Transform host)
        {
            SettingsPanel p = host.gameObject.AddComponent<SettingsPanel>();
            p.BuildShell("Settings", "gear");
            p.Closed += () => { if (Game.Settings != null) SaveSystem.SaveSettings(Game.Settings); };
            return p;
        }

        protected override void Refresh()
        {
            ClearContent();
            SettingsData s = Game.Settings;
            GameSimulation sim = Game.Sim;
            Subtitle.text = sim != null ? $"World seed {sim.Seed}" : "";

            Section("Sound");
            SliderRow("Music", "music", s.musicVolume, v => { s.musicVolume = v; Game.Audio?.SetMusicVolume(v); });
            SliderRow("Effects", "sound", s.sfxVolume, v => { s.sfxVolume = v; Game.Audio?.SetSfxVolume(v); });

            Section("Reading");
            ChoiceRow("Text size", TextScale.Names, s.textSize, i =>
            {
                s.textSize = i;
                TextScale.Set(TextScale.StepValue(i));
            });
            ToggleRow("Play story scenes as they happen", s.storyAutoplay, v => { s.storyAutoplay = v; });
            ToggleRow("Show earnings over trains", s.floatingIncome, v => { s.floatingIncome = v; });

            Section("Comfort & performance");
            ToggleRow("Battery saver (30 fps)", s.batterySaver, v => { s.batterySaver = v; Game.Session.ApplyFrameRate(); });
            ToggleRow("Reduce motion", s.reduceMotion, v => { s.reduceMotion = v; Tweens.ReduceMotion = v; });
            if (Application.isMobilePlatform) ToggleRow("Haptics on big moments", s.haptics, v => { s.haptics = v; if (v) Haptics.Pulse(); });
            ToggleRow("Keep screen awake", s.keepAwake, v =>
            {
                s.keepAwake = v;
                Screen.sleepTimeout = v ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            });
            ToggleRow("Show frame rate", s.showFps, v => { s.showFps = v; });

            if (sim != null)
            {
                Section("Your company");
                InfoRow("Total earned", NumberFormat.Money(sim.TotalEarned));
                InfoRow("Best income", NumberFormat.MoneyShort(sim.BestIncomePerSecond * 60) + " / min");
                InfoRow("Passengers delivered", NumberFormat.Count(sim.Trains.Delivered));
                InfoRow("VIPs delivered", NumberFormat.Count(sim.Trains.VipDelivered));
                InfoRow("Journeys", NumberFormat.Count(sim.Trains.Journeys));
                InfoRow("Time played", NumberFormat.Duration(sim.PlayTime));
            }

            Section("Look around");
            UiButton photo = UiFactory.Button("Photo Mode", Content, "Photo mode: hide the interface", "camera", ButtonStyle.Secondary, () =>
            {
                Close();
                Game.Ui.SetPhotoMode(true);
            });
            Height(photo, 84f);

            Section("Help");
            UiButton tutorial = UiFactory.Button("Tutorial", Content, "Replay tutorial", "info", ButtonStyle.Secondary, () =>
            {
                Close();
                Game.Ui.Tutorial?.Restart();
            });
            Height(tutorial, 84f);

            Section("World");
            UiButton newWorld = UiFactory.Button("New World", Content, "Start a new world", "globe", ButtonStyle.Secondary, () =>
                ConfirmDialog.Show("Start a new world?", "Your current network and all progress will be lost. This cannot be undone.",
                    "Start over", true, () => { Close(); NewWorldRequested?.Invoke(); }));
            Height(newWorld, 84f);

            TextMeshProUGUI credits = UiFactory.Text("Credits", Content,
                "Transit Empire · art, music and sound are generated procedurally on your device.\nBarlow typeface by Jeremy Tribby, SIL Open Font License.",
                19f, FontWeight.Regular, UiTheme.TextMuted);
            credits.textWrappingMode = TextWrappingModes.Normal;
            Height(credits, 80f);
        }

        private void SliderRow(string label, string icon, float value, Action<float> changed)
        {
            RectTransform row = UiFactory.Rect(label, Content);
            Height(row, 74f);
            Image ic = UiFactory.Icon("Icon", row, icon, 34f, UiTheme.TextSecondary);
            ic.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(34f, 34f));
            TextMeshProUGUI t = UiFactory.Text("Label", row, label, 26f, FontWeight.Medium);
            t.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(56f, 0f), new Vector2(170f, 40f));

            RectTransform sliderRt = UiFactory.Rect("Slider", row);
            sliderRt.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(390f, 56f));
            Image track = UiFactory.Image("Track", sliderRt, Game.Sprites.Pill, new Color(1f, 1f, 1f, 0.1f), true);
            ((RectTransform)track.transform).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(390f, 10f));
            RectTransform fillArea = UiFactory.Rect("Fill Area", sliderRt).Stretch(0f, 0f, 23f, 23f);
            Image fill = UiFactory.Image("Fill", fillArea, Game.Sprites.Pill, UiTheme.Accent);
            RectTransform handleArea = UiFactory.Rect("Handle Area", sliderRt).Stretch(14f, 14f, 0f, 0f);
            Image handle = UiFactory.Image("Handle", handleArea, Game.Sprites.Circle, UiTheme.Moonlight, true);
            handle.rectTransform.sizeDelta = new Vector2(36f, 36f);

            var slider = sliderRt.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(v => changed(v));
            var nav = slider.navigation;
            nav.mode = Navigation.Mode.None;
            slider.navigation = nav;
        }

        private void ToggleRow(string label, bool value, Action<bool> changed)
        {
            RectTransform row = UiFactory.Rect(label, Content);
            Height(row, 70f);
            TextMeshProUGUI t = UiFactory.Text("Label", row, label, 26f, FontWeight.Medium);
            t.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(460f, 40f));

            bool state = value;
            Image track = UiFactory.Image("Toggle", row, Game.Sprites.Pill, Color.white, true);
            track.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(96f, 52f));
            Image knob = UiFactory.Image("Knob", track.rectTransform, Game.Sprites.Circle, UiTheme.Moonlight);
            knob.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            var button = track.gameObject.AddComponent<UiButton>();
            button.Background = track;

            void Apply(bool animate)
            {
                Color on = UiTheme.Accent, off = new Color(1f, 1f, 1f, 0.12f);
                button.BaseColor = state ? on : off;
                track.color = button.BaseColor;
                float from = knob.rectTransform.anchoredPosition.x, to = state ? 70f : 26f;
                if (animate) Tweens.To(from, to, 0.22f, x => { if (knob != null) knob.rectTransform.anchoredPosition = new Vector2(x, 0f); }, Ease.OutCubic, owner: knob);
                else knob.rectTransform.anchoredPosition = new Vector2(to, 0f);
            }

            button.Clicked += () =>
            {
                state = !state;
                Apply(true);
                changed(state);
            };
            Apply(false);
        }

        /// <summary>A row of mutually exclusive options (segmented control).</summary>
        private void ChoiceRow(string label, string[] options, int selected, Action<int> changed)
        {
            RectTransform row = UiFactory.Rect(label, Content);
            Height(row, 76f);
            TextMeshProUGUI t = UiFactory.Text("Label", row, label, 26f, FontWeight.Medium);
            t.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(200f, 40f));
            const float segW = 130f, segH = 54f;
            var buttons = new UiButton[options.Length];
            int current = selected;
            void Paint()
            {
                for (int i = 0; i < buttons.Length; i++)
                {
                    bool on = i == current;
                    buttons[i].BaseColor = on ? UiTheme.Accent : new Color(1f, 1f, 1f, 0.08f);
                    if (buttons[i].Background != null) buttons[i].Background.color = buttons[i].BaseColor;
                    if (buttons[i].Label != null) buttons[i].Label.color = on ? UiTheme.Ink : UiTheme.Text;
                }
            }
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                UiButton b = UiFactory.Button(options[i], row, options[i], null, ButtonStyle.Secondary, () =>
                {
                    if (current == index) return;
                    current = index;
                    Paint();
                    changed(index);
                });
                ((RectTransform)b.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-12f - (options.Length - 1 - i) * (segW + 8f), 0f), new Vector2(segW, segH));
                if (b.Label != null) TextScale.Size(b.Label, 22f);
                buttons[i] = b;
            }
            Paint();
        }

        private void InfoRow(string label, string value)
        {
            RectTransform row = UiFactory.Rect(label, Content);
            Height(row, 44f);
            TextMeshProUGUI l = UiFactory.Text("Label", row, label, 24f, FontWeight.Regular, UiTheme.TextSecondary);
            l.rectTransform.Stretch(8f, 260f, 0f, 0f);
            TextMeshProUGUI v = UiFactory.Text("Value", row, value, 24f, FontWeight.SemiBold, UiTheme.Text, TextAlignmentOptions.Right);
            v.rectTransform.Stretch(300f, 12f, 0f, 0f);
        }
    }
}
