using Mimic.Commands;
using Mimic.Core;
using Mimic.Visual;
using Terraria;
using TerrariaApi.Server;
using TShockAPI;

namespace Mimic.Plugin;

[ApiVersion(2, 1)]
public sealed class MimicPlugin : TerrariaPlugin
{
    private Command? _command;
    private SpeciesRegistry? _species;
    private TransformationManager? _transformations;

    public override string Name => "Mimic";
    public override string Author => "Shajs23224224";
    public override string Description => "Sistema independiente de mimetismo y transformación de criaturas.";
    public override Version Version => typeof(MimicPlugin).Assembly.GetName().Version ?? new Version(0, 1, 0);

    public MimicPlugin(Main game) : base(game)
    {
    }

    public override void Initialize()
    {
        _species = new SpeciesRegistry();
        _species.Register(new SpeciesDefinition(
            "SLIME_001",
            "Slime azul",
            "GELATINOUS",
            "Especie gelatinosa básica; sus habilidades se incorporarán en fases posteriores.",
            true));

        _transformations = new TransformationManager(_species, new DeferredVisualAdapter());
        var handler = new MimicCommand(_species, _transformations);
        _command = new Command("mimic.use", handler.Handle, "mimic");
        global::TShockAPI.Commands.ChatCommands.Add(_command);

        TShock.Log.ConsoleInfo("[Mimic] Núcleo cargado. Especies registradas: {0}. Adaptador visual: pendiente de validación.",
            _species.All.Count);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (_command is not null)
                global::TShockAPI.Commands.ChatCommands.Remove(_command);

            _transformations?.ClearAll();
            _command = null;
            _transformations = null;
            _species = null;
        }

        base.Dispose(disposing);
    }
}
