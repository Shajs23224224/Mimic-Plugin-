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
    private SlimeCombatController? _slimeCombat;
    private GelCoreController? _gelCore;
    private SlimeCloneController? _slimeClones;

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
        _gelCore = new GelCoreController(persistence: new GelCorePersistence(TShock.DB));
        _slimeClones = new SlimeCloneController();
        _slimeCombat = new SlimeCombatController(core: _gelCore);
        _slimeMovement.Landed += OnSlimeLanded;

        var handler = new MimicCommand(_species, _transformations, _slimeCombat, _gelCore, _slimeClones);

        // Mimic is a player self-service command. The permission-free overload
        // intentionally lets every connected player transform their own character.
        // Administrative privileges and /sudo are not required.
        _command = new Command(handler.Handle, "mimic");
        global::TShockAPI.Commands.ChatCommands.Add(_command);

        ServerApi.Hooks.GameUpdate.Register(this, OnGameUpdate);

        TShock.Log.ConsoleInfo("[Mimic] Núcleo cargado. Especies registradas: {0}. Movimiento gelatinoso: preparado; adaptador visual: pendiente.",
            _species.All.Count);
    }

    private void OnGameUpdate(EventArgs args)
    {
        if (_transformations is null || _slimeMovement is null || _slimeCombat is null)
            return;

        _transformations.PruneInactiveSessions();
        IReadOnlyCollection<TransformationSession> sessions = _transformations.ActiveSessions;
        _slimeMovement.Update(sessions);
        _gelCore?.Update(sessions);
        _slimeClones?.Update(sessions);
        _slimeCombat.Update(sessions);
        _slimeCombat.UpdateAutonomous(sessions);
    }

    private void OnSlimeLanded(int playerIndex)
    {
        if (_transformations is not null && _slimeCombat is not null)
            _slimeCombat.OnLanded(playerIndex, _transformations.ActiveSessions);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            ServerApi.Hooks.GameUpdate.Deregister(this, OnGameUpdate);

            if (_command is not null)
                global::TShockAPI.Commands.ChatCommands.Remove(_command);

            if (_slimeMovement is not null)
                _slimeMovement.Landed -= OnSlimeLanded;

            _slimeMovement?.Clear();
            _slimeCombat?.Clear();
            _slimeClones?.Clear();
            _gelCore?.Clear();
            _transformations?.ClearAll();
            _command = null;
            _slimeMovement = null;
            _slimeCombat = null;
            _slimeClones = null;
            _gelCore = null;
            _transformations = null;
            _species = null;
        }

        base.Dispose(disposing);
    }
}
