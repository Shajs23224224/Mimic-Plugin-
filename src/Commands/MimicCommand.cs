using Mimic.Core;
using Mimic.Species.Slime;
using TShockAPI;

namespace Mimic.Commands;

public sealed class MimicCommand
{
    private readonly SpeciesRegistry _species;
    private readonly TransformationManager _transformations;
    private readonly SlimeCombatController _slimeCombat;
    private readonly GelCoreController _gelCore;
    private readonly SlimeCloneController _slimeClones;

    public MimicCommand(SpeciesRegistry species, TransformationManager transformations,
        SlimeCombatController slimeCombat, GelCoreController gelCore, SlimeCloneController slimeClones)
    {
        _species = species;
        _transformations = transformations;
        _slimeCombat = slimeCombat;
        _gelCore = gelCore;
        _slimeClones = slimeClones;
    }

    public void Handle(CommandArgs args)
    {
        if (args.Parameters.Count == 0)
        {
            Help(args.Player);
            return;
        }

        string action = args.Parameters[0].ToLowerInvariant();
        switch (action)
        {
            case "ayuda":
            case "help":
                Help(args.Player);
                break;
            case "especies":
            case "species":
                ListSpecies(args.Player);
                break;
            case "transformar":
            case "transform":
                if (args.Parameters.Count < 2)
                {
                    args.Player.SendErrorMessage("Uso: /mimic transformar <especie>");
                    return;
                }
                Transform(args, string.Join(" ", args.Parameters.Skip(1)));
                break;
            case "slime":
                Transform(args, "SLIME_001");
                break;
            case "habilidad":
            case "ability":
                CastAbility(args);
                break;
            case "dividir":
            case "division":
                if (_slimeClones.TryDivide(args.Player.Index, _transformations.ActiveSessions, _gelCore, out string divisionMessage))
                    args.Player.SendSuccessMessage(divisionMessage);
                else
                    args.Player.SendErrorMessage(divisionMessage);
                break;
            case "clon":
                if (args.Parameters.Count < 2 || !args.Parameters[1].Equals("visual", StringComparison.OrdinalIgnoreCase))
                {
                    args.Player.SendInfoMessage("Uso: /mimic clon visual");
                    return;
                }
                if (_slimeClones.TryCreateVisualClone(args.Player.Index, _transformations.ActiveSessions, _gelCore, out string cloneMessage))
                    args.Player.SendSuccessMessage(cloneMessage);
                else
                    args.Player.SendErrorMessage(cloneMessage);
                break;
            case "energia":
            case "energy":
                if (!_transformations.TryGetSession(args.Player.Index, out TransformationSession energySession) ||
                    !energySession.SpeciesId.Equals("SLIME_001", StringComparison.OrdinalIgnoreCase))
                {
                    args.Player.SendErrorMessage("El Núcleo Gelatinoso requiere una transformación Slime activa.");
                    return;
                }
                args.Player.SendInfoMessage($"Núcleo Gelatinoso: {_gelCore.GetEnergy(args.Player.Index):0.#}/{_gelCore.MaximumEnergy:0.#} energía | Clones: {_slimeClones.GetCloneCount(args.Player.Index)}.");
                break;
            case "revertir":
            case "revert":
                if (_transformations.TryEnd(args.Player.Index, out string endMessage))
                    args.Player.SendSuccessMessage(endMessage);
                else
                    args.Player.SendErrorMessage(endMessage);
                break;
            case "estado":
            case "status":
                if (_transformations.TryGetSession(args.Player.Index, out TransformationSession session))
                    args.Player.SendInfoMessage($"Transformación activa: {session.SpeciesId} desde {session.StartedAtUtc:O}.");
                else
                    args.Player.SendInfoMessage("No tienes una transformación activa.");
                break;
            default:
                Help(args.Player);
                break;
        }
    }

    private void CastAbility(CommandArgs args)
    {
        if (args.Parameters.Count < 2)
        {
            args.Player.SendInfoMessage("Uso: /mimic habilidad <gel|espinas|impacto>");
            return;
        }

        string ability = args.Parameters[1].ToLowerInvariant();
        bool success;
        string message;
        var sessions = _transformations.ActiveSessions;
        switch (ability)
        {
            case "gel":
            case "esfera":
                success = _slimeCombat.TryCastGelOrb(args.Player.Index, sessions, out message);
                break;
            case "espinas":
            case "thorn":
                success = _slimeCombat.TryCastThorns(args.Player.Index, sessions, out message);
                break;
            case "impacto":
            case "slam":
                success = _slimeCombat.TryCastSlam(args.Player.Index, sessions, out message);
                break;
            default:
                args.Player.SendErrorMessage("Habilidad desconocida. Usa gel, espinas o impacto.");
                return;
        }

        if (success)
            args.Player.SendSuccessMessage(message);
        else
            args.Player.SendErrorMessage(message);
    }

    private void Transform(CommandArgs args, string speciesId)
    {
        // Friendly command alias; the registry keeps its stable internal ID.
        if (speciesId.Equals("slime", StringComparison.OrdinalIgnoreCase) ||
            speciesId.Equals("slime azul", StringComparison.OrdinalIgnoreCase) ||
            speciesId.Equals("azul", StringComparison.OrdinalIgnoreCase))
            speciesId = "SLIME_001";

        if (_transformations.TryBegin(args.Player.Index, speciesId, out string message))
            args.Player.SendSuccessMessage(message);
        else
            args.Player.SendErrorMessage(message);
    }

    private void ListSpecies(TSPlayer player)
    {
        player.SendInfoMessage("Especies registradas en Mimic:");
        foreach (SpeciesDefinition species in _species.All)
        {
            string status = species.Enabled ? "habilitada" : "deshabilitada";
            player.SendInfoMessage($"- {species.Id}: {species.DisplayName} ({status}) — {species.Description}");
        }
    }

    private static void Help(TSPlayer player)
    {
        player.SendInfoMessage("Mimic — comandos:");
        player.SendInfoMessage("/mimic slime azul — transformarte en Slime Azul");
        player.SendInfoMessage("/mimic transformar <especie> | especies | revertir | estado");
        player.SendInfoMessage("/mimic dividir | clon visual | energia");
        player.SendInfoMessage("Las habilidades del Slime se activan automáticamente al detectar enemigos y al aterrizar.");
    }
}
