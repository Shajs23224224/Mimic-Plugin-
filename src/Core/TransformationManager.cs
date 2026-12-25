using Mimic.Visual;
using Terraria;

namespace Mimic.Core;

/// <summary>
/// Owns the per-player transformation lifecycle and guarantees that a failed
/// visual initialization never leaves a player marked as transformed.
/// </summary>
public sealed class TransformationManager
{
    private readonly SpeciesRegistry _registry;
    private readonly ITransformationVisualAdapter _visuals;
    private readonly Dictionary<int, TransformationSession> _active = new();

    public TransformationManager(SpeciesRegistry registry, ITransformationVisualAdapter visuals)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _visuals = visuals ?? throw new ArgumentNullException(nameof(visuals));
    }

    public IReadOnlyCollection<TransformationSession> ActiveSessions =>
        _active.Values.ToArray();

    public bool TryBegin(int playerIndex, string speciesId, out string message)
    {
        if (playerIndex < 0 || playerIndex >= Main.maxPlayers)
        {
            message = "Índice de jugador inválido.";
            return false;
        }

        Player player = Main.player[playerIndex];
        if (player is null || !player.active || player.dead)
        {
            message = "Debes estar conectado y vivo para transformarte.";
            return false;
        }

        if (_active.ContainsKey(playerIndex))
        {
            message = "Ya tienes una transformación activa.";
            return false;
        }

        if (!_registry.TryGet(speciesId, out SpeciesDefinition species) || !species.Enabled)
        {
            message = $"La especie '{speciesId}' no está registrada o está deshabilitada.";
            return false;
        }

        if (!_visuals.IsReady)
        {
            message = "El núcleo Mimic reconoce la especie, pero el adaptador visual aún no está habilitado. No se aplicaron cambios al jugador.";
            return false;
        }

        if (!_visuals.TryBegin(player, species, out string error))
        {
            message = string.IsNullOrWhiteSpace(error)
                ? "No fue posible iniciar la transformación."
                : error;
            return false;
        }

        _active.Add(playerIndex, new TransformationSession(
            playerIndex, species.Id, DateTimeOffset.UtcNow));

        message = $"Transformación iniciada: {species.DisplayName}.";
        return true;
    }

    public bool TryEnd(int playerIndex, out string message)
    {
        if (!_active.TryGetValue(playerIndex, out TransformationSession? session))
        {
            message = "No tienes ninguna transformación activa.";
            return false;
        }

        try
        {
            Player player = Main.player[playerIndex];
            if (player is not null && _registry.TryGet(session.SpeciesId, out SpeciesDefinition species))
                _visuals.End(player, species);
        }
        finally
        {
            _active.Remove(playerIndex);
        }

        message = "Transformación finalizada; estado Mimic liberado.";
        return true;
    }

    public void PruneInactiveSessions()
    {
        foreach (int playerIndex in _active.Keys.ToArray())
        {
            if (playerIndex < 0 || playerIndex >= Main.maxPlayers ||
                !Main.player[playerIndex].active || Main.player[playerIndex].dead)
                _active.Remove(playerIndex);
        }
    }

    public bool TryGetSession(int playerIndex, out TransformationSession session) =>
        _active.TryGetValue(playerIndex, out session!);

    public void ClearAll()
    {
        foreach (int playerIndex in _active.Keys.ToArray())
            TryEnd(playerIndex, out _);
    }
}
