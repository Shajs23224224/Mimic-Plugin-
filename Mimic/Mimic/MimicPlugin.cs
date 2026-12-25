using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using TerrariaApi.Server;
using TShockAPI;
using TShockAPI.Hooks;

namespace Mimic;

[ApiVersion(2, 1)]
public sealed class MimicPlugin : TerrariaPlugin
{
    private const string PermisoUsar = "mimic.use";
    private const string PermisoAdmin = "mimic.admin";
    private const int IntervaloRevision = 6;                              // 10 veces por segundo
    private const int IntervaloPulso = Catalogo.TicksPorSegundo;          // refresco cada 1 s
    private const int DuracionPulso = 2 * Catalogo.TicksPorSegundo;       // cada buff dura 2 s

    private sealed class Estado
    {
        public required Mimico Mimico;
        public bool EstabaBajo;
        public long FinTemporal;
        public long ProximoPulso;
    }

    private sealed record Guardado(string Mimic, string[] Originales);

    // La consola de TShock usa otro hilo: todo acceso al estado pasa por este candado.
    private readonly object _candado = new();
    private readonly Dictionary<int, Estado> _estados = new();
    private readonly Dictionary<string, long> _cooldowns = new();         // por nombre de jugador
    private Dictionary<string, Guardado> _guardados = new();
    private Catalogo _catalogo = new();
    private Command? _comando;
    private long _tick;

    private static string RutaConfig => Path.Combine(TShock.SavePath, "Mimic.json");
    private static string RutaDatos => Path.Combine(TShock.SavePath, "MimicData.json");

    public override string Name => "Mimic";
    public override string Author => "Yamasha";
    public override string Description => "Imita la apariencia y habilidades de enemigos.";
    public override Version Version => new(1, 0, 0);

    public MimicPlugin(Main game) : base(game) { }

    public override void Initialize()
    {
        try { _catalogo = Catalogo.Cargar(RutaConfig); }
        catch (Exception ex) { TShock.Log.ConsoleError($"[Mimic] Error en Mimic.json: {ex.Message}"); }

        try
        {
            if (File.Exists(RutaDatos))
                _guardados = JsonSerializer.Deserialize<Dictionary<string, Guardado>>(
                    File.ReadAllText(RutaDatos), Catalogo.Opciones) ?? new();
        }
        catch (Exception ex) { TShock.Log.ConsoleError($"[Mimic] Error en MimicData.json: {ex.Message}"); }

        _comando = new Command(PermisoUsar, AlComando, "mimic") { HelpText = "/mimic <enemigo> | off | list" };
        Commands.ChatCommands.Add(_comando);
        ServerApi.Hooks.GameUpdate.Register(this, AlActualizar);
        ServerApi.Hooks.ServerLeave.Register(this, AlSalir);
        ServerApi.Hooks.NetGreetPlayer.Register(this, AlEntrar);
        PlayerHooks.PlayerPostLogin += AlIniciarSesion;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (_comando != null) Commands.ChatCommands.Remove(_comando);
            ServerApi.Hooks.GameUpdate.Deregister(this, AlActualizar);
            ServerApi.Hooks.ServerLeave.Deregister(this, AlSalir);
            ServerApi.Hooks.NetGreetPlayer.Deregister(this, AlEntrar);
            PlayerHooks.PlayerPostLogin -= AlIniciarSesion;
        }
        base.Dispose(disposing);
    }

    // Ninguna excepción debe llegar al servidor.
    private void Seguro(Action accion)
    {
        try { lock (_candado) accion(); }
        catch (Exception ex) { TShock.Log.ConsoleError($"[Mimic] {ex}"); }
    }

    // ---------- Comandos ----------
    private void AlComando(CommandArgs args) => Seguro(() =>
    {
        var jugador = args.Player;
        var p = args.Parameters;
        var sub = p.Count > 0 ? p[0].ToLowerInvariant() : "";

        switch (sub)
        {
            case "":
                jugador.SendInfoMessage("Uso: /mimic <enemigo> [variante] | off | list | reload | give <jugador> <enemigo>");
                break;
            case "list":
                jugador.SendInfoMessage("Enemigos: " + string.Join(", ", _catalogo.Lista));
                break;
            case "reload":
                if (Exigir(jugador, PermisoAdmin)) Recargar(jugador);
                break;
            case "give":
                if (Exigir(jugador, PermisoAdmin)) Dar(jugador, p);
                break;
            case "off":
                if (!jugador.RealPlayer) jugador.SendErrorMessage("Solo para jugadores.");
                else if (Desactivar(jugador)) jugador.SendSuccessMessage("Mimic desactivado.");
                else jugador.SendErrorMessage("No tienes ningún mimic activo.");
                break;
            default:
                if (!jugador.RealPlayer) { jugador.SendErrorMessage("Solo para jugadores."); break; }
                var mimico = _catalogo.Buscar(string.Join(" ", p));
                if (mimico == null) jugador.SendErrorMessage("Ese enemigo no existe. Usa /mimic list.");
                else
                {
                    Activar(jugador, mimico);
                    jugador.SendSuccessMessage($"Ahora imitas a: {mimico.Nombre}");
                }
                break;
        }
    });

    private static bool Exigir(TSPlayer jugador, string permiso)
    {
        if (jugador.HasPermission(permiso)) return true;
        jugador.SendErrorMessage("No tienes permiso para eso.");
        return false;
    }

    private void Dar(TSPlayer autor, List<string> p)
    {
        if (p.Count < 3) { autor.SendErrorMessage("Uso: /mimic give <jugador> <enemigo>"); return; }
        var encontrados = TSPlayer.FindByNameOrID(p[1]);
        var mimico = _catalogo.Buscar(string.Join(" ", p.Skip(2)));
        if (encontrados.Count != 1) autor.SendErrorMessage("Jugador no encontrado o nombre ambiguo.");
        else if (mimico == null) autor.SendErrorMessage("Ese enemigo no existe.");
        else
        {
            Activar(encontrados[0], mimico);
            autor.SendSuccessMessage($"{encontrados[0].Name} ahora imita a {mimico.Nombre}.");
        }
    }

    private void Recargar(TSPlayer autor)
    {
        Catalogo nuevo;
        try { nuevo = Catalogo.Cargar(RutaConfig); }
        catch (Exception ex)
        {
            autor.SendErrorMessage($"Mimic.json inválido, se mantiene el anterior: {ex.Message}");
            return;
        }
        _catalogo = nuevo;

        foreach (var (indice, estado) in _estados.ToArray())
        {
            var jugador = TShock.Players[indice];
            if (jugador == null) continue;
            var mimico = nuevo.PorId(estado.Mimico.Id);
            if (mimico == null) Desactivar(jugador);
            else Activar(jugador, mimico);
        }
        autor.SendSuccessMessage("Mimic recargado.");
    }

    // ---------- Activar / desactivar ----------
    private void Activar(TSPlayer jugador, Mimico mimico)
    {
        bool habiaActivo = _estados.TryGetValue(jugador.Index, out var previo);
        if (previo != null) Detener(jugador, previo);

        // Si ya había mimic (o hay SSC), los colores actuales pueden estar teñidos: usar los guardados.
        var originales = (habiaActivo || Main.ServerSideCharacter) && _guardados.TryGetValue(jugador.Name, out var g)
            ? g.Originales
            : LeerColores(jugador.TPlayer);

        _guardados[jugador.Name] = new Guardado(mimico.Id, originales);
        Guardar();
        _estados[jugador.Index] = new Estado { Mimico = mimico };
        Pintar(jugador, mimico);
        foreach (var modulo in mimico.Modulos) modulo.AlActivar(jugador);
    }

    private bool Desactivar(TSPlayer jugador)
    {
        if (!_estados.Remove(jugador.Index, out var estado)) return false;
        Detener(jugador, estado);
        if (_guardados.Remove(jugador.Name, out var g))
        {
            PonerColores(jugador, g.Originales);
            Guardar();
        }
        return true;   // Los buffs caducan solos en 2 s como máximo.
    }

    private void Detener(TSPlayer jugador, Estado estado)
    {
        CortarTemporal(jugador.Name, estado);
        foreach (var modulo in estado.Mimico.Modulos) modulo.AlDesactivar(jugador);
    }

    // Si el efecto temporal se corta antes de tiempo, el cooldown empieza ya.
    private void CortarTemporal(string nombre, Estado estado)
    {
        if (estado.FinTemporal > _tick && estado.Mimico.Temporal is { } t)
            _cooldowns[nombre] = _tick + t.Cooldown;
        estado.FinTemporal = 0;
    }

    // ---------- Apariencia (colores) ----------
    private static string[] LeerColores(Player p) => new[]
    {
        p.skinColor, p.hairColor, p.shirtColor, p.underShirtColor, p.pantsColor, p.shoeColor
    }.Select(Catalogo.AHex).ToArray();

    private void Pintar(TSPlayer jugador, Mimico mimico)
    {
        if (mimico.Color is { } color)
            PonerColores(jugador, Enumerable.Repeat(Catalogo.AHex(color), 6).ToArray());
        else if (_guardados.TryGetValue(jugador.Name, out var g))
            PonerColores(jugador, g.Originales);
    }

    private static void PonerColores(TSPlayer jugador, string[] hex)
    {
        Color[] c = hex.Select(Catalogo.AColor).ToArray();
        var p = jugador.TPlayer;
        (p.skinColor, p.hairColor, p.shirtColor) = (c[0], c[1], c[2]);
        (p.underShirtColor, p.pantsColor, p.shoeColor) = (c[3], c[4], c[5]);
        // Sin SSC, el propio cliente ignora este paquete; los demás sí ven el cambio.
        NetMessage.SendData(MessageID.SyncPlayer, -1, -1, NetworkText.FromLiteral(jugador.Name), jugador.Index);
    }

    // ---------- Persistencia ----------
    private void Guardar()
    {
        try
        {
            var temporal = RutaDatos + ".tmp";
            File.WriteAllText(temporal, JsonSerializer.Serialize(_guardados, Catalogo.Opciones));
            File.Move(temporal, RutaDatos, true);
        }
        catch (Exception ex) { TShock.Log.ConsoleError($"[Mimic] No se pudo guardar: {ex.Message}"); }
    }

    // ---------- Hooks ----------
    private void AlEntrar(GreetPlayerEventArgs args) => Seguro(() => Restaurar(TShock.Players[args.Who]));

    // Con SSC, iniciar sesión sobrescribe los colores: hay que volver a pintar.
    private void AlIniciarSesion(PlayerPostLoginEventArgs e) => Seguro(() => Restaurar(e.Player));

    private void Restaurar(TSPlayer? jugador)
    {
        if (jugador == null) return;
        if (_estados.TryGetValue(jugador.Index, out var estado)) Pintar(jugador, estado.Mimico);
        else if (_guardados.TryGetValue(jugador.Name, out var g) && jugador.HasPermission(PermisoUsar)
                 && _catalogo.PorId(g.Mimic) is { } mimico)
            Activar(jugador, mimico);
    }

    private void AlSalir(LeaveEventArgs args) => Seguro(() =>
    {
        if (!_estados.Remove(args.Who, out var estado)) return;
        var jugador = TShock.Players[args.Who];
        if (jugador != null) Detener(jugador, estado);   // El mimic sigue guardado.
    });

    private void AlActualizar(EventArgs args)
    {
        if (++_tick % IntervaloRevision != 0) return;
        lock (_candado)
        {
            foreach (var (indice, estado) in _estados)
            {
                // try por jugador: el fallo de uno no afecta al resto.
                try
                {
                    var jugador = TShock.Players[indice];
                    if (jugador is { Active: true }) Actualizar(jugador, estado);
                }
                catch (Exception ex) { TShock.Log.ConsoleError($"[Mimic] {ex}"); }
            }
        }
    }

    private void Actualizar(TSPlayer jugador, Estado estado)
    {
        var p = jugador.TPlayer;
        if (jugador.Dead || p.dead || p.statLife <= 0)
        {
            CortarTemporal(jugador.Name, estado);
            estado.EstabaBajo = false;
            estado.ProximoPulso = 0;
            return;   // El mimic se mantiene para el respawn.
        }

        var m = estado.Mimico;
        bool bajo = m.UmbralPct > 0 && p.statLife * 100 <= p.statLifeMax * m.UmbralPct;

        // El temporal se activa solo al cruzar el umbral hacia abajo y sin cooldown.
        if (bajo && !estado.EstabaBajo && m.Temporal is { } t
            && _tick >= _cooldowns.GetValueOrDefault(jugador.Name))
        {
            estado.FinTemporal = _tick + t.Duracion;
            _cooldowns[jugador.Name] = estado.FinTemporal + t.Cooldown;   // cuenta al terminar
            if (!t.Reaplicar) jugador.SetBuff(t.Buff, t.Duracion);        // un solo esquive
            jugador.SendInfoMessage($"[Mimic] {t.Nombre} activado ({t.Duracion / Catalogo.TicksPorSegundo} s).");
        }
        if (bajo != estado.EstabaBajo) estado.ProximoPulso = 0;          // aplicar de inmediato
        estado.EstabaBajo = bajo;

        if (_tick >= estado.ProximoPulso)
        {
            estado.ProximoPulso = _tick + IntervaloPulso;
            bool temporalActivo = _tick < estado.FinTemporal;

            foreach (var buff in m.Permanentes) jugador.SetBuff(buff, DuracionPulso);
            if (bajo || temporalActivo)
                foreach (var buff in m.BuffsUmbral) jugador.SetBuff(buff, DuracionPulso);
            if (temporalActivo && m.Temporal is { Reaplicar: true } activo)
                jugador.SetBuff(activo.Buff, (int)Math.Min(DuracionPulso, estado.FinTemporal - _tick));
        }

        foreach (var modulo in m.Modulos) modulo.Actualizar(jugador, _tick);
    }
}
