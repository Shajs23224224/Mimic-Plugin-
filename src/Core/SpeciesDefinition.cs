namespace Mimic.Core;

/// <summary>Immutable metadata for a registered Mimic species.</summary>
public sealed record SpeciesDefinition(
    string Id,
    string DisplayName,
    string Category,
    string Description,
    bool Enabled);
