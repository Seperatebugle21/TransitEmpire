using System;
using System.Collections.Generic;
using TransitEmpire.Simulation;

namespace TransitEmpire.Verify
{
    /// <summary>
    /// Offline earnings: the save timestamp must survive a save/load round trip exactly (in any
    /// time zone), a quick close-and-reopen pays nothing, and time spent in the background is paid
    /// once, never twice.
    /// </summary>
    public static class OfflineTests
    {
        public static void Register(List<(string, Action)> t)
        {
            t.Add(("Offline: save timestamp round-trips exactly", TimestampRoundTrip));
            t.Add(("Offline: quick reopen pays nothing, long absence pays real time", ReopenPaysRealTime));
            t.Add(("Offline: background resume pays the gap once", ResumeGrant));
        }

        private static readonly DateTime Now = new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);

        private static GameSimulation Earning(out GameData d)
        {
            d = TestData.Load();
            var sim = GameSimulation.NewGame(d, 777, Now);
            for (int i = 1; i < 6; i++) { sim.GrantMoney(sim.NextExplorationCost); sim.TryExplore(out _); }
            for (int i = 0; i < 600; i++) sim.Tick(0.25f);
            Assert.True(sim.Income.PerSecond > 0, "The test network earns money");
            return sim;
        }

        private static void TimestampRoundTrip()
        {
            GameSimulation sim = Earning(out _);
            SaveData save = sim.CreateSave(Now);
            SaveData back = SaveSerializer.Deserialize(SaveSerializer.Serialize(save));
            Assert.Equal(save.savedUtc, back.savedUtc, "savedUtc is read back verbatim");
            Assert.Equal(save.createdUtc, back.createdUtc, "createdUtc is read back verbatim");
            // A save written by an older build in some other textual form is still read as UTC.
            Assert.Equal(Now, GameSimulation.ParseUtc("2026-12-18T10:00:00.0000000Z", DateTime.MinValue), "Round-trip form");
            Assert.Equal(Now, GameSimulation.ParseUtc("2026-12-18T11:00:00.0000000+01:00", DateTime.MinValue), "Offset form");
            Assert.Equal(Now, GameSimulation.ParseUtc("12/18/2026 10:00:00", DateTime.MinValue), "Kind-less form is UTC, never local");
        }

        private static void ReopenPaysRealTime()
        {
            GameSimulation sim = Earning(out GameData d);
            string json = SaveSerializer.Serialize(sim.CreateSave(Now));

            GameSimulation.Load(d, SaveSerializer.Deserialize(json), Now.AddSeconds(5), out OfflineReport quick);
            Assert.Equal(0.0, quick.Earnings, "Reopening five seconds later pays nothing");

            double rate = sim.Income.PerSecond;
            GameSimulation reloaded = GameSimulation.Load(d, SaveSerializer.Deserialize(json), Now.AddMinutes(10), out OfflineReport ten);
            Assert.True(Math.Abs(reloaded.Income.PerSecond - rate) <= rate * 0.02 + 1e-9,
                "Offline pay is not counted as live income (it would inflate the next absence)");
            Assert.True(Math.Abs(ten.Seconds - 600) < 0.001, $"Ten minutes away counts as ten minutes (got {ten.Seconds:0}s)");
            double expected = Math.Floor(rate * 600 * d.Balance.economy.offlineEarningsFraction);
            Assert.True(Math.Abs(ten.Earnings - expected) <= 1, "Ten minutes pay ten minutes");

            GameSimulation.Load(d, SaveSerializer.Deserialize(json), Now.AddSeconds(-3600), out OfflineReport back);
            Assert.Equal(0.0, back.Earnings, "A clock set backwards pays nothing");
        }

        private static void ResumeGrant()
        {
            GameSimulation sim = Earning(out GameData d);
            double before = sim.Money;
            OfflineReport r = sim.GrantOfflineEarnings(30);
            Assert.Equal(0.0, r.Earnings, "Half a minute in the background pays nothing");
            Assert.Equal(before, sim.Money, "Money unchanged");

            r = sim.GrantOfflineEarnings(1800);
            Assert.True(r.Earnings > 0 && Math.Abs(sim.Money - before - r.Earnings) < 1e-6, "Half an hour in the background pays");
            double cap = d.Balance.economy.offlineMaxHours * 3600.0;
            r = sim.GrantOfflineEarnings(cap * 10);
            Assert.True(Math.Abs(r.Seconds - cap) < 0.001, "Background pay is capped like closed-app pay");
        }
    }
}
