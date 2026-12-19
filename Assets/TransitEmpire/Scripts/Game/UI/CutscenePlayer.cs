using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using TMPro;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Plays one story chapter full screen: a title card, then illustrated pages whose painted depth
    /// layers drift at different speeds (parallax) under a slow camera push, with flickering lamps,
    /// rising smoke, weather and typed text. Tap to finish a line or turn the page; Skip ends it.
    /// The illustrations are painted on a worker thread, the next scene while the current one is read.
    /// </summary>
    public sealed class CutscenePlayer : MonoBehaviour, IModal, IPointerClickHandler
    {
        public static bool IsPlaying => _current != null;
        private static CutscenePlayer _current;

        private const float CharsPerSecond = 44f;

        private sealed class Painted
        {
            public CutsceneArt Art;
            public byte[][] Bytes;
            public int[] Widths;
            public int Height;
        }

        private sealed class LightView
        {
            public Image Image;
            public float Alpha, Flicker, Seed, Radius;
        }

        private sealed class SceneView
        {
            public string Name;
            public Painted Data;
            public RectTransform Root;
            public CanvasGroup Group;
            public readonly List<RectTransform> Layers = new List<RectTransform>();
            public readonly List<Texture2D> Textures = new List<Texture2D>();
            public readonly List<LightView> Lights = new List<LightView>();
            public float Time, SmokeTimer;
        }

        private struct Particle
        {
            public RectTransform Rt;
            public Image Image;
            public Vector2 Pos, Vel;
            public float Life, MaxLife, Size, Phase, Alpha;
        }

        private StoryChapter _chapter;
        private Action _onFinished;
        private RectTransform _root, _stage, _weatherRoot, _textColumn;
        private CanvasGroup _group, _textGroup, _titleGroup;
        private Image _black;
        private TextMeshProUGUI _speaker, _body, _counter, _kicker, _title, _storyTitle;
        private Image _chevron, _titleRule;
        private readonly List<SceneView> _views = new List<SceneView>();
        private readonly Dictionary<string, Painted> _painted = new Dictionary<string, Painted>();
        private readonly List<string> _order = new List<string>();
        private readonly List<Particle> _smoke = new List<Particle>();
        private readonly List<Particle> _weather = new List<Particle>();
        private readonly Stack<Image> _pool = new Stack<Image>();
        private string _weatherKind = "";
        private volatile bool _paintFailed;
        private bool _tapped, _finishing;
        private float _time;

        // ------------------------------------------------------------------ entry

        /// <summary>Plays a chapter. Returns null (and plays nothing) when another scene is already playing.</summary>
        public static CutscenePlayer Play(StoryChapter chapter, Action onFinished)
        {
            Haptics.Pulse();
            if (_current != null || chapter == null || chapter.pages == null || chapter.pages.Count == 0) return null;
            RectTransform root = UiFactory.Rect("Cutscene", Game.Ui.StoryRoot).Stretch();
            CutscenePlayer player = root.gameObject.AddComponent<CutscenePlayer>();
            _current = player;
            player._chapter = chapter;
            player._onFinished = onFinished;
            player._root = root;
            player.Build();
            Game.Ui.PushModal(player);
            Game.Audio?.Hush(true);
            player.StartCoroutine(player.Run());
            return player;
        }

        // ------------------------------------------------------------------ build

        private void Build()
        {
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            // Catches taps anywhere (the black backdrop is the raycast target).
            _black = UiFactory.Image("Backdrop", _root, null, Color.black, true);
            _black.rectTransform.Stretch();

            _stage = UiFactory.Rect("Stage", _root).Stretch();
            _weatherRoot = UiFactory.Rect("Weather", _root).Stretch();

            // Vignette and cinematic bars frame the picture.
            Image vignette = UiFactory.Image("Vignette", _root, Game.Sprites.Vignette, new Color(0f, 0f, 0f, 0.8f));
            vignette.rectTransform.Stretch();
            Image top = UiFactory.Image("Bar Top", _root, null, Color.black);
            top.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 64f));
            top.rectTransform.anchorMin = new Vector2(0f, 1f);
            top.rectTransform.anchorMax = new Vector2(1f, 1f);
            Image shade = UiFactory.Image("Text Shade", _root, Game.Sprites.GradientUp, new Color(0f, 0f, 0f, 0.88f));
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = new Vector2(1f, 0.42f);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            shade.rectTransform.localScale = new Vector3(1f, -1f, 1f); // dark at the bottom
            shade.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            RectTransform safe = UiFactory.Rect("Safe", _root).Stretch();
            safe.gameObject.AddComponent<SafeAreaFitter>();

            // Page text: speaker line, body and a pulsing chevron.
            _textColumn = UiFactory.Rect("Text", safe);
            _textColumn.anchorMin = new Vector2(0.5f, 0f);
            _textColumn.anchorMax = new Vector2(0.5f, 0f);
            _textColumn.pivot = new Vector2(0.5f, 0f);
            _textColumn.anchoredPosition = new Vector2(0f, 54f);
            _textColumn.sizeDelta = new Vector2(1320f, 230f);
            _textGroup = _textColumn.gameObject.AddComponent<CanvasGroup>();
            _textGroup.alpha = 0f;
            _textGroup.blocksRaycasts = false;
            _speaker = UiFactory.Caption("Speaker", _textColumn, "", 24f, UiTheme.Accent);
            _speaker.characterSpacing = 6f;
            _speaker.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(1320f, 34f));
            _body = UiFactory.Text("Body", _textColumn, "", 38f, FontWeight.Regular, new Color(0.93f, 0.91f, 0.86f));
            _body.textWrappingMode = TextWrappingModes.Normal;
            _body.overflowMode = TextOverflowModes.Overflow;
            _body.lineSpacing = 10f;
            _body.alignment = TextAlignmentOptions.TopLeft;
            _body.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -44f), new Vector2(1240f, 186f));
            _chevron = UiFactory.Icon("Next", _textColumn, "play", 26f, UiTheme.Accent);
            _chevron.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0f, 10f), new Vector2(26f, 26f));
            _counter = UiFactory.Text("Counter", _textColumn, "", 20f, FontWeight.Medium, UiTheme.TextMuted, TextAlignmentOptions.Right);
            _counter.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(200f, 30f));

            // Title card.
            RectTransform card = UiFactory.Rect("Title Card", safe).Stretch();
            _titleGroup = card.gameObject.AddComponent<CanvasGroup>();
            _titleGroup.alpha = 0f;
            _titleGroup.blocksRaycasts = false;
            _storyTitle = UiFactory.Caption("Story", card, Game.Sim != null ? Game.Sim.Story.Title : "", 22f, UiTheme.TextMuted, TextAlignmentOptions.Center);
            _storyTitle.characterSpacing = 14f;
            _storyTitle.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 118f), new Vector2(1200f, 32f));
            _kicker = UiFactory.Caption("Kicker", card, _chapter.kicker ?? "", 26f, UiTheme.Accent, TextAlignmentOptions.Center);
            _kicker.characterSpacing = 10f;
            _kicker.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 62f), new Vector2(1200f, 40f));
            _title = UiFactory.Text("Title", card, _chapter.title ?? "", 76f, FontWeight.SemiBold, new Color(0.95f, 0.93f, 0.88f), TextAlignmentOptions.Center);
            _title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(1500f, 96f));
            _titleRule = UiFactory.Image("Rule", card, Game.Sprites.LineFade, UiTheme.Accent.WithAlpha(0.7f));
            _titleRule.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -72f), new Vector2(520f, 3f));
            TextMeshProUGUI summary = UiFactory.Text("Summary", card, _chapter.summary ?? "", 26f, FontWeight.Regular, UiTheme.TextSecondary, TextAlignmentOptions.Center);
            summary.fontStyle = FontStyles.Italic;
            summary.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -116f), new Vector2(1300f, 40f));

            UiButton skip = UiFactory.Button("Skip", safe, "Skip", null, ButtonStyle.Ghost, Skip);
            ((RectTransform)skip.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -76f), new Vector2(170f, 64f));
            TextScale.Size(skip.Label, 24f);
            skip.Sound = "close";
        }

        // ------------------------------------------------------------------ flow

        private IEnumerator Run()
        {
            StartPainting();
            yield return FadeGroup(_group, 0f, 1f, 0.6f);

            // Title card (covers the first painting).
            Game.Audio?.Play("page", 0.7f);
            bool first = Game.Sim != null && Game.Sim.Story.Chapters.Count > 0 && Game.Sim.Story.Chapters[0] == _chapter;
            _storyTitle.gameObject.SetActive(first);
            float shown = 0f;
            _tapped = false;
            while (shown < 3.4f || !Ready(_chapter.pages[0].scene))
            {
                shown += Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(shown / 0.9f);
                _titleGroup.alpha = a;
                _titleRule.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(80f, 520f, Tweens.Evaluate(Ease.OutCubic, a)), 3f);
                if (_tapped && shown > 0.5f && Ready(_chapter.pages[0].scene)) break;
                _tapped = false;
                yield return null;
            }
            StartCoroutine(FadeGroup(_titleGroup, _titleGroup.alpha, 0f, 0.6f));
            yield return Wait(0.3f);

            for (int i = 0; i < _chapter.pages.Count; i++)
            {
                StoryPage page = _chapter.pages[i];
                if (_views.Count == 0 || _views[_views.Count - 1].Name != page.scene)
                {
                    while (!Ready(page.scene)) yield return null;
                    ShowScene(page.scene);
                }
                yield return TypePage(page, i);
                _tapped = false;
                while (!_tapped) yield return null;
                _tapped = false;
                if (i < _chapter.pages.Count - 1) Game.Audio?.Play("page", 0.55f, UnityEngine.Random.Range(0.94f, 1.06f));
            }
            Finish();
        }

        private bool Ready(string scene)
        {
            if (_paintFailed) return true;
            lock (_painted) return scene == null || _painted.ContainsKey(scene);
        }

        private IEnumerator TypePage(StoryPage page, int index)
        {
            bool narration = string.IsNullOrEmpty(page.speaker);
            _speaker.text = narration ? "" : page.speaker.ToUpperInvariant();
            _body.text = page.text ?? "";
            _body.fontStyle = narration ? FontStyles.Italic : FontStyles.Normal;
            _counter.text = $"{index + 1} / {_chapter.pages.Count}";
            _chevron.enabled = false;
            if (_textGroup.alpha < 1f) StartCoroutine(FadeGroup(_textGroup, _textGroup.alpha, 1f, 0.5f));

            int total = _body.text.Length;
            if (Tweens.ReduceMotion)
            {
                _body.maxVisibleCharacters = total;
            }
            else
            {
                float shown = 0f;
                _tapped = false;
                _body.maxVisibleCharacters = 0;
                while (shown < total)
                {
                    // A tap shows the whole line at once.
                    if (_tapped) { _tapped = false; break; }
                    char c = _body.text[Mathf.Clamp((int)shown, 0, total - 1)];
                    // A breath at punctuation, like someone reading aloud.
                    float rate = c == '.' || c == '!' || c == '?' ? CharsPerSecond * 0.18f : c == ',' || c == ';' || c == '—' ? CharsPerSecond * 0.4f : CharsPerSecond;
                    shown += Time.unscaledDeltaTime * rate;
                    _body.maxVisibleCharacters = Mathf.Min(total, (int)shown);
                    yield return null;
                }
                _body.maxVisibleCharacters = total;
            }
            _chevron.enabled = true;
        }

        public void OnPointerClick(PointerEventData eventData) => _tapped = true;

        private void Skip()
        {
            if (_finishing) return;
            StopAllCoroutines();
            Finish();
        }

        public void Close() => Skip();

        private void Finish()
        {
            if (_finishing) return;
            _finishing = true;
            _group.blocksRaycasts = false;
            Game.Ui.PopModal(this);
            Game.Audio?.Hush(false);
            StartCoroutine(FinishRoutine());
        }

        private IEnumerator FinishRoutine()
        {
            yield return FadeGroup(_group, _group.alpha, 0f, 0.8f);
            Cleanup();
            _current = null;
            Action done = _onFinished;
            Destroy(gameObject);
            done?.Invoke();
        }

        private void OnDestroy()
        {
            if (_current == this)
            {
                // Destroyed without finishing (scene reload): never leave the game blocked.
                _current = null;
                Game.Ui?.PopModal(this);
                Cleanup();
            }
        }

        private void Cleanup()
        {
            foreach (SceneView v in _views) ReleaseView(v);
            _views.Clear();
        }

        private static IEnumerator FadeGroup(CanvasGroup g, float from, float to, float duration)
        {
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                if (g == null) yield break;
                g.alpha = Mathf.Lerp(from, to, Tweens.Evaluate(Ease.InOutSine, t / duration));
                yield return null;
            }
            if (g != null) g.alpha = to;
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        // ------------------------------------------------------------------ painting

        private void StartPainting()
        {
            foreach (StoryPage p in _chapter.pages)
                if (!string.IsNullOrEmpty(p.scene) && !_order.Contains(p.scene)) _order.Add(p.scene);
            float h = Mathf.Clamp(Screen.height * 0.75f, 480f, 760f);
            float aspect = Screen.height > 0 ? Mathf.Clamp(Screen.width / (float)Screen.height, 1.2f, 2.4f) : 16f / 9f;
            int seed = Game.Sim != null ? Game.Sim.Seed : 7;
            int height = (int)h, width = (int)(h * aspect);
            string[] order = _order.ToArray();
            Task.Run(() =>
            {
                try
                {
                    foreach (string scene in order)
                    {
                        CutsceneArt art = CutscenePainter.Paint(scene, seed, width, height);
                        var painted = new Painted { Art = art, Height = height, Bytes = new byte[art.Layers.Count][], Widths = new int[art.Layers.Count] };
                        for (int i = 0; i < art.Layers.Count; i++)
                        {
                            painted.Bytes[i] = art.Layers[i].Image.ToRgba32();
                            painted.Widths[i] = art.Layers[i].Image.Width;
                            art.Layers[i].Image = null; // the bytes are all the player needs
                        }
                        lock (_painted) _painted[scene] = painted;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    _paintFailed = true;
                }
            });
        }

        private void ShowScene(string scene)
        {
            Painted data;
            lock (_painted) _painted.TryGetValue(scene, out data);
            if (data == null) return;

            var view = new SceneView { Name = scene, Data = data };
            view.Root = UiFactory.Rect("Scene " + scene, _stage).Stretch();
            view.Group = view.Root.gameObject.AddComponent<CanvasGroup>();
            view.Group.alpha = 0f;
            view.Group.blocksRaycasts = false;
            for (int i = 0; i < data.Bytes.Length; i++)
            {
                Texture2D tex = Game.Sprites.ToTexture(data.Bytes[i], data.Widths[i], data.Height, "cutscene_" + scene + "_" + i);
                view.Textures.Add(tex);
                RectTransform rt = UiFactory.Rect("Layer " + i, view.Root);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                var img = rt.gameObject.AddComponent<RawImage>();
                img.texture = tex;
                img.raycastTarget = false;
                view.Layers.Add(rt);
            }
            foreach (CutsceneLight l in data.Art.Lights)
            {
                if (l.Layer < 0 || l.Layer >= view.Layers.Count) continue;
                Image glow = UiFactory.Image("Light", view.Layers[l.Layer], Game.Sprites.Glow, l.Color.ToColor());
                RectTransform g = glow.rectTransform;
                g.anchorMin = g.anchorMax = new Vector2(l.U, l.V);
                g.pivot = new Vector2(0.5f, 0.5f);
                g.anchoredPosition = Vector2.zero;
                view.Lights.Add(new LightView { Image = glow, Alpha = 0.55f, Flicker = l.Flicker, Seed = UnityEngine.Random.value * 100f, Radius = l.Radius });
            }
            _views.Add(view);
            Layout(view, 0f);

            // Cross-fade from the previous illustration (or from black).
            SceneView previous = _views.Count > 1 ? _views[_views.Count - 2] : null;
            StartCoroutine(CrossFade(previous, view));
            SetWeather(data.Art.Weather, data.Art.Accent.ToColor());
        }

        private IEnumerator CrossFade(SceneView from, SceneView to)
        {
            const float duration = 1.1f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                if (to.Group == null) yield break;
                to.Group.alpha = Tweens.Evaluate(Ease.InOutSine, t / duration);
                yield return null;
            }
            if (to.Group != null) to.Group.alpha = 1f;
            if (from != null)
            {
                _views.Remove(from);
                ReleaseView(from);
            }
        }

        private void ReleaseView(SceneView v)
        {
            foreach (Texture2D t in v.Textures) Game.Sprites.Release(t);
            v.Textures.Clear();
            for (int i = _smoke.Count - 1; i >= 0; i--)
                if (_smoke[i].Rt == null || _smoke[i].Rt.IsChildOf(v.Root)) { Recycle(_smoke[i].Image); _smoke.RemoveAt(i); }
            if (v.Root != null) Destroy(v.Root.gameObject);
        }

        // ------------------------------------------------------------------ motion

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _time += dt;
            bool calm = Tweens.ReduceMotion;
            // A slow camera push-in and breathing.
            float zoom = calm ? 1.02f : 1.035f + 0.025f * Mathf.Sin(_time * 0.09f);
            _stage.localScale = new Vector3(zoom, zoom, 1f);
            foreach (SceneView v in _views)
            {
                v.Time += dt;
                Layout(v, v.Time);
                UpdateLights(v);
                EmitSmoke(v, dt);
            }
            UpdateSmoke(dt);
            UpdateWeather(dt);
            if (_chevron != null && _chevron.enabled)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(_time * 4f);
                _chevron.color = UiTheme.Accent.WithAlpha(0.35f + 0.65f * k);
                _chevron.rectTransform.anchoredPosition = new Vector2(calm ? 0f : k * 6f, 10f);
            }
        }

        private void Layout(SceneView v, float time)
        {
            Rect canvas = _root.rect;
            float cw = Mathf.Max(1f, canvas.width), ch = Mathf.Max(1f, canvas.height);
            float scale = Mathf.Max(cw / v.Data.Widths[0], ch / v.Data.Height);
            float drift = Tweens.ReduceMotion ? 0f : Mathf.Sin(time * 0.085f - 0.9f) * 0.9f;
            for (int i = 0; i < v.Layers.Count; i++)
            {
                float w = v.Data.Widths[i] * scale, h = v.Data.Height * scale;
                RectTransform rt = v.Layers[i];
                rt.sizeDelta = new Vector2(w, h);
                float extra = Mathf.Max(0f, w - cw);
                rt.anchoredPosition = new Vector2(-drift * extra * 0.5f, 0f);
            }
            // Lights keep their size relative to the picture (they sit inside the scaled layers).
            foreach (LightView l in v.Lights)
            {
                float size = Mathf.Max(12f, l.Radius * v.Data.Height * scale * 2.4f);
                l.Image.rectTransform.sizeDelta = new Vector2(size, size);
            }
        }

        private void UpdateLights(SceneView v)
        {
            foreach (LightView l in v.Lights)
            {
                float n = Mathf.PerlinNoise(_time * (2.2f + l.Flicker * 5f), l.Seed);
                float gutter = l.Flicker * (n - 0.5f) * 1.1f;
                float breath = 0.06f * Mathf.Sin(_time * 0.8f + l.Seed);
                float a = Mathf.Clamp01(l.Alpha * (1f + gutter + breath));
                Color c = l.Image.color;
                c.a = a;
                l.Image.color = c;
            }
        }

        private void EmitSmoke(SceneView v, float dt)
        {
            if (v.Data.Art.Smoke.Count == 0) return;
            v.SmokeTimer -= dt;
            if (v.SmokeTimer > 0f) return;
            v.SmokeTimer = Tweens.ReduceMotion ? 1.1f : 0.45f;
            float ch = Mathf.Max(1f, _root.rect.height);
            foreach ((int layer, float u, float vv) in v.Data.Art.Smoke)
            {
                if (layer < 0 || layer >= v.Layers.Count || _smoke.Count > 60) continue;
                Image img = Take(v.Layers[layer], Game.Sprites.Puff(UnityEngine.Random.Range(0, 3)));
                RectTransform rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(u, vv);
                _smoke.Add(new Particle
                {
                    Rt = rt, Image = img, Pos = Vector2.zero,
                    Vel = new Vector2(ch * UnityEngine.Random.Range(0.004f, 0.012f), ch * UnityEngine.Random.Range(0.018f, 0.026f)),
                    MaxLife = UnityEngine.Random.Range(5f, 7f), Size = ch * UnityEngine.Random.Range(0.02f, 0.03f),
                    Phase = UnityEngine.Random.value * 6f, Alpha = 0.3f,
                });
            }
        }

        private void UpdateSmoke(float dt)
        {
            for (int i = _smoke.Count - 1; i >= 0; i--)
            {
                Particle p = _smoke[i];
                p.Life += dt;
                if (p.Life >= p.MaxLife || p.Rt == null) { Recycle(p.Image); _smoke.RemoveAt(i); continue; }
                float t = p.Life / p.MaxLife;
                p.Pos += p.Vel * dt;
                p.Pos.x += Mathf.Sin(p.Life * 0.9f + p.Phase) * dt * p.Size * 0.3f;
                p.Rt.anchoredPosition = p.Pos;
                float size = p.Size * (1f + t * 3.2f);
                p.Rt.sizeDelta = new Vector2(size, size);
                p.Rt.localRotation = Quaternion.Euler(0f, 0f, p.Phase * 30f + p.Life * 8f);
                float a = p.Alpha * Mathf.Clamp01(t * 6f) * (1f - t);
                p.Image.color = new Color(0.62f, 0.67f, 0.72f, a);
                _smoke[i] = p;
            }
        }

        // ------------------------------------------------------------------ weather

        private void SetWeather(string kind, Color accent)
        {
            _weatherAccent = accent;
            if (kind == _weatherKind) return;
            _weatherKind = kind ?? "";
            // Old particles finish their lives; new ones spawn with the new kind.
            for (int i = 0; i < _weather.Count; i++)
            {
                Particle p = _weather[i];
                p.MaxLife = Mathf.Min(p.MaxLife, p.Life + 0.8f);
                _weather[i] = p;
            }
        }

        private Color _weatherAccent = UiTheme.Accent;
        private float _spawnTimer;

        private int WeatherTarget()
        {
            int n;
            switch (_weatherKind)
            {
                case "snow": n = 110; break;
                case "embers": n = 34; break;
                case "birds": n = 6; break;
                case "motes": n = 40; break;
                default: n = 0; break;
            }
            return Tweens.ReduceMotion ? n / 3 : n;
        }

        private void UpdateWeather(float dt)
        {
            Rect r = _root.rect;
            float cw = Mathf.Max(1f, r.width), ch = Mathf.Max(1f, r.height);
            int alive = 0;
            foreach (Particle p in _weather) if (p.MaxLife - p.Life > 0.8f) alive++;
            _spawnTimer -= dt;
            if (alive < WeatherTarget() && _spawnTimer <= 0f)
            {
                _spawnTimer = _weatherKind == "birds" ? UnityEngine.Random.Range(1.5f, 4f) : 0.04f;
                SpawnWeather(cw, ch, _weather.Count == 0);
            }
            float speed = Tweens.ReduceMotion ? 0.5f : 1f;
            for (int i = _weather.Count - 1; i >= 0; i--)
            {
                Particle p = _weather[i];
                p.Life += dt;
                if (p.Life >= p.MaxLife) { Recycle(p.Image); _weather.RemoveAt(i); continue; }
                float t = p.Life / p.MaxLife;
                Vector2 sway = new Vector2(Mathf.Sin(p.Life * 1.3f + p.Phase), Mathf.Cos(p.Life * 0.9f + p.Phase)) * p.Size * 0.6f;
                p.Pos += p.Vel * dt * speed;
                p.Rt.anchoredPosition = p.Pos + sway;
                float fade = Mathf.Clamp01(t * 5f) * Mathf.Clamp01((1f - t) * 5f);
                float a = p.Alpha * fade;
                if (p.Rt.name == "ember") a *= 0.6f + 0.4f * Mathf.PerlinNoise(p.Life * 6f, p.Phase);
                if (p.Rt.name == "mote") a *= 0.55f + 0.45f * Mathf.Sin(p.Life * 2.1f + p.Phase);
                if (p.Rt.name == "bird")
                {
                    p.Image.sprite = Game.Sprites.Bird(((int)(p.Life * 7f + p.Phase)) % 2);
                }
                Color c = p.Image.color;
                c.a = a;
                p.Image.color = c;
                _weather[i] = p;
            }
        }

        private void SpawnWeather(float cw, float ch, bool scatter)
        {
            var p = new Particle { Phase = UnityEngine.Random.value * 10f };
            Image img;
            switch (_weatherKind)
            {
                case "snow":
                    img = Take(_weatherRoot, Game.Sprites.Flake);
                    img.rectTransform.name = "snow";
                    p.Size = UnityEngine.Random.Range(5f, 13f);
                    p.Pos = new Vector2(UnityEngine.Random.Range(-cw * 0.55f, cw * 0.55f), scatter ? UnityEngine.Random.Range(-ch * 0.5f, ch * 0.5f) : ch * 0.55f);
                    p.Vel = new Vector2(UnityEngine.Random.Range(8f, 30f), -UnityEngine.Random.Range(40f, 90f) * (p.Size / 9f));
                    p.MaxLife = ch * 1.2f / -p.Vel.y;
                    p.Alpha = UnityEngine.Random.Range(0.45f, 0.85f);
                    img.color = new Color(0.86f, 0.9f, 0.94f, 0f);
                    break;
                case "embers":
                    img = Take(_weatherRoot, Game.Sprites.Mote);
                    img.rectTransform.name = "ember";
                    p.Size = UnityEngine.Random.Range(5f, 11f);
                    p.Pos = new Vector2(UnityEngine.Random.Range(-cw * 0.2f, cw * 0.15f), -ch * 0.3f + UnityEngine.Random.Range(-40f, 40f));
                    p.Vel = new Vector2(UnityEngine.Random.Range(-14f, 26f), UnityEngine.Random.Range(40f, 85f));
                    p.MaxLife = UnityEngine.Random.Range(3f, 6f);
                    p.Alpha = UnityEngine.Random.Range(0.6f, 1f);
                    img.color = new Color(1f, 0.62f, 0.3f, 0f);
                    break;
                case "birds":
                    img = Take(_weatherRoot, Game.Sprites.Bird(0));
                    img.rectTransform.name = "bird";
                    p.Size = UnityEngine.Random.Range(18f, 30f);
                    bool left = UnityEngine.Random.value < 0.5f;
                    p.Pos = new Vector2(left ? -cw * 0.6f : cw * 0.6f, UnityEngine.Random.Range(ch * 0.05f, ch * 0.35f));
                    p.Vel = new Vector2((left ? 1f : -1f) * UnityEngine.Random.Range(70f, 120f), UnityEngine.Random.Range(-6f, 10f));
                    p.MaxLife = cw * 1.25f / Mathf.Abs(p.Vel.x);
                    p.Alpha = 0.8f;
                    img.rectTransform.localScale = new Vector3(left ? 1f : -1f, 1f, 1f);
                    img.color = new Color(0.12f, 0.1f, 0.12f, 0f);
                    break;
                default:
                    img = Take(_weatherRoot, Game.Sprites.Mote);
                    img.rectTransform.name = "mote";
                    p.Size = UnityEngine.Random.Range(4f, 10f);
                    p.Pos = new Vector2(UnityEngine.Random.Range(-cw * 0.5f, cw * 0.5f), UnityEngine.Random.Range(-ch * 0.5f, ch * 0.45f));
                    p.Vel = new Vector2(UnityEngine.Random.Range(-10f, 12f), UnityEngine.Random.Range(3f, 16f));
                    p.MaxLife = UnityEngine.Random.Range(5f, 10f);
                    p.Alpha = UnityEngine.Random.Range(0.25f, 0.6f);
                    Color c = _weatherAccent;
                    img.color = new Color(c.r, c.g, c.b, 0f);
                    break;
            }
            p.Rt = img.rectTransform;
            p.Image = img;
            p.Rt.sizeDelta = new Vector2(p.Size, p.Size);
            _weather.Add(p);
        }

        // ------------------------------------------------------------------ pooling

        private Image Take(RectTransform parent, Sprite sprite)
        {
            Image img;
            if (_pool.Count > 0)
            {
                img = _pool.Pop();
                img.rectTransform.SetParent(parent, false);
                img.gameObject.SetActive(true);
            }
            else
            {
                img = UiFactory.Image("Particle", parent, sprite, Color.clear);
            }
            img.sprite = sprite;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.anchoredPosition = Vector2.zero;
            return img;
        }

        private void Recycle(Image img)
        {
            if (img == null) return;
            img.gameObject.SetActive(false);
            img.rectTransform.SetParent(_root, false);
            _pool.Push(img);
        }
    }
}
