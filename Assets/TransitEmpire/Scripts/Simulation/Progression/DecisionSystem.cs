using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    /// <summary>A decision waiting for the player's answer.</summary>
    public sealed class PendingDecision
    {
        public int DefinitionIndex;
        public DecisionDefinition Definition;
        public int StationId = -1;
        public float Remaining;
        /// <summary>Exploration cost when the decision was posed (costs and rewards scale with it).</summary>
        public double Scale;
    }

    /// <summary>The outcome of an answered decision, for the UI.</summary>
    public struct DecisionOutcome
    {
        public bool Success;
        public string Text;
        public double MoneyChange;
        public float Research;
    }

    /// <summary>
    /// Now and then the railway faces a choice (Resources/Data/decisions.json): a festival wants
    /// extra trains, engineers threaten to strike, an investor offers money for shares. Each
    /// option has a price, a reward and timed effects, sometimes with a risk of going wrong.
    /// The timer pauses while a decision is open; unanswered decisions lapse.
    /// </summary>
    public sealed class DecisionSystem : IModifierSource
    {
        private sealed class TimedEffect
        {
            public List<EffectDefinition> Effects;
            public int StationId;
            public float Remaining;
            public string Source;
        }

        private readonly GameData _data;
        private readonly List<TimedEffect> _effects = new List<TimedEffect>();
        private readonly float[] _cooldowns;
        private float _timer;

        public PendingDecision Pending { get; private set; }
        public int Answered { get; private set; }

        public event Action<PendingDecision> Posed;
        public event Action Lapsed;

        private DecisionConfig Cfg => _data.Balance.progression.decisions;

        public DecisionSystem(GameData data)
        {
            _data = data;
            _cooldowns = new float[data.Decisions.Count];
            _timer = Cfg.firstDelay;
        }

        public float TimeToNext => _timer;

        public void Tick(float dt, GameSimulation sim, Rng rng)
        {
            for (int i = _effects.Count - 1; i >= 0; i--)
            {
                _effects[i].Remaining -= dt;
                if (_effects[i].Remaining <= 0f) _effects.RemoveAt(i);
            }
            for (int i = 0; i < _cooldowns.Length; i++) _cooldowns[i] = Math.Max(0f, _cooldowns[i] - dt);

            if (Pending != null)
            {
                Pending.Remaining -= dt;
                if (Pending.Remaining <= 0f)
                {
                    Pending = null;
                    Lapsed?.Invoke();
                }
                return;
            }
            if (_data.Decisions.Count == 0 || sim.Network.Stations.Count < Cfg.minStations) return;
            _timer -= dt;
            if (_timer > 0f) return;
            _timer = rng.Range(Cfg.intervalMin, Cfg.intervalMax);
            Pose(sim, rng, -1);
        }

        /// <summary>Poses a decision now (a specific one, or a weighted random pick when index is -1).</summary>
        public bool Pose(GameSimulation sim, Rng rng, int index)
        {
            if (Pending != null) return false;
            if (index < 0)
            {
                float total = 0f;
                for (int i = 0; i < _data.Decisions.Count; i++) if (Eligible(i, sim)) total += _data.Decisions[i].weight;
                if (total <= 0f) return false;
                float roll = rng.Range(0f, total);
                for (int i = 0; i < _data.Decisions.Count && index < 0; i++)
                {
                    if (!Eligible(i, sim)) continue;
                    roll -= _data.Decisions[i].weight;
                    if (roll <= 0f) index = i;
                }
                if (index < 0) return false;
            }
            DecisionDefinition def = _data.Decisions[index];
            Pending = new PendingDecision
            {
                DefinitionIndex = index,
                Definition = def,
                StationId = def.target == "station" ? rng.Range(0, sim.Network.Stations.Count) : -1,
                Remaining = Cfg.expiry,
                Scale = sim.NextExplorationCost,
            };
            _cooldowns[index] = def.cooldown;
            Posed?.Invoke(Pending);
            return true;
        }

        private bool Eligible(int i, GameSimulation sim) =>
            _cooldowns[i] <= 0f && sim.Network.Stations.Count >= _data.Decisions[i].minStations && _data.Decisions[i].options.Count > 0;

        public double OptionCost(int option) =>
            Pending == null || option < 0 || option >= Pending.Definition.options.Count ? 0 : Math.Round(Pending.Scale * Pending.Definition.options[option].cost / 10) * 10;

        public double OptionReward(int option) =>
            Pending == null || option < 0 || option >= Pending.Definition.options.Count ? 0 : Math.Round(Pending.Scale * Pending.Definition.options[option].reward / 10) * 10;

        /// <summary>Resolves the pending decision. Money is handled by the caller (GameSimulation).</summary>
        internal bool Resolve(GameSimulation sim, int option, Rng rng, out DecisionOutcome outcome)
        {
            outcome = default;
            if (Pending == null || option < 0 || option >= Pending.Definition.options.Count) return false;
            DecisionOption o = Pending.Definition.options[option];
            int station = Pending.StationId;
            bool success = o.chance >= 1f || rng.Chance(o.chance);
            outcome.Success = success;
            outcome.MoneyChange = OptionReward(option) - OptionCost(option);
            outcome.Research = success ? o.research : 0f;
            if (success)
            {
                if (o.effects.Count > 0) _effects.Add(new TimedEffect { Effects = o.effects, StationId = station, Remaining = o.duration, Source = Pending.Definition.id });
                if (o.population != 0f && station >= 0 && station < sim.Network.Stations.Count)
                {
                    Station s = sim.Network.Stations[station];
                    s.BasePopulation *= 1f + o.population;
                    s.Population *= 1f + o.population;
                }
                outcome.Text = o.description;
            }
            else
            {
                if (o.failEffects.Count > 0) _effects.Add(new TimedEffect { Effects = o.failEffects, StationId = station, Remaining = o.duration, Source = Pending.Definition.id });
                outcome.Text = string.IsNullOrEmpty(o.failText) ? "It did not work out." : o.failText;
            }
            outcome.Text = Fill(outcome.Text, sim, station);
            Answered++;
            Pending = null;
            return true;
        }

        public void Dismiss() => Pending = null;

        public static string Fill(string text, GameSimulation sim, int station)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string city = station >= 0 && station < sim.Network.Stations.Count ? sim.Network.Stations[station].Name : "the city";
            return text.Replace("{city}", city);
        }

        /// <summary>Timed effects still running (for the HUD), as (source id, seconds left).</summary>
        public IEnumerable<(string source, float remaining)> ActiveEffects()
        {
            foreach (TimedEffect e in _effects) yield return (e.Source, e.Remaining);
        }

        public void Accumulate(string stat, Station station, ref float mult, ref float add)
        {
            for (int i = 0; i < _effects.Count; i++)
            {
                TimedEffect e = _effects[i];
                // Station-targeted decisions only affect their city unless the effect is global.
                for (int f = 0; f < e.Effects.Count; f++)
                {
                    EffectDefinition fx = e.Effects[f];
                    if (fx.stat != stat) continue;
                    if (e.StationId >= 0 && !fx.global && (station == null || station.Id != e.StationId)) continue;
                    if (fx.mode == "add") add += fx.value;
                    else mult *= fx.value;
                }
            }
        }

        public SavedDecisions Save()
        {
            var save = new SavedDecisions { timer = _timer, answered = Answered };
            if (Pending != null) { save.pending = Pending.Definition.id; save.station = Pending.StationId; save.remaining = Pending.Remaining; save.scale = Pending.Scale; }
            foreach (TimedEffect e in _effects)
            {
                int d = _data.DecisionIndex(e.Source);
                if (d < 0) continue;
                save.effects.Add(new SavedDecisionEffect { source = e.Source, station = e.StationId, remaining = e.Remaining, option = OptionIndexOf(d, e.Effects) });
            }
            for (int i = 0; i < _cooldowns.Length; i++) if (_cooldowns[i] > 0f) save.cooldowns[_data.Decisions[i].id] = _cooldowns[i];
            return save;
        }

        private int OptionIndexOf(int decision, List<EffectDefinition> effects)
        {
            List<DecisionOption> options = _data.Decisions[decision].options;
            for (int o = 0; o < options.Count; o++)
            {
                if (ReferenceEquals(options[o].effects, effects)) return o;
                if (ReferenceEquals(options[o].failEffects, effects)) return -(o + 1);
            }
            return 0;
        }

        public void Load(SavedDecisions save, int stationCount)
        {
            if (save == null) return;
            _timer = save.timer > 0f ? save.timer : Cfg.firstDelay;
            Answered = save.answered;
            foreach (KeyValuePair<string, float> kv in save.cooldowns)
            {
                int i = _data.DecisionIndex(kv.Key);
                if (i >= 0) _cooldowns[i] = kv.Value;
            }
            foreach (SavedDecisionEffect e in save.effects)
            {
                int d = _data.DecisionIndex(e.source);
                if (d < 0 || e.station >= stationCount) continue;
                List<DecisionOption> options = _data.Decisions[d].options;
                int o = e.option >= 0 ? e.option : -e.option - 1;
                if (o >= options.Count) continue;
                _effects.Add(new TimedEffect { Effects = e.option >= 0 ? options[o].effects : options[o].failEffects, StationId = e.station, Remaining = e.remaining, Source = e.source });
            }
            int p = _data.DecisionIndex(save.pending);
            if (p >= 0 && save.station < stationCount)
                Pending = new PendingDecision { DefinitionIndex = p, Definition = _data.Decisions[p], StationId = save.station, Remaining = save.remaining, Scale = save.scale };
        }
    }
}
