namespace Mimic.Species.Slime;

/// <summary>Server-owned combat tuning for the Slime species.</summary>
public sealed record SlimeCombatSettings
{
    public int GelOrbDamage { get; init; } = 24;
    public int ThornDamage { get; init; } = 9;
    public int ThornCount { get; init; } = 3;
    public int SlamDamage { get; init; } = 32;
    public float ProjectileSpeed { get; init; } = 9f;
    public float ThornSpreadRadians { get; init; } = 0.22f;
    public float AbilityRangePixels { get; init; } = 260f;
    public float SlamRadiusPixels { get; init; } = 120f;
    public int GelOrbCooldownTicks { get; init; } = 35;
    public int ThornCooldownTicks { get; init; } = 90;
    public int SlamCooldownTicks { get; init; } = 150;
    public int GelOrbProjectileType { get; init; } = 515;
    public int ThornProjectileType { get; init; } = 24;

    public void Validate()
    {
        if (GelOrbDamage < 1 || ThornDamage < 1 || ThornCount is < 1 or > 8 ||
            SlamDamage < 1 || ProjectileSpeed is <= 0 or > 30 ||
            ThornSpreadRadians is < 0 or > 1 || AbilityRangePixels is < 32 or > 1000 ||
            SlamRadiusPixels is < 32 or > 400 ||
            GelOrbCooldownTicks < 1 || ThornCooldownTicks < 1 || SlamCooldownTicks < 1 ||
            GelOrbProjectileType <= 0 || ThornProjectileType <= 0)
            throw new InvalidOperationException("La configuración de combate Slime contiene valores fuera de rango.");
    }
}
