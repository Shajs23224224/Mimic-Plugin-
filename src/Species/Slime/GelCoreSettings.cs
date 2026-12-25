namespace Mimic.Species.Slime;

/// <summary>Server-side tuning for the Slime's cellular energy reserve.</summary>
public sealed record GelCoreSettings
{
    public float MaximumEnergy { get; init; } = 100f;
    public float InitialEnergy { get; init; } = 100f;
    public float PassiveRegenerationPerSecond { get; init; } = 4f;
    public float DivisionCost { get; init; } = 35f;
    public float VisualCloneCost { get; init; } = 15f;
    public float AbilityCost { get; init; } = 8f;

    public void Validate()
    {
        if (MaximumEnergy <= 0 || InitialEnergy < 0 || InitialEnergy > MaximumEnergy ||
            PassiveRegenerationPerSecond < 0 || DivisionCost <= 0 ||
            VisualCloneCost <= 0 || AbilityCost < 0)
            throw new InvalidOperationException("La configuración del Núcleo Gelatinoso no es válida.");
    }
}
