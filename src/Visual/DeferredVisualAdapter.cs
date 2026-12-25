using Mimic.Core;
using Terraria;

namespace Mimic.Visual;

/// <summary>
/// Safe Phase 1 placeholder. It refuses to start a partial transformation
/// until a real NPC/player proxy has been validated against vanilla clients.
/// </summary>
public sealed class DeferredVisualAdapter : ITransformationVisualAdapter
{
    public bool IsReady => false;

    public bool TryBegin(Player player, SpeciesDefinition species, out string error)
    {
        error = "La representación visual de NPC-jugador todavía está en validación. No se inició una transformación parcial.";
        return false;
    }

    public void End(Player player, SpeciesDefinition species)
    {
        // No visual entity is created by this adapter.
    }
}
