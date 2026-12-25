using Mimic.Core;
using Terraria;
using Terraria.ID;
using Terraria.DataStructures;

namespace Mimic.Visual;

/// <summary>
/// Server-side visual proxy for vanilla clients: the real player keeps movement
/// and input authority, is made invisible, and a friendly Blue Slime NPC mirrors
/// the player's position and velocity. No client mod is required.
/// </summary>
public sealed class DeferredVisualAdapter : ITransformationVisualAdapter
{
    private sealed record ProxyState(int NpcIndex, int OriginalInvisibilityTime);
    private readonly Dictionary<int, ProxyState> _proxies = new();
    private int _syncCounter;

    public bool IsReady => true;

    public bool TryBegin(Player player, SpeciesDefinition species, out string error)
    {
        error = string.Empty;
        if (player is null || !player.active || player.dead)
        {
            error = "Debes estar conectado y vivo para transformarte.";
            return false;
        }

        if (_proxies.ContainsKey(player.whoAmI))
        {
            error = "Ya existe una representación visual para este jugador.";
            return false;
        }

        int oldBuffIndex = player.FindBuffIndex(BuffID.Invisibility);
        int originalInvisibilityTime = oldBuffIndex >= 0 ? player.buffTime[oldBuffIndex] : 0;
        // NPC.NewNPC in Terraria 1.4.5.8 requires an IEntitySource.
        // The player is the parent of this server-created visual proxy.
        int npcIndex = NPC.NewNPC(
            new EntitySource_Parent(player),
            (int)player.position.X,
            (int)player.position.Y,
            NPCID.BlueSlime);

        if (npcIndex < 0 || npcIndex >= Main.maxNPCs)
        {
            error = "No hay espacio disponible para crear la representación Slime.";
            return false;
        }

        NPC proxy = Main.npc[npcIndex];
        proxy.aiStyle = -1;
        proxy.friendly = true;
        proxy.dontTakeDamage = true;
        proxy.damage = 0;
        proxy.lifeMax = 1;
        proxy.life = 1;
        proxy.noGravity = true;
        proxy.noTileCollide = true;
        proxy.velocity = player.velocity;
        proxy.netUpdate = true;

        _proxies.Add(player.whoAmI, new ProxyState(npcIndex, originalInvisibilityTime));
        player.AddBuff(BuffID.Invisibility, 2);
        NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npcIndex);
        return true;
    }

    public void Update()
    {
        _syncCounter++;
        bool synchronize = _syncCounter >= 4;
        if (synchronize)
            _syncCounter = 0;

        foreach ((int playerIndex, ProxyState state) in _proxies.ToArray())
        {
            if (playerIndex < 0 || playerIndex >= Main.maxPlayers ||
                state.NpcIndex < 0 || state.NpcIndex >= Main.maxNPCs)
                continue;

            Player player = Main.player[playerIndex];
            NPC proxy = Main.npc[state.NpcIndex];
            if (player is null)
            {
                // The player slot may already have been cleared by TShock.
                // Remove the orphaned proxy without dereferencing the player.
                _proxies.Remove(playerIndex);
                if (proxy.active && proxy.type == NPCID.BlueSlime)
                {
                    proxy.active = false;
                    proxy.netUpdate = true;
                    NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, state.NpcIndex);
                }
                continue;
            }

            if (!player.active || player.dead || !proxy.active ||
                proxy.type != NPCID.BlueSlime)
            {
                End(player, new SpeciesDefinition("SLIME_001", "Slime azul", "GELATINOUS",
                    "Especie gelatinosa.", true));
                continue;
            }

            player.AddBuff(BuffID.Invisibility, 2);
            proxy.Center = player.Center;
            proxy.velocity = player.velocity;
            proxy.direction = player.direction;
            proxy.spriteDirection = player.direction;
            if (synchronize)
            {
                proxy.netUpdate = true;
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, state.NpcIndex);
            }
        }
    }

    public void End(Player player, SpeciesDefinition species)
    {
        if (player is null)
            return;

        if (_proxies.Remove(player.whoAmI, out ProxyState? state))
        {
            if (state.NpcIndex >= 0 && state.NpcIndex < Main.maxNPCs)
            {
                NPC proxy = Main.npc[state.NpcIndex];
                if (proxy.active && proxy.type == NPCID.BlueSlime)
                {
                    proxy.active = false;
                    proxy.netUpdate = true;
                    NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, state.NpcIndex);
                }
            }

            player.ClearBuff(BuffID.Invisibility);
            if (state.OriginalInvisibilityTime > 0)
                player.AddBuff(BuffID.Invisibility, state.OriginalInvisibilityTime);
        }
    }
}
