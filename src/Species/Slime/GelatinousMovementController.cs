using Mimic.Core;
using Terraria;

namespace Mimic.Species.Slime;

/// <summary>
/// Server-side movement profile for an active Slime session. It adjusts velocity
/// only; Terraria remains responsible for collision resolution and position updates.
/// </summary>
public sealed class GelatinousMovementController
{
    private readonly GelatinousMovementSettings _settings;
    private readonly Dictionary<int, GelatinousMovementState> _states = new();

    public GelatinousMovementController(GelatinousMovementSettings? settings = null)
    {
        _settings = settings ?? new GelatinousMovementSettings();
        _settings.Validate();
    }

    public IReadOnlyDictionary<int, GelatinousMovementState> States => _states;

    public event Action<int>? Landed;

    public void Update(IReadOnlyCollection<TransformationSession> sessions)
    {
        var activeSlimes = sessions
            .Where(session => string.Equals(session.SpeciesId, "SLIME_001", StringComparison.OrdinalIgnoreCase))
            .Select(session => session.PlayerIndex)
            .ToHashSet();

        foreach (int staleIndex in _states.Keys.Where(index => !activeSlimes.Contains(index)).ToArray())
            Stop(staleIndex);

        foreach (int index in activeSlimes)
        {
            if (index < 0 || index >= Main.maxPlayers)
                continue;

            Player player = Main.player[index];
            if (player is null || !player.active || player.dead)
            {
                Stop(index);
                continue;
            }

            Tick(index, player);
        }
    }

    public void Stop(int playerIndex)
    {
        if (!_states.Remove(playerIndex, out GelatinousMovementState? state))
            return;

        if (playerIndex < 0 || playerIndex >= Main.maxPlayers)
            return;

        Player player = Main.player[playerIndex];
        if (player is not null && state.CapturedOriginalFlags)
            player.noFallDmg = state.OriginalNoFallDamage;
    }

    public void Clear()
    {
        foreach (int index in _states.Keys.ToArray())
            Stop(index);
    }

    private void Tick(int index, Player player)
    {
        if (!_states.TryGetValue(index, out GelatinousMovementState? state))
        {
            state = new GelatinousMovementState
            {
                OriginalNoFallDamage = player.noFallDmg,
                CapturedOriginalFlags = true,
                WasGrounded = player.velocity.Y == 0f
            };
            _states.Add(index, state);
        }

        // Slimes are immune to fall damage while transformed; the original flag
        // is restored by Stop() when the session ends or the player disconnects.
        player.noFallDmg = true;

        bool grounded = player.velocity.Y == 0f;
        bool justLanded = grounded && !state.WasGrounded && player.oldVelocity.Y > 1f;
        state.WasGrounded = grounded;
        if (justLanded)
            Landed?.Invoke(index);
        bool jumpHeld = player.controlJump;
        if (state.JumpCooldownTicks > 0)
            state.JumpCooldownTicks--;

        if (grounded && jumpHeld && !state.JumpWasHeld && state.JumpCooldownTicks == 0)
        {
            player.velocity.Y = -_settings.JumpVelocity;
            state.JumpCooldownTicks = (int)MathF.Ceiling(_settings.MinimumJumpIntervalTicks);
            state.LandingTicks = 0;
        }

        state.JumpWasHeld = jumpHeld;

        float direction = (player.controlRight ? 1f : 0f) - (player.controlLeft ? 1f : 0f);
        if (direction != 0f)
        {
            float acceleration = grounded ? _settings.GroundAcceleration : _settings.AirAcceleration;
            player.velocity.X = Math.Clamp(
                player.velocity.X + direction * acceleration,
                -_settings.MaximumHorizontalSpeed,
                _settings.MaximumHorizontalSpeed);
        }
        else if (grounded)
        {
            player.velocity.X *= _settings.GroundFriction;
            if (MathF.Abs(player.velocity.X) < 0.08f)
                player.velocity.X = 0f;
        }

        if (player.velocity.Y > _settings.MaximumFallSpeed)
            player.velocity.Y = _settings.MaximumFallSpeed;

        // Shape values are exposed for the future visual adapter. No unsupported
        // player-size or packet manipulation is performed in this phase.
        if (justLanded)
        {
            state.LandingTicks = 5;
            float bounce = MathF.Min(player.oldVelocity.Y * _settings.LandingBounceFactor,
                _settings.MaximumLandingBounce);
            if (bounce > 0.15f)
                player.velocity.Y = -bounce;
        }
        else if (state.LandingTicks > 0)
            state.LandingTicks--;

        float targetSquash = state.LandingTicks > 0
            ? _settings.LandingCompression * state.LandingTicks / 5f
            : 0f;
        float targetStretch = player.velocity.Y < -1f ? _settings.StretchOnRise : 0f;
        state.Squash = MoveTowards(state.Squash, targetSquash, 0.08f);
        state.Stretch = MoveTowards(state.Stretch, targetStretch, 0.06f);
    }

    private static float MoveTowards(float current, float target, float maximumDelta)
    {
        if (MathF.Abs(target - current) <= maximumDelta)
            return target;
        return current + MathF.Sign(target - current) * maximumDelta;
    }
}
