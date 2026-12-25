using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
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
    private const int IntervaloRevision = 6;
    private const int IntervaloPulso = Catalogo.TicksPorSegundo;
    private const int DuracionPulso = 2 * Catalogo.TicksPorSegundo;
    private const int VanityHeadSlot = 10;

    private sealed class Estado
    {
        public required Mimico Mimico;
        public bool EstabaBajo;
        public long FinTemporal;
        public long ProximoPulso;
        public int VanityOriginal;
    }

    private sealed record Guardado(string Mimic, string[] Originales, int VanityOriginal = 0);

    private readonly object _candado = new();
    private readonly Dictionary<int, Estado> _estados = new();
    private readonly Dictionary<string, long> _cooldowns = new();
    private Dictionary<string, Guardado> _guardados = new();
    private Catalogo _catalogo = new();
    private Command? _comando;
    private long _tick;
    private static readonly FieldInfo? VolatileGelatinField =
        typeof(Player).GetField("volatileGelatin", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    private static readonly PropertyInfo? VolatileGelatinProperty =
        typeof(Player).GetProperty("volatileGelatin", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static string RutaConfig => Path.Combine(TShock.SavePath, "Mimic.json");
    private static string RutaDatos => Path.Combine(TShock.SavePath, "MimicData.json");

    public override string Name => "Mimic";
    public override string Author => "Yamasha";
    public override string Description => "Imita la apariencia y habilidades de enemigos.";
    public override Version Version => new(1, 1, 0);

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
        On.Terraria.Player.Hurt += AlRecibirDano;
        On.Terraria.Player.AddBuff += AlAgregarBuff;
        if (VolatileGelatinField == null && VolatileGelatinProperty == null)
            TShock.Log.ConsoleError("[Mimic] La versión de Terraria no expone volatileGelatin; se desactiva la réplica automática del accesorio.");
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
            On.Terraria.Player.Hurt -= AlRecibirDano;
            On.Terraria.Player.AddBuff -= AlAgregarBuff;
        }
        base.Dispose(disposing);
    }

    private void Seguro(Action accion)
    {
        try { lock (_candado) accion(); }
        catch (Exception ex) { TShock.Log.ConsoleError($"[Mimic] {ex}"); }
    }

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
                else { Activar(jugador, mimico); jugador.SendSuccessMessage($"Ahora imitas a: {mimico.Nombre}"); }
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
        else { Activar(encontrados[0], mimico); autor.SendSuccessMessage($"{encontrados[0].Name} ahora imita a {mimico.Nombre}."); }
    }

    private void Recargar(TSPlayer autor)
    {
        Catalogo nuevo;
        try { nuevo = Catalogo.Cargar(RutaConfig); }
        catch (Exception ex) { autor.SendErrorMessage($"Mimic.json inválido, se mantiene el anterior: {ex.Message}"); return; }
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

    private void Activar(TSPlayer jugador, Mimico mimico)
    {
        bool habiaActivo = _estados.TryGetValue(jugador.Index, out var previo);
        int vanityOriginal;
        string[] originales;
        if (previo != null)
        {
            vanityOriginal = previo.VanityOriginal;
            originales = _guardados.TryGetValue(jugador.Name, out var guardadoPrevio)
                ? guardadoPrevio.Originales : LeerColores(jugador.TPlayer);
            Detener(jugador, previo);
        }
        else
        {
            bool tieneGuardado = _guardados.TryGetValue(jugador.Name, out var guardado);
            vanityOriginal = tieneGuardado ? guardado!.VanityOriginal : ObtenerVanity(jugador.TPlayer);
            originales = (Main.ServerSideCharacter && tieneGuardado)
                ? guardado!.Originales : LeerColores(jugador.TPlayer);
        }

        _guardados[jugador.Name] = new Guardado(mimico.Id, originales, vanityOriginal);
        Guardar();
        var estado = new Estado { Mimico = mimico, VanityOriginal = vanityOriginal };
        _estados[jugador.Index] = estado;
        Pintar(jugador, mimico);
        AplicarVanity(jugador, mimico.VanityHead, vanityOriginal);
        AplicarRasgos(jugador.TPlayer, mimico);
        foreach (var modulo in mimico.Modulos) modulo.AlActivar(jugador);
    }

    private bool Desactivar(TSPlayer jugador)
    {
        if (!_estados.Remove(jugador.Index, out var estado)) return false;
        Detener(jugador, estado);
        if (_guardados.Remove(jugador.Name, out var g))
        {
            PonerColores(jugador, g.Originales);
            PonerVanity(jugador.TPlayer, g.VanityOriginal);
            Guardar();
        }
        return true;
    }

    private void Detener(TSPlayer jugador, Estado estado)
    {
        CortarTemporal(jugador.Name, estado);
        LimpiarRasgos(jugador.TPlayer, estado.Mimico);
        foreach (var modulo in estado.Mimico.Modulos) modulo.AlDesactivar(jugador);
    }

    private void CortarTemporal(string nombre, Estado estado)
    {
        if (estado.FinTemporal > _tick && estado.Mimico.Temporal is { } t)
            _cooldowns[nombre] = _tick + t.Cooldown;
        estado.FinTemporal = 0;
    }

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
        NetMessage.SendData(MessageID.SyncPlayer, -1, -1, NetworkText.FromLiteral(jugador.Name), jugador.Index);
    }

    private static int ObtenerVanity(Player p)
    {
        try { return p.armor[VanityHeadSlot].IsAir ? 0 : p.armor[VanityHeadSlot].type; }
        catch { return 0; }
    }

    private static void PonerVanity(Player p, int itemType)
    {
        if (itemType < 0) itemType = 0;
        var item = new Item();
        if (itemType > 0) item.SetDefaults(itemType);
        p.armor[VanityHeadSlot] = item;
        NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, p.whoAmI, VanityHeadSlot);
    }

    private static void AplicarVanity(TSPlayer jugador, int itemType, int vanityOriginal)
    {
        // Sustituye la máscara anterior; si la raza no define una, vuelve al vanity original.
        PonerVanity(jugador.TPlayer, itemType > 0 ? itemType : vanityOriginal);
    }

    private static void AplicarRasgos(Player p, Mimico m)
    {
        if (m.VolatileGelatin) SetVolatileGelatin(p, true);
    }

    private static void LimpiarRasgos(Player p, Mimico m)
    {
        if (m.VolatileGelatin) SetVolatileGelatin(p, false);
    }

    private static void SetVolatileGelatin(Player p, bool value)
    {
        try
        {
            if (VolatileGelatinField != null) VolatileGelatinField.SetValue(p, value);
            else VolatileGelatinProperty?.SetValue(p, value);
        }
        catch (Exception ex) { TShock.Log.ConsoleError($"[Mimic] No se pudo alternar Volatile Gelatin: {ex.Message}"); }
    }

    private void AlAgregarBuff(On.Terraria.Player.orig_AddBuff orig, Player self, int type, int timeToAdd, bool quiet, bool foodHack)
    {
        if (type == BuffID.Bleeding && self != null && self.whoAmI >= 0
            && _estados.TryGetValue(self.whoAmI, out var estado) && estado.Mimico.InmunidadSangrado)
            return;
        orig(self, type, timeToAdd, quiet, foodHack);
    }

    private double AlRecibirDano(On.Terraria.Player.orig_Hurt orig, Player self,
        PlayerDeathReason damageSource, int Damage, int hitDirection, bool pvp = false,
        bool quiet = false, int cooldownCounter = -1, bool dodgeable = true,
        float armorPenetration = 0f, float scalingArmorPenetration = 0f,
        float knockback = 4.5f)
    {
        try
        {
            if (self != null && self.whoAmI >= 0 && self.whoAmI < Main.maxPlayers
                && _estados.TryGetValue(self.whoAmI, out var estado)
                && estado.Mimico.InmunidadSlimes && !pvp
                && EsDanoDeSlime(damageSource))
                return 0d;
        }
        catch (Exception ex) { TShock.Log.ConsoleError($"[Mimic] Error al evaluar inmunidad Slime: {ex.Message}"); }
        return orig(self, damageSource, Damage, hitDirection, pvp, quiet, cooldownCounter,
            dodgeable, armorPenetration, scalingArmorPenetration, knockback);
    }

    private static bool EsDanoDeSlime(PlayerDeathReason source)
    {
        var tipo = source.GetType();
        int npcIndex = LeerIndice(source, tipo, "SourceNPCIndex");
        if (npcIndex >= 0 && npcIndex < Main.maxNPCs)
        {
            var npc = Main.npc[npcIndex];
            if (npc.active && EsNpcSlime(npc.type)) return true;
        }

        int projectileIndex = LeerIndice(source, tipo, "SourceProjectileIndex");
        if (projectileIndex >= 0 && projectileIndex < Main.maxProjectiles)
        {
            var projectile = Main.projectile[projectileIndex];
            if (projectile.active)
            {
                string? nombre = typeof(ProjectileID).GetFields(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(f => f.FieldType == typeof(int) && f.GetValue(null) is int id && id == projectile.type)?.Name;
                if (nombre != null && (nombre.Contains("Slime", StringComparison.OrdinalIgnoreCase)
                    || nombre.Contains("Gel", StringComparison.OrdinalIgnoreCase))) return true;
            }
        }
        return false;
    }

    private static int LeerIndice(object source, Type tipo, string nombre)
    {
        try
        {
            var miembro = tipo.GetProperty(nombre, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (miembro?.GetValue(source) is int p) return p;
            var campo = tipo.GetField(nombre, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (campo?.GetValue(source) is int c) return c;
        }
        catch { }
        return -1;
    }

    private static bool EsNpcSlime(int npcType)
    {
        if (npcType == NPCID.KingSlime) return true;
        return typeof(NPCID).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Any(f => f.FieldType == typeof(int) && f.GetValue(null) is int id && id == npcType
                && f.Name.Contains("Slime", StringComparison.OrdinalIgnoreCase));
    }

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

    private void AlEntrar(GreetPlayerEventArgs args) => Seguro(() => Restaurar(TShock.Players[args.Who]));
    private void AlIniciarSesion(PlayerPostLoginEventArgs e) => Seguro(() => Restaurar(e.Player));

    private void Restaurar(TSPlayer? jugador)
    {
        if (jugador == null) return;
        if (_estados.TryGetValue(jugador.Index, out var estado))
        {
            Pintar(jugador, estado.Mimico);
            AplicarVanity(jugador, estado.Mimico.VanityHead, estado.VanityOriginal);
            AplicarRasgos(jugador.TPlayer, estado.Mimico);
        }
        else if (_guardados.TryGetValue(jugador.Name, out var g) && jugador.HasPermission(PermisoUsar)
                 && _catalogo.PorId(g.Mimic) is { } mimico)
            Activar(jugador, mimico);
    }

    private void AlSalir(LeaveEventArgs args) => Seguro(() =>
    {
        if (!_estados.Remove(args.Who, out var estado)) return;
        var jugador = TShock.Players[args.Who];
        if (jugador != null) Detener(jugador, estado);
    });

    private void AlActualizar(EventArgs args)
    {
        if (++_tick % IntervaloRevision != 0) return;
        lock (_candado)
        {
            foreach (var (indice, estado) in _estados)
            {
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
            return;
        }

        AplicarRasgos(p, estado.Mimico);
        var m = estado.Mimico;
        bool bajo = m.UmbralPct > 0 && p.statLife * 100 <= p.statLifeMax * m.UmbralPct;
        if (bajo && !estado.EstabaBajo && m.Temporal is { } t
            && _tick >= _cooldowns.GetValueOrDefault(jugador.Name))
        {
            estado.FinTemporal = _tick + t.Duracion;
            _cooldowns[jugador.Name] = estado.FinTemporal + t.Cooldown;
            if (!t.Reaplicar) jugador.SetBuff(t.Buff, t.Duracion);
            jugador.SendInfoMessage($"[Mimic] {t.Nombre} activado ({t.Duracion / Catalogo.TicksPorSegundo} s).");
        }
        if (bajo != estado.EstabaBajo) estado.ProximoPulso = 0;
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
