using System;
using System.Collections.Generic;

namespace TransitEmpire.Simulation
{
    public enum ContractKind { Deliver, Vip, Earn, Discover, Level, Upgrade, Freight }

    /// <summary>One short-term goal from the board, with its reward fixed when it was posted.</summary>
    public sealed class Contract
    {
        public ContractKind Kind;
        public int StationId = -1;
        public double Target;
        public double Progress;
        public double Reward;
        public float ResearchReward;
        public float Difficulty = 1f;

        public float Fraction => Target > 0 ? (float)Math.Min(1.0, Progress / Target) : 0f;
        public bool IsComplete => Progress >= Target - 1e-6;
    }

    /// <summary>
    /// The contract board: a few short-term goals at a time (bring travellers to a city, carry
    /// VIPs, earn a sum, raise a city's level...). Completing one pays its reward at once and
    /// posts a new one. A contract can be swapped for another after a cooldown.
    /// Targets and rewards scale with the network, so the board stays relevant all game.
    /// </summary>
    public sealed class ContractSystem
    {
        private readonly GameData _data;
        private readonly List<Contract> _active = new List<Contract>();
        private Rng _rng;

        public IReadOnlyList<Contract> Active => _active;
        public int CompletedCount { get; private set; }
        public float SwapCooldown { get; private set; }

        public event Action<Contract> ContractCompleted;

        private ContractConfig Cfg => _data.Balance.progression.contracts;

        public ContractSystem(GameData data, int seed)
        {
            _data = data;
            _rng = new Rng(MathUtil.Hash(seed, 0xC0471));
        }

        public void Tick(float dt) => SwapCooldown = Math.Max(0f, SwapCooldown - dt);

        /// <summary>Tops the board up to its size; call after loading and whenever the network changes.</summary>
        public void Fill(GameSimulation sim)
        {
            while (_active.Count < Cfg.active) _active.Add(Create(sim));
        }

        public bool CanSwap => SwapCooldown <= 0f;

        public bool Swap(GameSimulation sim, int index)
        {
            if (!CanSwap || index < 0 || index >= _active.Count) return false;
            _active[index] = Create(sim, _active[index].Kind);
            SwapCooldown = Cfg.swapCooldown;
            return true;
        }

        private Contract Create(GameSimulation sim, ContractKind? avoid = null)
        {
            int stations = sim.Network.Stations.Count;
            var kinds = new List<ContractKind> { ContractKind.Deliver, ContractKind.Earn, ContractKind.Upgrade };
            if (stations >= 2) kinds.Add(ContractKind.Deliver);
            if (stations >= 3) kinds.Add(ContractKind.Vip);
            if (sim.Exploration.HasRemainingSites()) kinds.Add(ContractKind.Discover);
            if (stations >= 2) kinds.Add(ContractKind.Level);
            if (sim.Research.FreightUnlocked) kinds.Add(ContractKind.Freight);
            // Avoid duplicates of what is already on the board, and the kind just swapped away.
            for (int i = kinds.Count - 1; i >= 0 && kinds.Count > 2; i--)
            {
                bool onBoard = false;
                foreach (Contract c in _active) if (c.Kind == kinds[i]) onBoard = true;
                if (onBoard || kinds[i] == avoid) kinds.RemoveAt(i);
            }

            var contract = new Contract { Kind = kinds[_rng.Range(0, kinds.Count)], Difficulty = _rng.Range(0.8f, 1.4f) };
            float scale = (float)Math.Sqrt(Math.Max(1, stations));
            double cityCost = sim.NextExplorationCost;
            switch (contract.Kind)
            {
                case ContractKind.Deliver:
                    contract.StationId = PickStation(sim);
                    contract.Target = Round(60 * scale * contract.Difficulty);
                    break;
                case ContractKind.Vip:
                    contract.Target = Math.Max(2, Round(3 * scale * contract.Difficulty / 2) );
                    contract.Difficulty *= 1.2f;
                    break;
                case ContractKind.Earn:
                    contract.Target = Round(cityCost * 0.6 * contract.Difficulty);
                    break;
                case ContractKind.Discover:
                    contract.Target = 1 + (contract.Difficulty > 1.2f ? 1 : 0);
                    contract.Difficulty *= 1.1f;
                    break;
                case ContractKind.Level:
                {
                    contract.StationId = PickStation(sim);
                    int level = sim.CityLevels.Level(sim.Network.Stations[contract.StationId]);
                    contract.Target = Math.Min(sim.CityLevels.MaxLevel, level + 1);
                    contract.Progress = level;
                    if (level >= sim.CityLevels.MaxLevel) { contract.Kind = ContractKind.Upgrade; contract.Progress = 0; contract.StationId = -1; contract.Target = 3; }
                    break;
                }
                case ContractKind.Upgrade:
                    contract.Target = 2 + (int)(contract.Difficulty * 2f);
                    break;
                case ContractKind.Freight:
                    contract.Target = Round(cityCost * 0.25 * contract.Difficulty);
                    break;
            }
            double rewardScale = sim.Modifiers.Evaluate(Stats.ContractReward, null, 1f);
            contract.Reward = Round(cityCost * Cfg.rewardFactor * contract.Difficulty * rewardScale);
            contract.ResearchReward = (float)Math.Round(Cfg.researchReward * contract.Difficulty * (0.5f + scale * 0.5f));
            return contract;
        }

        private int PickStation(GameSimulation sim)
        {
            // Prefer smaller, quieter cities so contracts pull traffic where it is needed.
            List<Station> stations = sim.Network.Stations;
            int best = 0;
            double bestScore = double.MaxValue;
            for (int k = 0; k < 4; k++)
            {
                int i = _rng.Range(0, stations.Count);
                double score = CityLevels.Experience(stations[i]) * _rng.Range(0.7f, 1.3f);
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        private static double Round(double v)
        {
            if (v < 10) return Math.Max(1, Math.Round(v));
            double mag = Math.Pow(10, Math.Floor(Math.Log10(v)) - 1);
            return Math.Round(v / mag) * mag;
        }

        // ------------------------------------------------------------------ progress hooks

        public void OnArrival(GameSimulation sim, TrainArrival a)
        {
            foreach (Contract c in _active)
            {
                if (c.Kind == ContractKind.Deliver && c.StationId == a.StationId) c.Progress += a.Delivered;
                else if (c.Kind == ContractKind.Vip) c.Progress += a.VipDelivered;
                else if (c.Kind == ContractKind.Freight) c.Progress += a.FreightRevenue;
            }
            CheckCompleted(sim);
        }

        public void OnEarned(GameSimulation sim, double amount)
        {
            foreach (Contract c in _active) if (c.Kind == ContractKind.Earn) c.Progress += amount;
        }

        public void OnDiscovery(GameSimulation sim)
        {
            foreach (Contract c in _active) if (c.Kind == ContractKind.Discover) c.Progress += 1;
            CheckCompleted(sim);
        }

        public void OnUpgrade(GameSimulation sim)
        {
            foreach (Contract c in _active) if (c.Kind == ContractKind.Upgrade) c.Progress += 1;
            CheckCompleted(sim);
        }

        /// <summary>Re-evaluates level contracts and pays out anything complete.</summary>
        public void CheckCompleted(GameSimulation sim)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                Contract c = _active[i];
                if (c.Kind == ContractKind.Level && c.StationId >= 0 && c.StationId < sim.Network.Stations.Count)
                    c.Progress = sim.CityLevels.Level(sim.Network.Stations[c.StationId]);
                if (!c.IsComplete) continue;
                CompletedCount++;
                _active[i] = Create(sim, c.Kind);
                sim.PayContract(c);
                ContractCompleted?.Invoke(c);
            }
        }

        /// <summary>Plain-English summary for the UI.</summary>
        public static string Describe(GameSimulation sim, Contract c)
        {
            string city = c.StationId >= 0 && c.StationId < sim.Network.Stations.Count ? sim.Network.Stations[c.StationId].Name : "a city";
            switch (c.Kind)
            {
                case ContractKind.Deliver: return $"Bring {NumberFormat.Count((long)c.Target)} travellers to {city}";
                case ContractKind.Vip: return $"Carry {NumberFormat.Count((long)c.Target)} VIPs to their destination";
                case ContractKind.Earn: return $"Earn {NumberFormat.MoneyShort(c.Target)} in fares";
                case ContractKind.Discover: return c.Target > 1 ? $"Discover {c.Target:0} new cities" : "Discover a new city";
                case ContractKind.Level: return $"Grow {city} to level {c.Target:0}";
                case ContractKind.Upgrade: return $"Buy {c.Target:0} upgrades";
                case ContractKind.Freight: return $"Earn {NumberFormat.MoneyShort(c.Target)} from freight";
                default: return "Contract";
            }
        }

        public static string Icon(Contract c)
        {
            switch (c.Kind)
            {
                case ContractKind.Deliver: return "people";
                case ContractKind.Vip: return "vip";
                case ContractKind.Earn: return "coin";
                case ContractKind.Discover: return "explore";
                case ContractKind.Level: return "upgrade";
                case ContractKind.Upgrade: return "wrench";
                case ContractKind.Freight: return "carriage";
                default: return "flag";
            }
        }

        // ------------------------------------------------------------------ saving

        public List<SavedContract> Save()
        {
            var list = new List<SavedContract>();
            foreach (Contract c in _active)
                list.Add(new SavedContract { kind = c.Kind.ToString(), station = c.StationId, target = c.Target, progress = c.Progress, reward = c.Reward, research = c.ResearchReward, difficulty = c.Difficulty });
            return list;
        }

        public void Load(List<SavedContract> saved, int completed, float cooldown, int stationCount, int salt)
        {
            CompletedCount = completed;
            SwapCooldown = cooldown;
            _rng = new Rng(MathUtil.Hash(salt, completed, 0xC0472));
            if (saved == null) return;
            foreach (SavedContract s in saved)
            {
                if (!Enum.TryParse(s.kind, out ContractKind kind)) continue;
                if (s.station >= stationCount) continue;
                _active.Add(new Contract { Kind = kind, StationId = s.station, Target = s.target, Progress = s.progress, Reward = s.reward, ResearchReward = s.research, Difficulty = s.difficulty });
            }
        }
    }
}
