namespace Mimic.Species.Slime;

/// <summary>Server-authoritative tuning values for the first Slime movement profile.</summary>
public sealed record GelatinousMovementSettings
{
    public float GroundAcceleration { get; init; } = 0.18f;
    public float AirAcceleration { get; init; } = 0.10f;
    public float MaximumHorizontalSpeed { get; init; } = 5.2f;
    public float GroundFriction { get; init; } = 0.82f;
    public float JumpVelocity { get; init; } = 7.4f;
    public float MinimumJumpIntervalTicks { get; init; } = 10f;
    public float LandingCompression { get; init; } = 0.28f;
    public float StretchOnRise { get; init; } = 0.16f;
    public float MaximumFallSpeed { get; init; } = 10f;
    public float LandingBounceFactor { get; init; } = 0.22f;
    public float MaximumLandingBounce { get; init; } = 3.2f;

    public void Validate()
    {
        if (GroundAcceleration <= 0 || AirAcceleration <= 0 ||
            MaximumHorizontalSpeed <= 0 || GroundFriction is <= 0 or > 1 ||
            JumpVelocity <= 0 || MinimumJumpIntervalTicks < 1 ||
            LandingCompression is < 0 or > 0.8f ||
            StretchOnRise is < 0 or > 0.8f || MaximumFallSpeed <= 0 ||
            LandingBounceFactor is < 0 or > 1 || MaximumLandingBounce < 0)
            throw new InvalidOperationException("La configuración de movimiento gelatinoso contiene valores fuera de rango.");
    }
}
