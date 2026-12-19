using TransitEmpire.Simulation;
using UnityEngine;

namespace TransitEmpire.Game
{
    /// <summary>
    /// Tells the story at quiet moments: when a chapter's moment in the railway's growth has come and
    /// nothing else is on screen (no dialog, panel, camera flight or tutorial step), it plays the
    /// chapter's scene, pays the chapter's gift and files it in the journal. The prologue plays first
    /// of all, before the tutorial.
    /// </summary>
    public sealed class StoryDirector : MonoBehaviour
    {
        private float _quiet, _check;
        private bool _caughtUpShown;

        /// <summary>True while the story has the screen, or the prologue is still to be told.</summary>
        public static bool HoldsTutorial
        {
            get
            {
                if (CutscenePlayer.IsPlaying) return true;
                GameSimulation sim = Game.Sim;
                if (sim == null || Game.Settings == null || !Game.Settings.storyAutoplay) return false;
                StoryChapter next = sim.Story.NextDue(sim);
                return next != null && next.trigger == "start";
            }
        }

        /// <summary>Raised when a chapter has been added to the journal (the HUD shows a dot).</summary>
        public static event System.Action ChapterFiled;

        private void Update()
        {
            GameSimulation sim = Game.Sim;
            if (sim == null || Game.Views == null || Game.Ui == null || Game.Ui.Hud == null || CutscenePlayer.IsPlaying) { _quiet = 0f; return; }
            bool busy = Game.Views.Transitioning || Game.Ui.HasModal;
            if (busy) { _quiet = 0f; return; }
            _quiet += Time.unscaledDeltaTime;
            _check -= Time.unscaledDeltaTime;
            if (_check > 0f) return;
            _check = 0.5f;

            StoryChapter next = sim.Story.NextDue(sim);
            if (next == null) return;
            bool prologue = next.trigger == "start";
            if (!prologue && Game.Ui.Tutorial != null && Game.Ui.Tutorial.Active) return;
            if (_quiet < (prologue ? 1.2f : 3f)) return;
            Tell(next);
        }

        private void Tell(StoryChapter chapter)
        {
            GameSimulation sim = Game.Sim;
            double gift = sim.Story.MarkTold(chapter, sim);
            Game.Session.SaveNow();
            if (Game.Settings.storyAutoplay && CutscenePlayer.Play(chapter, () => Filed(chapter, gift, true)) != null) return;
            Filed(chapter, gift, false);
        }

        private void Filed(StoryChapter chapter, double gift, bool played)
        {
            GameSimulation sim = Game.Sim;
            if (sim == null) return;
            string body = played ? "" : chapter.summary + " ";
            if (gift > 0) body += "A gift from the story: " + NumberFormat.Money(gift) + ".";
            if (!played) body += " Read it in the journal.";
            Game.Ui.Toasts.Show("book", $"{chapter.kicker} \u00B7 {chapter.title}", body.Trim(), UiTheme.Accent, played ? 5f : 7f);
            if (gift > 0) Game.Audio?.Play("coin", 0.8f);
            ChapterFiled?.Invoke();

            if (!_caughtUpShown && sim.Story.CaughtUp > 0)
            {
                _caughtUpShown = true;
                int n = sim.Story.CaughtUp;
                Game.Ui.Toasts.Show("book", "Your journal", $"Your railway has already lived through {n} chapter{(n == 1 ? "" : "s")} of {sim.Story.Title}. They are waiting in the journal.", UiTheme.Moonlight, 8f);
            }
        }
    }
}
