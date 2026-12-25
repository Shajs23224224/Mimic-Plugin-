using Mimic.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Mimic.Species.Slime;

/// <summary>
/// Owns every NPC proxy spawned by cellular division. All proxies are tracked
/// by owner and are removed on expiry, owner disconnect/death, reversion or unload.
/// </summary>
public sealed class SlimeCloneController
{
    private enum CloneKind { Visual, Combat }

    private sealed class CloneState
    {
        public int NpcIndex;
        public int OwnerIndex;
        public CloneKind Kind;
        public int Generation;
        public int RemainingTicks;
        public int AttackTicks;
    }

    private readonly SlimeCloneSettings _settings;
    private readonly Dictionary<int, List<CloneState>> _clones = new();
    private readonly Dictionary<int, int> _divisionCooldowns = new();

    public SlimeCloneController(SlimeCloneSettings? settings = null)
    {
        _settings = settings ?? new SlimeCloneSettings();
        _settings.Validate();
    }

    public int GetCloneCount(int ownerIndex) =>
        _clones.TryGetValue(ownerIndex, out List<CloneState>? list) ? list.Count : 0;

    public bool TryDivide(int ownerIndex, IReadOnlyCollection<TransformationSession> sessions,
        GelCoreController core, out string message)
    {
        if (!IsEligibleOwner(ownerIndex, sessions, out message))
            return false;

        if (_divisionCooldowns.TryGetValue(ownerIndex, out int cooldown) && cooldown > 0)
        {
            message = $"La división celular está en enfriamiento: {cooldown / 60f:0.#} s.";
            return false;
        }

        if (GetCloneCount(ownerIndex) >= _settings.MaximumClonesPerOwner)
        {
            message = $"Has alcanzado el límite de {_settings.MaximumClonesPerOwner} clones.";
            return false;
        }

        if (!core.TryConsume(ownerIndex, core.DivisionCost))
        {
            message = $"Energía insuficiente. La división cuesta {core.DivisionCost:0.#} unidades.";
            return false;
        }

        if (!TrySpawn(ownerIndex, CloneKind.Combat, 0, out string spawnError))
        {
            // Refund if the server has no free NPC slot.
            core.TryRefund(ownerIndex, core.DivisionCost);
            message = spawnError;
            return false;
        }

        _divisionCooldowns[ownerIndex] = _settings.DivisionCooldownTicks;
        message = "¡División celular completada! Nació un clon de combate.";
        return true;
    }

    public bool TryCreateVisualClone(int ownerIndex, IReadOnlyCollection<TransformationSession> sessions,
        GelCoreController core, out string message)
    {
        if (!IsEligibleOwner(ownerIndex, sessions, out message))
            return false;

        if (GetCloneCount(ownerIndex) >= _settings.MaximumClonesPerOwner)
        {
            message = $"Has alcanzado el límite de {_settings.MaximumClonesPerOwner} clones.";
            return false;
        }

        if (!core.TryConsume(ownerIndex, core.VisualCloneCost))
        {
            message = $"Energía insuficiente. El clon visual cuesta {core.VisualCloneCost:0.#} unidades.";
            return false;
        }

        if (!TrySpawn(ownerIndex, CloneKind.Visual, 0, out string spawnError))
        {
            core.TryRefund(ownerIndex, core.VisualCloneCost);
            message = spawnError;
            return false;
        }

        message = "Clon visual creado. Seguirá tus movimientos.";
        return true;
    }

    public void Update(IReadOnlyCollection<TransformationSession> sessions)
    {
        var activeOwners = sessions
            .Where(s => s.SpeciesId.Equals("SLIME_001", StringComparison.OrdinalIgnoreCase))
            .Select(s => s.PlayerIndex)
            .ToHashSet();

        foreach (int owner in _divisionCooldowns.Keys.ToArray())
        {
            if (!activeOwners.Contains(owner) || _divisionCooldowns[owner] <= 1)
                _divisionCooldowns.Remove(owner);
            else
                _divisionCooldowns[owner]--;
        }

        foreach (int owner in _clones.Keys.ToArray())
        {
            if (!activeOwners.Contains(owner) || owner < 0 || owner >= Main.maxPlayers ||
                !Main.player[owner].active || Main.player[owner].dead)
            {
                RemoveOwner(owner);
                continue;
            }

            List<CloneState> list = _clones[owner];
            foreach (CloneState clone in list.ToArray())
            {
                if (!IsTrackedNpc(clone))
                {
                    list.Remove(clone);
                    continue;
                }

                NPC npc = Main.npc[clone.NpcIndex];
                if (--clone.RemainingTicks <= 0 || !npc.active || npc.life <= 0)
                {
                    Deactivate(npc);
                    list.Remove(clone);
                    continue;
                }

                if (clone.AttackTicks > 0)
                    clone.AttackTicks--;

                UpdateClone(npc, Main.player[owner], clone);
            }

            if (list.Count == 0)
                _clones.Remove(owner);
        }
    }

    public void RemoveOwner(int ownerIndex)
    {
        if (_clones.TryGetValue(ownerIndex, out List<CloneState>? list))
        {
            foreach (CloneState clone in list)
                if (IsTrackedNpc(clone))
                    Deactivate(Main.npc[clone.NpcIndex]);
            _clones.Remove(ownerIndex);
        }
        _divisionCooldowns.Remove(ownerIndex);
    }

    public void Clear()
    {
        foreach (int owner in _clones.Keys.ToArray())
            RemoveOwner(owner);
        _divisionCooldowns.Clear();
    }

    private bool TrySpawn(int ownerIndex, CloneKind kind, int generation, out string message)
    {
        Player owner = Main.player[ownerIndex];
        int x = (int)owner.Center.X;
        int y = (int)owner.Center.Y;
        int index = NPC.NewNPC(null!, x, y, NPCID.BlueSlime);
        if (index < 0 || index >= Main.maxNPCs || !Main.npc[index].active)
        {
            message = "No hay espacios NPC disponibles para crear otro clon.";
            return false;
        }

        NPC npc = Main.npc[index];
        npc.friendly = true;
        npc.dontTakeDamage = false;
        npc.damage = kind == CloneKind.Combat ? _settings.CloneDamage : 0;
        npc.lifeMax = _settings.CloneMaximumLife;
        npc.life = npc.lifeMax;
        npc.defense = 0;
        npc.aiStyle = -1;
        npc.target = ownerIndex;
        // Reserve an AI slot as an ownership marker so a recycled NPC slot
        // can never cause Mimic to move or deactivate an unrelated creature.
        npc.ai[3] = OwnershipMarker(ownerIndex);
        npc.timeLeft = _settings.CloneLifetimeTicks;
        npc.netUpdate = true;

        if (!_clones.TryGetValue(ownerIndex, out List<CloneState>? list))
        {
            list = new List<CloneState>();
            _clones.Add(ownerIndex, list);
        }

        list.Add(new CloneState
        {
            NpcIndex = index,
            OwnerIndex = ownerIndex,
            Kind = kind,
            Generation = generation,
            RemainingTicks = _settings.CloneLifetimeTicks
        });

        message = string.Empty;
        return true;
    }

    private void UpdateClone(NPC npc, Player owner, CloneState clone)
    {
        if (clone.Kind == CloneKind.Visual)
        {
            Vector2 offset = new(owner.direction * -36f, -12f);
            MoveToward(npc, owner.Center + offset, _settings.FollowSpeed);
            return;
        }

        NPC? target = FindTarget(npc.Center, _settings.FollowDistancePixels * 2f);
        if (target is null)
        {
            MoveToward(npc, owner.Center + new Vector2(owner.direction * -48f, -8f),
                _settings.FollowSpeed * 0.85f);
            return;
        }

        float distance = Vector2.Distance(npc.Center, target.Center);
        if (distance > _settings.AttackRangePixels)
            MoveToward(npc, target.Center, _settings.FollowSpeed + 1f);
        else
        {
            npc.velocity *= 0.75f;
            if (clone.AttackTicks <= 0)
            {
                target.StrikeNPC(_settings.CloneDamage, 2f,
                    target.Center.X >= npc.Center.X ? 1 : -1, false);
                clone.AttackTicks = _settings.CloneAttackCooldownTicks;
                npc.netUpdate = true;
            }
        }
    }

    private static void MoveToward(NPC npc, Vector2 destination, float speed)
    {
        Vector2 delta = destination - npc.Center;
        if (delta.LengthSquared() > 28f * 28f)
        {
            Vector2 desired = Vector2.Normalize(delta) * speed;
            npc.velocity = Vector2.Lerp(npc.velocity, desired, 0.12f);
        }
        else
            npc.velocity *= 0.8f;

        npc.netUpdate = true;
    }

    private static NPC? FindTarget(Vector2 center, float range)
    {
        NPC? nearest = null;
        float best = range * range;
        foreach (NPC npc in Main.npc)
        {
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;

            float distance = Vector2.DistanceSquared(center, npc.Center);
            if (distance < best)
            {
                best = distance;
                nearest = npc;
            }
        }
        return nearest;
    }

    private bool IsEligibleOwner(int ownerIndex, IReadOnlyCollection<TransformationSession> sessions,
        out string message)
    {
        if (ownerIndex < 0 || ownerIndex >= Main.maxPlayers ||
            !sessions.Any(s => s.PlayerIndex == ownerIndex &&
                s.SpeciesId.Equals("SLIME_001", StringComparison.OrdinalIgnoreCase)))
        {
            message = "La clonación requiere una transformación Slime Azul activa.";
            return false;
        }

        Player player = Main.player[ownerIndex];
        if (!player.active || player.dead)
        {
            message = "Debes estar vivo y conectado para dividirte.";
            return false;
        }

        message = string.Empty;
        return true;
    }

    private static float OwnershipMarker(int ownerIndex) => -(ownerIndex + 1);

    private static bool IsTrackedNpc(CloneState clone)
    {
        if (clone.NpcIndex < 0 || clone.NpcIndex >= Main.maxNPCs)
            return false;

        NPC npc = Main.npc[clone.NpcIndex];
        return npc.active && npc.type == NPCID.BlueSlime && npc.aiStyle == -1 &&
            Math.Abs(npc.ai[3] - OwnershipMarker(clone.OwnerIndex)) < 0.01f;
    }

    private static void Deactivate(NPC npc)
    {
        npc.active = false;
        npc.life = 0;
        npc.netUpdate = true;
    }
}
