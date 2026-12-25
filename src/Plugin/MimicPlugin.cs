using Mimic.Commands;
using Mimic.Core;
using Mimic.Species.Slime;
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
    private GelatinousMovementController? _slimeMovement;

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
            "Especie gelatinosa con movilidad elástica.",
            true));

        _transformations = new TransformationManager(_species, new DeferredVisualAdapter());
        _slimeMovement = new GelatinousMovementController();
        var handler = new MimicCommand(_species, _transformations);
        _command = new Command("mimic.use", handler.Handle, "mimic");
        global::TShockAPI.Commands.ChatCommands.Add(_command);

        ServerApi.Hooks.GameUpdate.Register(this, OnGameUpdate);

        TShock.Log.ConsoleInfo("[Mimic] Núcleo cargado. Especies registradas: {0}. Movimiento gelatinoso: preparado; adaptador visual: pendiente.",
            _species.All.Count);
    }

    private void OnGameUpdate(EventArgs args)
    {
        if (_transformations is null || _slimeMovement is null)
            return;

        _slimeMovement.Update(_transformations.ActiveSessions);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ServerApi.Hooks.GameUpdate.Deregister(this, OnGameUpdate);

            if (_command is not null)
                global::TShockAPI.Commands.ChatCommands.Remove(_command);

            _slimeMovement?.Clear();
            _transformations?.ClearAll();
            _command = null;
            _slimeMovement = null;
            _transformations = null;
            _species = null;
        }

        base.Dispose(disposing);
    }
}
