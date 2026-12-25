using Mimic.Core;

namespace Mimic.Species.Slime;

/// <summary>
/// Per-player energy ledger. Energy is authoritative on the server and exists
/// only while the player is connected; durable persistence belongs to Phase 5.
/// </summary>
public sealed class GelCoreController
{
    private sealed class CoreState
    {
        public float Energy;
        public int RegenTicks;
        public CoreState(float energy) => Energy = energy;
    }

    private readonly GelCoreSettings _settings;
    private readonly Dictionary<int, CoreState> _cores = new();

    public GelCoreController(GelCoreSettings? settings = null)
    {
        _settings = settings ?? new GelCoreSettings();
        _settings.Validate();
    }

    public float MaximumEnergy => _settings.MaximumEnergy;
    public float DivisionCost => _settings.DivisionCost;
    public float VisualCloneCost => _settings.VisualCloneCost;
    public float AbilityCost => _settings.AbilityCost;

    public float GetEnergy(int playerIndex) => GetOrCreate(playerIndex).Energy;

    public void TryRefund(int playerIndex, float amount)
    {
        if (amount <= 0 || !float.IsFinite(amount))
            return;

        CoreState state = GetOrCreate(playerIndex);
        state.Energy = Math.Min(_settings.MaximumEnergy, state.Energy + amount);
    }

    public bool TryConsume(int playerIndex, float amount)
    {
        if (amount < 0 || !float.IsFinite(amount))
            return false;

        CoreState state = GetOrCreate(playerIndex);
        if (state.Energy + 0.0001f < amount)
            return false;

        state.Energy = Math.Max(0, state.Energy - amount);
        return true;
    }

    public void Update(IReadOnlyCollection<TransformationSession> sessions)
    {
        var active = sessions
            .Where(s => s.SpeciesId.Equals("SLIME_001", StringComparison.OrdinalIgnoreCase))
            .Select(s => s.PlayerIndex)
            .ToHashSet();

        foreach (int playerIndex in active)
        {
            CoreState state = GetOrCreate(playerIndex);
            state.RegenTicks++;
            if (state.RegenTicks >= 60)
            {
                state.RegenTicks = 0;
                state.Energy = Math.Min(_settings.MaximumEnergy,
                    state.Energy + _settings.PassiveRegenerationPerSecond);
            }
        }

        foreach (int stale in _cores.Keys.Where(index => !active.Contains(index)).ToArray())
            _cores.Remove(stale);
    }

    public void Clear() => _cores.Clear();

    private CoreState GetOrCreate(int playerIndex)
    {
        if (playerIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(playerIndex));

        if (!_cores.TryGetValue(playerIndex, out CoreState? state))
        {
            state = new CoreState(_settings.InitialEnergy);
            _cores.Add(playerIndex, state);
        }

        return state;
    }
}
