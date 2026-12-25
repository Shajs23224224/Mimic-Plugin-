namespace Mimic.Species.Slime;

/// <summary>Limits and combat tuning for server-owned cellular clones.</summary>
public sealed record SlimeCloneSettings
{
    public int MaximumClonesPerOwner { get; init; } = 4;
    public int MaximumGeneration { get; init; } = 2;
    public int DivisionCooldownTicks { get; init; } = 900;
    public int CloneLifetimeTicks { get; init; } = 3600;
    public int CloneMaximumLife { get; init; } = 90;
    public int CloneDamage { get; init; } = 12;
    public int CloneAttackCooldownTicks { get; init; } = 45;
    public float FollowDistancePixels { get; init; } = 100f;
    public float FollowSpeed { get; init; } = 4.5f;
    public float AttackRangePixels { get; init; } = 48f;

    public void Validate()
    {
        if (MaximumClonesPerOwner is < 1 or > 8 || MaximumGeneration is < 0 or > 4 ||
            DivisionCooldownTicks < 60 || CloneLifetimeTicks < 60 ||
            CloneMaximumLife < 1 || CloneDamage < 1 || CloneAttackCooldownTicks < 1 ||
            FollowDistancePixels < 16 || FollowSpeed <= 0 || FollowSpeed > 12 ||
            AttackRangePixels < 16 || AttackRangePixels > 160)
            throw new InvalidOperationException("La configuración de clones Slime contiene valores fuera de rango.");
    }
}
