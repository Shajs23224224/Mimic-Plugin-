using Mimic.Core;
using Microsoft.Xna.Framework;
using Terraria;

namespace Mimic.Species.Slime;

/// <summary>
/// Server-authoritative autonomous Slime combat. The orb hunts nearby targets,
/// the thorn burst protects the Slime at close range, and the slam is triggered
/// by the movement controller on a confirmed landing.
/// </summary>
public sealed class SlimeCombatController
{
    private readonly SlimeCombatSettings _settings;
    private readonly GelCoreController? _core;
    private readonly Dictionary<(int Player, string Ability), int> _cooldowns = new();

    public SlimeCombatController(SlimeCombatSettings? settings = null, GelCoreController? core = null)
    {
        _settings = settings ?? new SlimeCombatSettings();
        _core = core;
        _settings.Validate();
    }

    public bool TryCastGelOrb(int playerIndex, IReadOnlyCollection<TransformationSession> sessions, out string message)
    {
        if (!CanCast(playerIndex, sessions, "gel", _settings.GelOrbCooldownTicks, out Player player, out message))
            return false;

        if (!TryPayEnergy(playerIndex, out message)) return false;
        SpawnFriendlyProjectile(player, _settings.GelOrbProjectileType,
            GetFacingDirection(player) * _settings.ProjectileSpeed, _settings.GelOrbDamage, 2f);
        StartCooldown(playerIndex, "gel", _settings.GelOrbCooldownTicks);
        message = "Lanzaste una esfera gelatinosa.";
        return true;
    }

    public bool TryCastThorns(int playerIndex, IReadOnlyCollection<TransformationSession> sessions, out string message)
    {
        if (!CanCast(playerIndex, sessions, "espinas", _settings.ThornCooldownTicks, out Player player, out message))
            return false;

        if (!TryPayEnergy(playerIndex, out message)) return false;
        FireThorns(player);
        StartCooldown(playerIndex, "espinas", _settings.ThornCooldownTicks);
        message = $"Disparaste {_settings.ThornCount} espinas gelatinosas.";
        return true;
    }

    public bool TryCastSlam(int playerIndex, IReadOnlyCollection<TransformationSession> sessions, out string message)
    {
        if (!CanCast(playerIndex, sessions, "impacto", _settings.SlamCooldownTicks, out Player player, out message))
            return false;

        if (!TryPayEnergy(playerIndex, out message)) return false;
        int hits = ApplySlam(player);
        StartCooldown(playerIndex, "impacto", _settings.SlamCooldownTicks);
        message = hits == 0
            ? "Impacto gelatinoso: no había enemigos dentro del radio."
            : $"Impacto gelatinoso: alcanzaste {hits} enemigo(s).";
        return true;
    }

    /// <summary>Runs passive attacks without requiring player commands.</summary>
    public void UpdateAutonomous(IReadOnlyCollection<TransformationSession> sessions)
    {
        foreach (TransformationSession session in sessions)
        {
            if (!IsSlime(session) || session.PlayerIndex < 0 || session.PlayerIndex >= Main.maxPlayers)
                continue;

            Player player = Main.player[session.PlayerIndex];
            if (player is null || !player.active || player.dead)
                continue;

            NPC? target = FindNearestTarget(player, _settings.AbilityRangePixels);
            if (target is null)
                continue;

            if (IsReady(session.PlayerIndex, "gel") &&
                TryGetDirection(player.Center, target.Center, out Vector2 aim))
            {
                if (_core is null || _core.TryConsume(session.PlayerIndex, _core.AbilityCost))
                {
                    SpawnFriendlyProjectile(player, _settings.GelOrbProjectileType,
                        aim * _settings.ProjectileSpeed, _settings.GelOrbDamage, 2f);
                    StartCooldown(session.PlayerIndex, "gel", _settings.GelOrbCooldownTicks);
                }
            }

            if (Vector2.DistanceSquared(player.Center, target.Center) <= 180f * 180f &&
                IsReady(session.PlayerIndex, "espinas"))
            {
                if (_core is null || _core.TryConsume(session.PlayerIndex, _core.AbilityCost))
                {
                    FireThorns(player);
                    StartCooldown(session.PlayerIndex, "espinas", _settings.ThornCooldownTicks);
                }
            }
        }
    }

    /// <summary>Called only on the transition from airborne to grounded.</summary>
    public void OnLanded(int playerIndex, IReadOnlyCollection<TransformationSession> sessions)
    {
        if (playerIndex < 0 || playerIndex >= Main.maxPlayers ||
            !sessions.Any(s => s.PlayerIndex == playerIndex && IsSlime(s)) ||
            !IsReady(playerIndex, "impacto"))
            return;

        Player player = Main.player[playerIndex];
        if (player is null || !player.active || player.dead)
            return;

        if (_core is null || _core.TryConsume(playerIndex, _core.AbilityCost))
        {
            ApplySlam(player);
            StartCooldown(playerIndex, "impacto", _settings.SlamCooldownTicks);
        }
    }

    public void Update(IReadOnlyCollection<TransformationSession> sessions)
    {
        var active = sessions.Where(IsSlime).Select(s => s.PlayerIndex).ToHashSet();
        foreach (var key in _cooldowns.Keys.ToArray())
        {
            if (!active.Contains(key.Player) || _cooldowns[key] <= 1)
                _cooldowns.Remove(key);
            else
                _cooldowns[key]--;
        }
    }

    public void Clear() => _cooldowns.Clear();

    private void FireThorns(Player player)
    {
        Vector2 forward = GetFacingDirection(player);
        float half = _settings.ThornSpreadRadians * (_settings.ThornCount - 1) / 2f;
        for (int i = 0; i < _settings.ThornCount; i++)
        {
            float angle = -half + _settings.ThornSpreadRadians * i;
            float cosine = MathF.Cos(angle);
            float sine = MathF.Sin(angle);
            Vector2 rotated = new(forward.X * cosine - forward.Y * sine,
                forward.X * sine + forward.Y * cosine);
            SpawnFriendlyProjectile(player, _settings.ThornProjectileType,
                rotated * (_settings.ProjectileSpeed * 0.9f), _settings.ThornDamage, 1.5f);
        }
    }

    private int ApplySlam(Player player)
    {
        int direction = player.direction == 0 ? 1 : player.direction;
        Vector2 center = player.Center;
        int hits = 0;
        foreach (NPC npc in Main.npc)
        {
            if (!IsValidTarget(npc) ||
                Vector2.DistanceSquared(center, npc.Center) > _settings.SlamRadiusPixels * _settings.SlamRadiusPixels)
                continue;

            npc.StrikeNPC(_settings.SlamDamage, 5f, direction, false);
            hits++;
        }
        return hits;
    }

    private static NPC? FindNearestTarget(Player player, float range)
    {
        NPC? nearest = null;
        float bestDistance = range * range;
        foreach (NPC npc in Main.npc)
        {
            if (!IsValidTarget(npc))
                continue;
            float distance = Vector2.DistanceSquared(player.Center, npc.Center);
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                nearest = npc;
            }
        }
        return nearest;
    }

    private static bool IsValidTarget(NPC npc) =>
        npc.active && !npc.friendly && !npc.dontTakeDamage && npc.life > 0;

    private static bool TryGetDirection(Vector2 from, Vector2 to, out Vector2 direction)
    {
        Vector2 delta = to - from;
        if (delta.LengthSquared() < 0.001f)
        {
            direction = Vector2.UnitX;
            return false;
        }
        direction = Vector2.Normalize(delta);
        return true;
    }

    private static bool IsSlime(TransformationSession session) =>
        session.SpeciesId.Equals("SLIME_001", StringComparison.OrdinalIgnoreCase);

    private bool IsReady(int playerIndex, string ability) =>
        !_cooldowns.TryGetValue((playerIndex, ability), out int remaining) || remaining <= 0;

    private bool CanCast(int playerIndex, IReadOnlyCollection<TransformationSession> sessions,
        string ability, int cooldownTicks, out Player player, out string message)
    {
        player = null!;
        if (playerIndex < 0 || playerIndex >= Main.maxPlayers ||
            !sessions.Any(s => s.PlayerIndex == playerIndex && IsSlime(s)))
        {
            message = "Esta habilidad requiere una transformación Slime activa.";
            return false;
        }

        player = Main.player[playerIndex];
        if (player is null || !player.active || player.dead)
        {
            message = "Debes estar vivo y conectado.";
            return false;
        }

        if (!IsReady(playerIndex, ability))
        {
            message = $"Habilidad en enfriamiento: {_cooldowns[(playerIndex, ability)]} tick(s).";
            return false;
        }

        message = string.Empty;
        return true;
    }

    private bool TryPayEnergy(int playerIndex, out string message)
    {
        message = string.Empty;
        if (_core is null || _core.TryConsume(playerIndex, _core.AbilityCost))
            return true;

        message = $"Energía insuficiente. Esta habilidad cuesta {_core.AbilityCost:0.#} unidades.";
        return false;
    }

    private void StartCooldown(int playerIndex, string ability, int ticks) =>
        _cooldowns[(playerIndex, ability)] = ticks;

    private static Vector2 GetFacingDirection(Player player) =>
        new(player.direction == 0 ? 1f : player.direction, 0f);

    private static void SpawnFriendlyProjectile(Player player, int projectileType,
        Vector2 velocity, int damage, float knockback)
    {
        int index = Projectile.NewProjectile(null!,
            player.Center.X, player.Center.Y, velocity.X, velocity.Y,
            projectileType, damage, knockback, player.whoAmI);

        if (index < 0 || index >= Main.maxProjectiles)
            return;

        Projectile projectile = Main.projectile[index];
        projectile.friendly = true;
        projectile.hostile = false;
        projectile.owner = player.whoAmI;
        projectile.netUpdate = true;
    }
}
