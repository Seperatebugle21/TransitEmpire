using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>
    /// The journal: every chapter of the story told so far (each can be played again), a line about
    /// what brings the next one, and the people the railway has met along the way.
    /// </summary>
    public sealed class JournalPanel : SidePanel
    {
        public static JournalPanel Create(Transform host)
        {
            JournalPanel p = host.gameObject.AddComponent<JournalPanel>();
            p.BuildShell("Journal", "book");
            return p;
        }

        protected override void Refresh()
        {
            ClearContent();
            GameSimulation sim = Game.Sim;
            StorySystem story = sim.Story;
            int told = 0;
            foreach (StoryChapter c in story.Chapters) if (story.IsTold(c.id)) told++;
            Subtitle.text = $"{story.Title}  \u00B7  {told} of {story.Chapters.Count} chapters";
            Subtitle.color = UiTheme.TextMuted;

            // The logbook lives in the journal too.
            Image card = UiFactory.Panel("Logbook", Content, UiTheme.PanelRaised, false);
            RectTransform crt = (RectTransform)card.transform.parent;
            Height(crt, 120f);
            Image bin = UiFactory.Icon("Icon", crt, "binoculars", 44f, UiTheme.Accent);
            bin.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(44f, 44f));
            TextMeshProUGUI lt = UiFactory.Text("Title", crt, "Trainspotter's logbook", 27f, FontWeight.SemiBold);
            lt.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(92f, -22f), new Vector2(Width - 330f, 36f));
            Logbook log = sim.Logbook;
            TextMeshProUGUI ls = UiFactory.Text("Count", crt, $"{log.TrainCount} train classes · {log.StationCount} stations · +{Mathf.RoundToInt(log.FareBonus * 100f)}% fares", 20f, FontWeight.Regular, UiTheme.TextMuted);
            ls.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(92f, -62f), new Vector2(Width - 330f, 30f));
            UiButton open = UiFactory.Button("Open", crt, "Open", null, ButtonStyle.Secondary, () => Game.Ui.Hud.LogbookPanel.Open());
            ((RectTransform)open.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(150f, 72f));
            TextScale.Size(open.Label, 24f);

            Section("The story so far");
            StoryChapter next = null;
            int hidden = 0;
            for (int i = 0; i < story.Chapters.Count; i++)
            {
                StoryChapter c = story.Chapters[i];
                if (story.IsTold(c.id)) CreateChapter(c);
                else if (next == null) next = c;
                else hidden++;
            }
            if (next != null)
            {
                string more = hidden > 0 ? $"  {hidden} more chapter{(hidden == 1 ? "" : "s")} after that." : "";
                Teaser($"Next: {next.kicker}. {StorySystem.Hint(next, sim.Data)}.{more}");
            }

            bool anyone = false;
            foreach (StoryCastMember m in story.Cast)
            {
                if (!story.IsTold(m.chapter)) continue;
                if (!anyone) { Section("People of the line"); anyone = true; }
                CreatePerson(m);
            }
        }

        private void CreateChapter(StoryChapter c)
        {
            Image panel = UiFactory.Panel("Chapter", Content, UiTheme.PanelRaised, false);
            RectTransform rt = (RectTransform)panel.transform.parent;
            Height(rt, 176f);

            TextMeshProUGUI kicker = UiFactory.Caption("Kicker", rt, c.kicker ?? "", 18f, UiTheme.Accent);
            kicker.characterSpacing = 6f;
            kicker.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -20f), new Vector2(Width - 260f, 26f));
            TextMeshProUGUI title = UiFactory.Text("Title", rt, c.title ?? "", 30f, FontWeight.SemiBold);
            title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -48f), new Vector2(Width - 260f, 40f));
            TextMeshProUGUI summary = UiFactory.Text("Summary", rt, c.summary ?? "", 21f, FontWeight.Regular, UiTheme.TextSecondary);
            summary.textWrappingMode = TextWrappingModes.Normal;
            summary.overflowMode = TextOverflowModes.Ellipsis;
            summary.fontStyle = FontStyles.Italic;
            summary.alignment = TextAlignmentOptions.TopLeft;
            summary.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -94f), new Vector2(Width - 260f, 64f));

            UiButton read = UiFactory.Button("Read", rt, "Read", "play", ButtonStyle.Secondary, () => CutscenePlayer.Play(c, null));
            ((RectTransform)read.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(170f, 72f));
            TextScale.Size(read.Label, 24f);
            read.Sound = "page";
        }

        private void CreatePerson(StoryCastMember m)
        {
            Image panel = UiFactory.Panel("Person", Content, new Color(1f, 1f, 1f, 0.03f), false);
            RectTransform rt = (RectTransform)panel.transform.parent;
            Height(rt, 132f);
            Image lamp = UiFactory.Image("Lamp", rt, Game.Sprites.Glow, UiTheme.Accent.WithAlpha(0.75f));
            lamp.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(50f, -40f), new Vector2(48f, 48f));
            TextMeshProUGUI n = UiFactory.Text("Name", rt, m.name, 26f, FontWeight.SemiBold);
            n.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(96f, -16f), new Vector2(Width - 170f, 34f));
            TextMeshProUGUI r = UiFactory.Caption("Role", rt, m.role ?? "", 17f, UiTheme.Accent);
            r.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(96f, -50f), new Vector2(Width - 170f, 24f));
            TextMeshProUGUI b = UiFactory.Text("Bio", rt, m.bio ?? "", 20f, FontWeight.Regular, UiTheme.TextMuted);
            b.textWrappingMode = TextWrappingModes.Normal;
            b.alignment = TextAlignmentOptions.TopLeft;
            b.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(96f, -78f), new Vector2(Width - 170f, 50f));
        }
    }
}
