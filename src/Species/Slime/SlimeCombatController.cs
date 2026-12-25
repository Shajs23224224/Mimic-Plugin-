using Mimic.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;

namespace Mimic.Species.Slime;

/// <summary>
/// Server-authoritative Slime abilities. Commands request abilities; this class
/// validates the active species session, cooldown, target and projectile owner.
/// </summary>
public sealed class SlimeCombatController
{
    private readonly SlimeCombatSettings _settings;
    private readonly Dictionary<(int Player, string Ability), int> _cooldowns = new();

    public SlimeCombatController(SlimeCombatSettings? settings = null)
    {
        _settings = settings ?? new SlimeCombatSettings();
        _settings.Validate();
    }

    public bool TryCastGelOrb(int playerIndex, IReadOnlyCollection<TransformationSession> sessions, out string message)
    {
        if (!CanCast(playerIndex, sessions, "gel", _settings.GelOrbCooldownTicks, out Player player, out message))
            return false;

        Vector2 direction = GetFacingDirection(player);
        SpawnFriendlyProjectile(player, _settings.GelOrbProjectileType, direction * _settings.ProjectileSpeed,
            _settings.GelOrbDamage, 2f);
        StartCooldown(playerIndex, "gel", _settings.GelOrbCooldownTicks);
        message = "Lanzaste una esfera gelatinosa.";
        return true;
    }

    public bool TryCastThorns(int playerIndex, IReadOnlyCollection<TransformationSession> sessions, out string message)
    {
        if (!CanCast(playerIndex, sessions, "espinas", _settings.ThornCooldownTicks, out Player player, out message))
            return false;

        Vector2 forward = GetFacingDirection(player);
        float half = _settings.ThornSpreadRadians * (_settings.ThornCount - 1) / 2f;
        for (int i = 0; i < _settings.ThornCount; i++)
        {
            float angle = -half + _settings.ThornSpreadRadians * i;
            float cosine = MathF.Cos(angle);
            float sine = MathF.Sin(angle);
            Vector2 rotated = new(forward.X * cosine - forward.Y * sine,
                forward.X * sine + forward.Y * cosine);
            Vector2 velocity = rotated * (_settings.ProjectileSpeed * 0.9f);
            SpawnFriendlyProjectile(player, _settings.ThornProjectileType, velocity,
                _settings.ThornDamage, 1.5f);
        }

        StartCooldown(playerIndex, "espinas", _settings.ThornCooldownTicks);
        message = $"Disparaste {_settings.ThornCount} espinas gelatinosas.";
        return true;
    }

    public bool TryCastSlam(int playerIndex, IReadOnlyCollection<TransformationSession> sessions, out string message)
    {
        if (!CanCast(playerIndex, sessions, "impacto", _settings.SlamCooldownTicks, out Player player, out message))
            return false;

        int direction = player.direction == 0 ? 1 : player.direction;
        Vector2 center = player.Center;
        int hits = 0;

        foreach (NPC npc in Main.npc)
        {
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            if (Vector2.DistanceSquared(center, npc.Center) > _settings.SlamRadiusPixels * _settings.SlamRadiusPixels)
                continue;

            npc.StrikeNPC(new NPC.HitInfo
            {
                Damage = _settings.SlamDamage,
                Knockback = 5f,
                HitDirection = direction,
                Crit = false
            });
            hits++;
        }

        StartCooldown(playerIndex, "impacto", _settings.SlamCooldownTicks);
        message = hits == 0
            ? "Golpeaste el suelo, pero no había enemigos dentro del radio."
            : $"Impacto gelatinoso: alcanzaste {hits} enemigo(s).";
        return true;
    }

    public void Update(IReadOnlyCollection<TransformationSession> sessions)
    {
        var active = sessions
            .Where(s => s.SpeciesId.Equals("SLIME_001", StringComparison.OrdinalIgnoreCase))
            .Select(s => s.PlayerIndex)
            .ToHashSet();

        foreach (var key in _cooldowns.Keys.ToArray())
        {
            if (!active.Contains(key.Player) || _cooldowns[key] <= 1)
                _cooldowns.Remove(key);
            else
                _cooldowns[key]--;
        }
    }

    public void Clear() => _cooldowns.Clear();

    private bool CanCast(
        int playerIndex,
        IReadOnlyCollection<TransformationSession> sessions,
        string ability,
        int cooldownTicks,
        out Player player,
        out string message)
    {
        player = null!;
        if (playerIndex < 0 || playerIndex >= Main.maxPlayers ||
            !sessions.Any(s => s.PlayerIndex == playerIndex &&
                s.SpeciesId.Equals("SLIME_001", StringComparison.OrdinalIgnoreCase)))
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

        if (_cooldowns.TryGetValue((playerIndex, ability), out int remaining) && remaining > 0)
        {
            message = $"Habilidad en enfriamiento: {remaining} tick(s).";
            return false;
        }

        message = string.Empty;
        return true;
    }

    private void StartCooldown(int playerIndex, string ability, int ticks) =>
        _cooldowns[(playerIndex, ability)] = ticks;

    private static Vector2 GetFacingDirection(Player player) =>
        new(player.direction == 0 ? 1f : player.direction, 0f);

    private static void SpawnFriendlyProjectile(Player player, int projectileType, Vector2 velocity, int damage, float knockback)
    {
        int index = Projectile.NewProjectile(
            player.GetSource_FromThis(),
            player.Center.X,
            player.Center.Y,
            velocity.X,
            velocity.Y,
            projectileType,
            damage,
            knockback,
            player.whoAmI);

        if (index < 0 || index >= Main.maxProjectiles)
            return;

        Projectile projectile = Main.projectile[index];
        projectile.friendly = true;
        projectile.hostile = false;
        projectile.owner = player.whoAmI;
        projectile.netUpdate = true;
    }
}
