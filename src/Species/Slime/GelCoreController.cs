using Mimic.Core;
using Terraria;
using TShockAPI;

namespace Mimic.Species.Slime;

/// <summary>
/// Per-player energy ledger. Energy is authoritative on the server and is
/// persisted by stable TShock player UUID, never by transient player slot.
/// </summary>
public sealed class GelCoreController
{
    private sealed class CoreState
    {
        public float Energy;
        public int RegenTicks;
        public int SaveTicks;
        public string PlayerUuid { get; }
        public CoreState(float energy, string playerUuid)
        {
            Energy = energy;
            PlayerUuid = playerUuid;
        }
    }

    private readonly GelCoreSettings _settings;
    private readonly GelCorePersistence? _persistence;
    private readonly Dictionary<int, CoreState> _cores = new();

    public GelCoreController(GelCoreSettings? settings = null, GelCorePersistence? persistence = null)
    {
        _settings = settings ?? new GelCoreSettings();
        _settings.Validate();
        _persistence = persistence;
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
        Save(playerIndex, state);
    }

    public bool TryConsume(int playerIndex, float amount)
    {
        if (amount < 0 || !float.IsFinite(amount))
            return false;

        CoreState state = GetOrCreate(playerIndex);
        if (state.Energy + 0.0001f < amount)
            return false;

        state.Energy = Math.Max(0, state.Energy - amount);
        Save(playerIndex, state);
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
            state.SaveTicks++;

            if (state.RegenTicks >= 60)
            {
                state.RegenTicks = 0;
                state.Energy = Math.Min(_settings.MaximumEnergy,
                    state.Energy + _settings.PassiveRegenerationPerSecond);
            }

            // Persist passive regeneration at most once every five seconds.
            if (state.SaveTicks >= 300)
            {
                state.SaveTicks = 0;
                Save(playerIndex, state);
            }
        }

        foreach (int stale in _cores.Keys.Where(index => !active.Contains(index)).ToArray())
        {
            Save(stale, _cores[stale]);
            _cores.Remove(stale);
        }
    }

    public void Clear()
    {
        foreach ((int playerIndex, CoreState state) in _cores)
            Save(playerIndex, state);
        _cores.Clear();
    }

    private CoreState GetOrCreate(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= Main.maxPlayers)
            throw new ArgumentOutOfRangeException(nameof(playerIndex));

        if (!_cores.TryGetValue(playerIndex, out CoreState? state))
        {
            float initial = _settings.InitialEnergy;
            string uuid = GetUuid(playerIndex);
            if (_persistence is not null && _persistence.TryLoad(uuid, out float stored))
                initial = Math.Clamp(stored, 0f, _settings.MaximumEnergy);

            state = new CoreState(initial, uuid);
            _cores.Add(playerIndex, state);
        }

        return state;
    }

    private void Save(int playerIndex, CoreState state)
    {
        if (_persistence is null)
            return;

        _persistence.Save(state.PlayerUuid, state.Energy);
    }

    private static string GetUuid(int playerIndex)
    {
        if (playerIndex < 0 || playerIndex >= TShock.Players.Length)
            return string.Empty;

        return TShock.Players[playerIndex]?.UUID ?? string.Empty;
    }
}
