using System;
using System.Collections.Generic;
using System.Linq;
using TransitEmpire.Procedural;
using TransitEmpire.Simulation;

namespace TransitEmpire.Verify
{
    /// <summary>National works, the story, and the bug fixes that came with them.</summary>
    public static class ContentTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);

        public static void Register(List<(string, Action)> t)
        {
            t.Add(("National works: hidden until the country opens, local in effect", NationalWorks));
            t.Add(("Story: data is complete and chapters are told in order", StoryData));
            t.Add(("Story: older saves catch up without replaying everything", StoryCatchUp));
            t.Add(("Landmark and research traveller bonuses really apply", TravellerBonuses));
            t.Add(("Train classes: hundreds, unique, drawn and tied to their country", TrainClasses));
            t.Add(("Logbook: records classes and stations, persists and pays a fare bonus", LogbookRecords));
            t.Add(("Station types: hundreds, stable keys, grade follows the city", StationTypes));
        }

        private static void TrainClasses()
        {
            GameData d = TestData.Load();
            var sim = GameSimulation.NewGame(d, 777, Now);
            TrainCatalog cat = sim.TrainClasses;
            Assert.True(cat.All.Count >= 400, $"Hundreds of classes ({cat.All.Count})");
            Assert.Equal(15, cat.OfRegion(0).Count, "The home company builds three families per generation");
            var ids = new HashSet<int>();
            foreach (TrainClass c in cat.All)
            {
                Assert.True(ids.Add(c.Id), $"Class id {c.Id} unique");
                Assert.True(cat.Get(c.Id) == c, "Lookup by id");
                Assert.True(!string.IsNullOrEmpty(c.Name) && !string.IsNullOrEmpty(c.Code) && !string.IsNullOrEmpty(c.Description) && !c.Description.Contains("{"), $"{c.Id} is named and described");
                if (c.Generation == 0) Assert.True(c.Driving >= 4 && c.WheelArrangement.Length >= 5, $"{c.FullName} has a wheel arrangement");
            }
            for (int r = 0; r < sim.World.Regions.Count; r++)
            {
                IReadOnlyList<TrainClass> own = cat.OfRegion(r);
                Assert.True(own.Count >= 10, $"Country {r} has its own fleet");
                Assert.True(own.Select(c => c.FullName).Distinct().Count() == own.Count, $"Country {r}: no two classes share a name");
                for (int g = 0; g < TrainCatalog.Generations; g++) Assert.True(own.Any(c => c.Generation == g), $"Country {r} builds generation {g}");
            }
            // Trains run as classes of their line's country, mostly of the current generation.
            int heritage = 0, total = 0;
            for (int id = 0; id < 2000; id++)
            {
                TrainClass c = cat.ClassFor(id, 3, 2);
                Assert.True(c.Region == 3 && c.Generation <= 2, "Class from the line's country, never from the future");
                total++;
                if (c.Generation < 2) heritage++;
            }
            Assert.True(heritage > total * 0.12f && heritage < total * 0.3f, $"About one train in five is a heritage class ({heritage}/{total})");
            Assert.True(cat.ClassFor(5, 0, 0).Generation == 0, "Steam only at the start");
            // Every class draws.
            var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (TrainClass c in cat.All)
            {
                Image loco = TrainArt.Locomotive(c), car = TrainArt.Carriage(c);
                Assert.True(Coverage(loco) > 0.18f && Coverage(car) > 0.18f, $"{c.FullName} is drawn");
                Assert.Equal(TrainArt.LocomotiveLength(c), loco.Width, "Engine width matches its layout length");
            }
            Console.WriteLine($"        {cat.All.Count} classes drawn in {sw.ElapsedMilliseconds} ms");
        }

        private static float Coverage(Image img)
        {
            int n = 0;
            foreach (Rgba p in img.Pixels) if (p.a > 0.5f) n++;
            return n / (float)img.Pixels.Length;
        }

        private static void LogbookRecords()
        {
            GameData d = TestData.Load();
            var sim = GameSimulation.NewGame(d, 778, Now);
            for (int i = 0; i < 6; i++) { sim.GrantMoney(sim.NextExplorationCost); sim.TryExplore(out _); }
            int logged = 0;
            sim.Logbook.Logged += (trains, stations) => logged += trains.Count + stations.Count;
            float fareBefore = sim.Modifiers.Evaluate(Stats.Fare, sim.Network.Stations[0], 1f);
            sim.FastForward(10f);
            Assert.True(sim.Logbook.TrainCount >= 1 && sim.Logbook.StationCount >= 1, $"Running trains and standing stations are logged ({sim.Logbook.TrainCount}, {sim.Logbook.StationCount})");
            Assert.Equal(sim.Logbook.TrainCount + sim.Logbook.StationCount, logged, "Each entry is announced once");
            foreach (Train t in sim.Trains.Trains) Assert.True(sim.Logbook.HasTrain(sim.ClassOf(t).Id), "Every running class is in the book");
            int entries = sim.Logbook.TrainCount / 10 + sim.Logbook.StationCount / 10;
            float fareAfter = sim.Modifiers.Evaluate(Stats.Fare, sim.Network.Stations[0], 1f);
            Assert.True(Math.Abs(fareAfter / fareBefore - (1f + 0.01f * entries)) < 1e-4f, $"Fare bonus of 1% per ten entries ({fareBefore} → {fareAfter})");
            GameSimulation loaded = GameSimulation.Load(d, SaveSerializer.Deserialize(SaveSerializer.Serialize(sim.CreateSave(Now))), Now, out _);
            Assert.Equal(sim.Logbook.TrainCount, loaded.Logbook.TrainCount, "Logged trains persist");
            Assert.Equal(sim.Logbook.StationCount, loaded.Logbook.StationCount, "Logged stations persist");
            foreach (Station s in sim.Network.Stations) Assert.Equal(sim.StationTypeOf(s).Id, loaded.StationTypeOf(loaded.Network.Stations[s.Id]).Id, "A station keeps its building after loading");
        }

        private static void StationTypes()
        {
            var keys = new HashSet<int>();
            foreach (StationType t in StationCatalog.All())
            {
                Assert.True(keys.Add(t.Id), $"Station type key {t.Id} unique");
                StationType back = StationCatalog.FromKey(t.Id);
                Assert.True(back != null && back.Name == t.Name, "Keys round-trip");
                Assert.True(!string.IsNullOrEmpty(t.Description), "Described");
            }
            Assert.True(keys.Count >= 250, $"Hundreds of station types ({keys.Count})");
            Assert.Equal(0, StationCatalog.GradeFor(1), "Small towns get a wayside station");
            Assert.Equal(3, StationCatalog.GradeFor(10), "Great cities a grand one");
            // Every archetype is reachable from some theme.
            var used = new HashSet<int>();
            string[] themes = { "rural", "coastal", "industrial", "cultural", "capital", "commercial", "technology", "frontier" };
            SiteFeature[] feats = { SiteFeature.Plains, SiteFeature.Coastal | SiteFeature.River, SiteFeature.Mountain | SiteFeature.Forest };
            foreach (string th in themes) foreach (SiteFeature f in feats) for (int seed = 0; seed < 40; seed++) used.Add(StationCatalog.ArchetypeFor(th, f, seed));
            Assert.Equal(StationCatalog.Archetypes, used.Count, "Every architecture appears somewhere");
        }

        /// <summary>Plays until the first foreign country can be opened, and opens it.</summary>
        private static GameSimulation AbroadGame(out GameData d)
        {
            d = TestData.Load();
            var sim = GameSimulation.NewGame(d, 8642, Now);
            int guard = 0;
            while (!sim.RegionRequirementMet(1) && guard++ < 400)
            {
                int next = sim.NextContinent;
                if (next >= 0 && sim.ContinentRequirementMet(next))
                {
                    sim.GrantMoney(sim.Exploration.ContinentCost(next));
                    sim.TryOpenContinent(next, out _);
                    continue;
                }
                sim.GrantMoney(sim.NextExplorationCost);
                if (!sim.TryExplore(out _)) break;
            }
            sim.GrantMoney(sim.RegionCost(1));
            Assert.True(sim.TryOpenRegion(1, out _), "Country 1 opens");
            return sim;
        }

        private static void NationalWorks()
        {
            GameSimulation sim = AbroadGame(out GameData d);
            CountryWorks works = sim.Works;
            Assert.True(works.All.Count >= 6 * (sim.World.Regions.Count - 1), $"Every country has works ({works.All.Count})");
            foreach (Region r in sim.World.Regions.Skip(1))
            {
                List<CountryWork> own = works.OfRegion(r.Id).ToList();
                Assert.True(own.Count >= 6, $"{r.Name} has at least six works");
                Assert.True(own.Count(w => w.IsWonder) == 1, $"{r.Name} has one wonder");
                Assert.True(own.All(w => !w.Name.Contains("{")), "Names are filled in");
            }
            var ids = new HashSet<string>();
            foreach (CountryWork w in works.All) Assert.True(ids.Add(w.Id), "Work ids are unique");

            // Countries not reached: not available, cannot be bought.
            CountryWork far = works.OfRegion(2).First();
            Assert.True(!works.IsAvailable(far), "Works of a closed country are hidden");
            sim.GrantMoney(works.Cost(far) * 10);
            Assert.True(!sim.TryPurchaseCountryWork(far.Id), "Works of a closed country cannot be bought");

            // A demand work in country 1 helps its stations and nobody else's.
            CountryWork demandWork = works.OfRegion(1).FirstOrDefault(w => !w.IsWonder && w.Effects.Any(e => e.stat == Stats.Demand));
            if (demandWork == null)
            {
                // Not every culture has one; use any work and a stat it changes.
                demandWork = works.OfRegion(1).First(w => !w.IsWonder && w.Effects.Any(e => e.mode != "add"));
            }
            string stat = demandWork.Effects.First(e => e.mode != "add").stat;
            Station home = sim.Network.Stations[0];
            Station abroad = sim.Network.Stations.First(s => sim.World.Continents[s.ContinentId].RegionId == 1);
            float homeBefore = sim.Modifiers.EvaluateUpgradesOnly(stat, home, 1f);
            float abroadBefore = sim.Modifiers.EvaluateUpgradesOnly(stat, abroad, 1f);
            Assert.True(works.IsAvailable(demandWork), "Works of an opened country are available");
            double money = sim.Money;
            sim.GrantMoney(works.Cost(demandWork));
            Assert.True(sim.TryPurchaseCountryWork(demandWork.Id), "A work can be bought once its country is open");
            Assert.Equal(1, works.Level(demandWork), "Level rises");
            float homeAfter = sim.Modifiers.EvaluateUpgradesOnly(stat, home, 1f);
            float abroadAfter = sim.Modifiers.EvaluateUpgradesOnly(stat, abroad, 1f);
            Assert.True(Math.Abs(homeAfter - homeBefore) < 1e-5f, $"A work abroad does not change home ({stat})");
            Assert.True(abroadAfter > abroadBefore, $"A work changes its own country ({stat}: {abroadBefore} → {abroadAfter})");
            Assert.True(works.Cost(demandWork) > works.All.First(w => w.Id == demandWork.Id).BaseCost, "The next level costs more");

            // The wonder reaches everyone.
            CountryWork wonder = works.OfRegion(1).First(w => w.IsWonder);
            string wonderStat = wonder.Effects.First(e => e.mode != "add").stat;
            float before = sim.Modifiers.EvaluateUpgradesOnly(wonderStat, home, 1f);
            sim.GrantMoney(works.Cost(wonder));
            Assert.True(sim.TryPurchaseCountryWork(wonder.Id), "The wonder can be built");
            Assert.True(sim.Modifiers.EvaluateUpgradesOnly(wonderStat, home, 1f) > before, "A wonder helps stations at home too");
            Assert.True(!sim.TryPurchaseCountryWork(wonder.Id), "A wonder is built once");
            Assert.Equal(1, works.WondersBuilt, "Wonder counted");

            // Saved and restored.
            var loaded = GameSimulation.Load(d, SaveSerializer.Deserialize(SaveSerializer.Serialize(sim.CreateSave(Now))), Now, out _);
            Assert.Equal(1, loaded.Works.Level(loaded.Works.Get(demandWork.Id)), "Work level persists");
            Assert.Equal(1, loaded.Works.WondersBuilt, "Wonder persists");

            // Country-locked company upgrades stay out of sight at home.
            var fresh = GameSimulation.NewGame(d, 1, Now);
            UpgradeDefinition metro = d.Upgrade("metro_interchange");
            Assert.True(!fresh.CountryRequirementMet(metro), "Late upgrades are hidden at home");
            Assert.True(sim.CountryRequirementMet(metro), "…and appear with the first foreign country");
            Assert.True(!fresh.Works.IsAvailable(fresh.Works.OfRegion(1).First()), "No foreign works at home");
            Assert.True(fresh.Works.IsAvailable(fresh.Works.OfRegion(0).First()), "Home has works of its own");
        }

        private static void StoryData()
        {
            GameData d = TestData.Load();
            StoryDefinition story = d.Story;
            Assert.True(story.chapters.Count >= 12, "A full story");
            var ids = new HashSet<string>();
            var scenes = new HashSet<string>(CutscenePainter.Scenes);
            var lastValue = new Dictionary<string, double>();
            foreach (StoryChapter c in story.chapters)
            {
                Assert.True(ids.Add(c.id), $"Chapter id {c.id} unique");
                Assert.True(!string.IsNullOrEmpty(c.title) && !string.IsNullOrEmpty(c.kicker) && !string.IsNullOrEmpty(c.summary), $"{c.id} has title, kicker and summary");
                Assert.True(c.pages.Count >= 2, $"{c.id} has pages");
                foreach (StoryPage p in c.pages)
                {
                    Assert.True(scenes.Contains(p.scene), $"{c.id}: scene '{p.scene}' can be painted");
                    Assert.True(!string.IsNullOrEmpty(p.text) && p.text.Length <= 220, $"{c.id}: page text fits the screen");
                }
                Assert.True(new[] { "start", "stations", "continents", "regions", "research", "earned", "upgrades", "lines", "wonders" }.Contains(c.trigger), $"{c.id}: trigger known");
                if (c.trigger == "research") Assert.True(d.ResearchIndex(c.key) >= 0, $"{c.id}: research {c.key} exists");
                if (lastValue.TryGetValue(c.trigger, out double last)) Assert.True(c.value > last, $"{c.id}: chapters of one kind come in order");
                lastValue[c.trigger] = c.value;
            }
            Assert.Equal("start", story.chapters[0].trigger, "The story opens with the prologue");
            Assert.True(story.cast.Count >= 5, "The story has a cast");
            foreach (StoryCastMember m in story.cast)
            {
                Assert.True(ids.Contains(m.chapter), $"{m.name} is met in an existing chapter");
                Assert.True(!string.IsNullOrEmpty(m.role) && !string.IsNullOrEmpty(m.bio), $"{m.name} has a role and a line about them");
            }
            foreach (StoryChapter c in story.chapters)
                Assert.True(!string.IsNullOrEmpty(StorySystem.Hint(c, d)) && !StorySystem.Hint(c, d).Contains("Keep building"), $"{c.id}: the journal can say how to reach it");

            var sim = GameSimulation.NewGame(d, 4321, Now);
            Assert.Equal("prologue", sim.Story.NextDue(sim)?.id, "A new game opens with the prologue");
            sim.Story.MarkTold(sim.Story.NextDue(sim), sim);
            Assert.True(sim.Story.NextDue(sim) == null, "Nothing more until the railway grows");
            sim.GrantMoney(sim.NextExplorationCost);
            sim.TryExplore(out _);
            StoryChapter next = sim.Story.NextDue(sim);
            Assert.Equal("two_lamps", next?.id, "Chapter I follows the first line");
            double money = sim.Money;
            double gift = sim.Story.MarkTold(next, sim);
            Assert.True(gift > 0 && sim.Money > money, "Chapters bring a small gift");
            Assert.Equal(0.0, sim.Story.MarkTold(next, sim), "…once");
            var loaded = GameSimulation.Load(d, SaveSerializer.Deserialize(SaveSerializer.Serialize(sim.CreateSave(Now))), Now, out _);
            Assert.True(loaded.Story.IsTold("two_lamps") && loaded.Story.NextDue(loaded) == null, "Told chapters persist");
        }

        private static void StoryCatchUp()
        {
            GameData d = TestData.Load();
            var sim = GameSimulation.NewGame(d, 999, Now);
            for (int i = 0; i < 11; i++) { sim.GrantMoney(sim.NextExplorationCost); sim.TryExplore(out _); }
            SaveData save = sim.CreateSave(Now);
            save.storyTold = null; // exactly what a save from before the story looks like
            string json = SaveSerializer.Serialize(save);
            Assert.True(!json.Contains("storyTold"), "Old-format save prepared");
            GameSimulation loaded = GameSimulation.Load(d, SaveSerializer.Deserialize(json), Now, out _);
            Assert.Equal("prologue", loaded.Story.NextDue(loaded)?.id, "Old saves still see the prologue first");
            Assert.True(loaded.Story.CaughtUp >= 3, $"Chapters already earned go to the journal ({loaded.Story.CaughtUp})");
            Assert.True(loaded.Story.IsTold("two_lamps") && loaded.Story.IsTold("passengers"), "…without being replayed");
            loaded.Story.MarkTold(loaded.Story.NextDue(loaded), loaded);
            Assert.True(loaded.Story.NextDue(loaded) == null, "Then the story continues from where the railway stands");
        }

        private static void TravellerBonuses()
        {
            GameData d = TestData.Load();
            var sim = GameSimulation.NewGame(d, 555, Now);
            Station s = sim.Network.Stations[0];
            float before = sim.Modifiers.Evaluate(Stats.TypePrefix + "tourist", s, 1f);
            sim.GrantMoney(1e9);
            ProgressionTests.CompleteResearch(sim, "tourism_board");
            float board = sim.Modifiers.Evaluate(Stats.TypePrefix + "tourist", s, 1f);
            Assert.True(board > before, $"The tourism board draws tourists ({before} → {board})");
            before = board;
            Assert.True(sim.TryPurchaseUpgrade("lm_museum", s.Id), "Museum built");
            float after = sim.Modifiers.Evaluate(Stats.TypePrefix + "tourist", s, 1f);
            Assert.True(after > before * 1.5f, $"The museum draws tourists ({before} → {after})");
            // The spawn mix uses the same evaluation.
            int tourists = 0, total = 0;
            for (int i = 0; i < 3000; i++) sim.Tick(0.1f);
            foreach (List<PassengerGroup> queue in s.Queues)
                foreach (PassengerGroup g in queue)
                {
                    if (g.Origin != s.Id) continue;
                    total += g.Count;
                    if (d.PassengerTypes[g.Type].id == "tourist") tourists += g.Count;
                }
            Assert.True(total == 0 || tourists > 0, "Tourists actually appear");
        }
    }
}
