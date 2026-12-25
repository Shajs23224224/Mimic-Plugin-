using Mimic.Core;
using Terraria;

namespace Mimic.Visual;

/// <summary>
/// Boundary between transformation state and Terraria's networked presentation.
/// The adapter owns proxy creation, visibility, synchronization and cleanup.
/// </summary>
public interface ITransformationVisualAdapter
{
    bool IsReady { get; }
    bool TryBegin(Player player, SpeciesDefinition species, out string error);
    void Update();
    void End(Player player, SpeciesDefinition species);
}
