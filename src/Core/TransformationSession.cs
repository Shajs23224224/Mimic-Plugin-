namespace Mimic.Core;

/// <summary>
/// Runtime-only transformation intent. It is deliberately not persisted:
/// a server restart must never restore a half-created visual proxy.
/// </summary>
public sealed record TransformationSession(
    int PlayerIndex,
    string SpeciesId,
    DateTimeOffset StartedAtUtc);
