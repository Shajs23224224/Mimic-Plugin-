using Mimic.Core;
using Terraria;
using Terraria.ID;

namespace Mimic.Visual;

/// <summary>
/// Applies a locked vanity outfit to the real player. No proxy NPC is spawned:
/// the player remains the only controlled entity and keeps their actual armor,
/// accessories, inventory and movement.
/// </summary>
public sealed class DeferredVisualAdapter : ITransformationVisualAdapter
{
    private const int VanityHeadSlot = 10;
    private const int VanityBodySlot = 11;
    private const int VanityLegsSlot = 12;

    private sealed record VanitySnapshot(Item Head, Item Body, Item Legs, Item HeadDye, Item BodyDye, Item LegsDye);
    private readonly Dictionary<int, VanitySnapshot> _outfits = new();

    public bool IsReady => true;

    public bool TryBegin(Player player, SpeciesDefinition species, out string error)
    {
        error = string.Empty;
        if (player is null || !player.active || player.dead)
        {
            error = "Debes estar conectado y vivo para transformarte.";
            return false;
        }

        if (_outfits.ContainsKey(player.whoAmI))
        {
            error = "Ya tienes el atuendo Mimic aplicado.";
            return false;
        }

        if (player.armor is null || player.armor.Length <= VanityLegsSlot)
        {
            error = "El cliente/servidor no expone las ranuras de apariencia necesarias.";
            return false;
        }

        _outfits.Add(player.whoAmI, new VanitySnapshot(
            player.armor[VanityHeadSlot].Clone(),
            player.armor[VanityBodySlot].Clone(),
            player.armor[VanityLegsSlot].Clone(),
            player.dye[0].Clone(),
            player.dye[1].Clone(),
            player.dye[2].Clone()));

        ApplyLockedOutfit(player);
        return true;
    }

    /// <summary>
    /// Reassert the vanity outfit every server tick. If a client attempts to
    /// remove or replace any of the three pieces, the server restores them.
    /// </summary>
    public void Update()
    {
        foreach (int playerIndex in _outfits.Keys.ToArray())
        {
            if (playerIndex < 0 || playerIndex >= Main.maxPlayers)
            {
                _outfits.Remove(playerIndex);
                continue;
            }

            Player player = Main.player[playerIndex];
            if (player is null || !player.active)
            {
                _outfits.Remove(playerIndex);
                continue;
            }

            ApplyLockedOutfit(player);
        }
    }

    public void End(Player player, SpeciesDefinition species)
    {
        if (player is null || !_outfits.Remove(player.whoAmI, out VanitySnapshot? original))
            return;

        player.armor[VanityHeadSlot] = original.Head.Clone();
        player.armor[VanityBodySlot] = original.Body.Clone();
        player.armor[VanityLegsSlot] = original.Legs.Clone();
        player.dye[0] = original.HeadDye.Clone();
        player.dye[1] = original.BodyDye.Clone();
        player.dye[2] = original.LegsDye.Clone();

        SyncEquipment(player, VanityHeadSlot);
        SyncEquipment(player, VanityBodySlot);
        SyncEquipment(player, VanityLegsSlot);
        SyncPlayer(player);
    }

    private static void ApplyLockedOutfit(Player player)
    {
        bool changed = false;
        changed |= SetVanityItem(player, VanityHeadSlot, ItemID.KingSlimeMask);
        changed |= SetVanityItem(player, VanityBodySlot, ItemID.SpectreRobe);
        changed |= SetVanityItem(player, VanityLegsSlot, ItemID.SpectrePants);
        changed |= SetDye(player, 1, ItemID.GelDye);
        changed |= SetDye(player, 2, ItemID.GelDye);
        if (changed)
            SyncPlayer(player);
    }

    private static bool SetVanityItem(Player player, int slot, int itemType)
    {
        Item current = player.armor[slot];
        if (current.type == itemType && current.stack > 0)
            return false;

        current.SetDefaults(itemType);
        current.stack = 1;
        SyncEquipment(player, slot);
        return true;
    }

    private static bool SetDye(Player player, int slot, int dyeType)
    {
        Item current = player.dye[slot];
        if (current.type == dyeType && current.stack > 0)
            return false;

        current.SetDefaults(dyeType);
        current.stack = 1;
        return true;
    }

    private static void SyncPlayer(Player player)
    {
        NetMessage.SendData(MessageID.SyncPlayer, -1, -1, null, player.whoAmI);
    }

    private static void SyncEquipment(Player player, int slot)
    {
        Item item = player.armor[slot];
        NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null,
            player.whoAmI, slot, item.netID, item.prefix);
    }
}
