namespace Mimic.Core;

/// <summary>
/// Central registry. Species IDs are normalized and unique, allowing future
/// species to be added without changing the transformation engine.
/// </summary>
public sealed class SpeciesRegistry
{
    private readonly Dictionary<string, SpeciesDefinition> _species =
        new(StringComparer.OrdinalIgnoreCase);

    public void Register(SpeciesDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        string id = NormalizeId(definition.Id);
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Species ID cannot be empty.", nameof(definition));

        if (!_species.TryAdd(id, definition with { Id = id }))
            throw new InvalidOperationException($"Species '{id}' is already registered.");
    }

    public bool TryGet(string id, out SpeciesDefinition definition) =>
        _species.TryGetValue(NormalizeId(id), out definition!);

    public IReadOnlyCollection<SpeciesDefinition> All =>
        _species.Values.OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();

    private static string NormalizeId(string? id) =>
        (id ?? string.Empty).Trim().ToUpperInvariant();
}
