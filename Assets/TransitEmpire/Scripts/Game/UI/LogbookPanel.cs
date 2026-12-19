using System.Collections.Generic;
using TMPro;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;
using PImage = TransitEmpire.Procedural.Image;

namespace TransitEmpire.Game
{
    /// <summary>
    /// The trainspotter's logbook: every train class of the opened countries (seen ones drawn in
    /// their livery, the rest as silhouettes) and the station buildings the railway has owned.
    /// Countries not reached yet stay a single quiet line.
    /// </summary>
    public sealed class LogbookPanel : SidePanel
    {
        private static readonly string[] GenerationNames = { "Steam", "Diesel", "Electric", "Streamliners", "Maglev" };
        private const float ThumbScale = 0.62f;
        private readonly Dictionary<int, Texture2D> _thumbs = new Dictionary<int, Texture2D>();
        private readonly Queue<(RawImage image, TrainClass cls)> _pending = new Queue<(RawImage, TrainClass)>();

        public static LogbookPanel Create(Transform host)
        {
            LogbookPanel p = host.gameObject.AddComponent<LogbookPanel>();
            p.BuildShell("Logbook", "binoculars");
            return p;
        }

        protected override void Refresh()
        {
            ClearContent();
            _pending.Clear();
            GameSimulation sim = Game.Sim;
            Logbook log = sim.Logbook;
            Subtitle.text = $"{log.TrainCount} of {sim.TrainClasses.All.Count} train classes  \u00B7  {log.StationCount} of {StationCatalog.Count} stations  \u00B7  +{Mathf.RoundToInt(log.FareBonus * 100f)}% fares";
            Subtitle.color = UiTheme.TextMuted;

            Teaser($"Every ten train classes or station buildings in the logbook add 1% to every fare: enthusiasts travel a long way to see them.");

            // Train classes: the opened countries, home last.
            var regions = new List<int>(sim.Exploration.UnlockedRegions);
            regions.Sort((a, b) => a == 0 ? 1 : b == 0 ? -1 : b.CompareTo(a));
            int fleet = sim.Research.TrainModelLevel;
            foreach (int r in regions)
            {
                Region region = sim.World.Regions[r];
                IReadOnlyList<TrainClass> classes = sim.TrainClasses.OfRegion(r);
                if (classes.Count == 0) continue;
                int seen = 0;
                foreach (TrainClass c in classes) if (log.HasTrain(c.Id)) seen++;
                Section($"{(r == 0 ? "Home" : region.Name)} \u00B7 {classes[0].Railway} \u00B7 {seen}/{classes.Count}");
                foreach (TrainClass c in classes) CreateTrain(c, log.HasTrain(c.Id), fleet);
            }
            int hidden = sim.TrainClasses.All.Count;
            foreach (int r in regions) hidden -= sim.TrainClasses.OfRegion(r).Count;
            if (hidden > 0) Teaser($"{hidden} more train classes run in countries you have not reached yet.");

            // Station buildings owned (and how many kinds there are still to build).
            Section($"Station buildings \u00B7 {log.StationCount}/{StationCatalog.Count}");
            var owned = new List<StationType>();
            foreach (StationType t in StationCatalog.All()) if (log.HasStation(t.Id)) owned.Add(t);
            foreach (StationType t in owned) CreateStation(t);
            Teaser("Stations are rebuilt grander as their cities grow, and every country builds in its own manner.");
        }

        private void CreateTrain(TrainClass c, bool seen, int fleet)
        {
            Image panel = UiFactory.Panel("Class", Content, seen ? UiTheme.PanelRaised : new Color(1f, 1f, 1f, 0.025f), false);
            RectTransform rt = (RectTransform)panel.transform.parent;
            Height(rt, seen ? 150f : 104f);

            RectTransform pic = UiFactory.Rect("Picture", rt);
            float w = TrainArt.LocomotiveLength(c) * ThumbScale, h = TrainArt.Height * ThumbScale;
            pic.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(w, h));
            var raw = pic.gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            // Pictures are painted a few per frame so opening a long logbook never stalls.
            if (_thumbs.TryGetValue(c.Id, out Texture2D cached) && cached != null) raw.texture = cached;
            else { raw.enabled = false; _pending.Enqueue((raw, c)); }
            // Unseen classes are silhouettes: you know the shape, not the paint.
            raw.color = seen ? Color.white : new Color(0.05f, 0.07f, 0.09f, 0.9f);

            float textX = 18f + Mathf.Max(w, 150f) + 16f, textW = Width - textX - 40f;
            TextMeshProUGUI name = UiFactory.Text("Name", rt, seen ? c.FullName : "Unrecorded class", 23f, FontWeight.SemiBold, seen ? UiTheme.Text : UiTheme.TextMuted);
            name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(textX, -14f), new Vector2(textW, 30f));
            string kind = c.Kind + (c.Generation == 0 ? $"  \u00B7  {c.WheelArrangement}" : "");
            TextMeshProUGUI k = UiFactory.Caption("Kind", rt, kind, 16f, seen ? UiTheme.Accent : UiTheme.TextMuted);
            k.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(textX, -46f), new Vector2(textW, 22f));
            string detail = seen
                ? $"{c.TopSpeed} km/h  \u00B7  {c.SeatsPerCar} seats a car"
                : c.Generation > fleet ? $"Runs once your fleet reaches {GenerationNames[c.Generation].ToLowerInvariant()}." : "Not seen on your lines yet.";
            TextMeshProUGUI d = UiFactory.Text("Detail", rt, detail, 19f, FontWeight.Regular, UiTheme.TextSecondary);
            d.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(textX, -70f), new Vector2(textW, 26f));
            if (!seen) return;
            TextMeshProUGUI desc = UiFactory.Text("Description", rt, c.Description, 18f, FontWeight.Regular, UiTheme.TextMuted);
            desc.textWrappingMode = TextWrappingModes.Normal;
            desc.fontStyle = FontStyles.Italic;
            desc.alignment = TextAlignmentOptions.TopLeft;
            desc.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -100f), new Vector2(Width - 76f, 46f));
        }

        private void CreateStation(StationType t)
        {
            Image panel = UiFactory.Panel("Station", Content, UiTheme.PanelRaised, false);
            RectTransform rt = (RectTransform)panel.transform.parent;
            Height(rt, 112f);
            Image icon = UiFactory.Icon("Icon", rt, "station", 40f, UiTheme.Accent);
            icon.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -20f), new Vector2(40f, 40f));
            TextMeshProUGUI name = UiFactory.Text("Name", rt, t.Name, 23f, FontWeight.SemiBold);
            name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(88f, -14f), new Vector2(Width - 140f, 30f));
            TextMeshProUGUI desc = UiFactory.Text("Description", rt, t.Description, 18f, FontWeight.Regular, UiTheme.TextMuted);
            desc.textWrappingMode = TextWrappingModes.Normal;
            desc.alignment = TextAlignmentOptions.TopLeft;
            desc.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(88f, -48f), new Vector2(Width - 140f, 60f));
        }

        protected override void Tick()
        {
            // A few milliseconds of painting per frame (at least one picture), so scrolling stays smooth.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int n = 0; _pending.Count > 0 && (n == 0 || clock.Elapsed.TotalMilliseconds < 6.0); n++)
            {
                (RawImage image, TrainClass cls) = _pending.Dequeue();
                if (image == null) continue;
                image.texture = Thumb(cls);
                image.enabled = true;
            }
        }

        private Texture2D Thumb(TrainClass c)
        {
            if (_thumbs.TryGetValue(c.Id, out Texture2D t) && t != null) return t;
            // Painted at full size, kept at the size shown (a whole atlas of classes stays small in memory).
            PImage full = TrainArt.Locomotive(c);
            int w = Mathf.Max(1, Mathf.RoundToInt(full.Width * ThumbScale)), h = Mathf.Max(1, Mathf.RoundToInt(full.Height * ThumbScale));
            var small = new PImage(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    small.Pixels[y * w + x] = full.Sample((x + 0.5f) / w, (y + 0.5f) / h);
            t = Game.Sprites.ToTexture(small, "logbook_" + c.Id);
            _thumbs[c.Id] = t;
            return t;
        }
    }
}
