using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>The story as written in story.json: chapters told as the railway grows.</summary>
    [Serializable]
    public class StoryDefinition
    {
        public string title = "";
        /// <summary>The people of the story, listed in the journal once their chapter has been told.</summary>
        public List<StoryCastMember> cast = new List<StoryCastMember>();
        public List<StoryChapter> chapters = new List<StoryChapter>();
    }

    [Serializable]
    public class StoryCastMember
    {
        public string name;
        public string role;
        public string bio;
        /// <summary>The chapter in which the player meets them.</summary>
        public string chapter;
    }

    /// <summary>
    /// One chapter. It is told (as a short illustrated cutscene) the first time its trigger is met
    /// and can be replayed from the journal afterwards.
    /// </summary>
    [Serializable]
    public class StoryChapter
    {
        public string id;
        /// <summary>"Prologue", "Chapter II" …</summary>
        public string kicker;
        public string title;
        /// <summary>start, stations, continents, regions, research, earned, upgrades, lines, wonders, cityLevel.</summary>
        public string trigger = "start";
        public double value;
        /// <summary>Research id for the "research" trigger.</summary>
        public string key;
        /// <summary>One line shown in the journal and on the chapter card.</summary>
        public string summary;
        public List<StoryPage> pages = new List<StoryPage>();
        /// <summary>A gift from the story (money) paid once when the chapter is first told.</summary>
        public double rewardMinutesOfIncome;
    }

    [Serializable]
    public class StoryPage
    {
        /// <summary>Illustration to paint behind the text (see the scene list in the cutscene painter).</summary>
        public string scene;
        public string speaker;
        public string text;
    }
}
