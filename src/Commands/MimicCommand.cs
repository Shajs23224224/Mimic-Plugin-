using Mimic.Core;
using TShockAPI;

namespace Mimic.Commands;

public sealed class MimicCommand
{
    private readonly SpeciesRegistry _species;
    private readonly TransformationManager _transformations;

    public MimicCommand(SpeciesRegistry species, TransformationManager transformations)
    {
        _species = species;
        _transformations = transformations;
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
                Transform(args, args.Parameters[1]);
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

    private void Transform(CommandArgs args, string speciesId)
    {
        // Friendly command alias; the registry keeps its stable internal ID.
        if (speciesId.Equals("slime", StringComparison.OrdinalIgnoreCase))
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
        player.SendInfoMessage("/mimic especies | transformar slime | revertir | estado");
    }
}
