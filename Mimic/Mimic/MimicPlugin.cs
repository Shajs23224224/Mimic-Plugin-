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
        public int VanityDyeOriginal;
        public bool ReboteHabilitado = true;
        public long ProximoCambioVariante;
        public long ProximaHabilidad;
        public long ProximoRebote;
        public long ProximoBurst;
        public long FinImpulso;
        public long FinGuardia;
        public long UltimoPolvo;
        public int CicloArcoiris;
        public bool PisotonPendiente;
        public readonly List<int> SlimeMinions = new();
    }

    private sealed record Guardado(string Mimic, string[] Originales, int VanityOriginal = 0, int? VanityDyeOriginal = null);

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
    public override Version Version => new(1, 3, 0);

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
        On.Terraria.Player.ResetEffects += AlResetEffects;
        if (VolatileGelatinField == null && VolatileGelatinProperty == null)
            TShock.Log.ConsoleError("[Mimic] La versión de Terraria no expone volatileGelatin; se desactiva la réplica automática del accesorio.");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var estado in _estados.Values) LimpiarSlimeMinions(estado);
            _estados.Clear();
            if (_comando != null) Commands.ChatCommands.Remove(_comando);
            ServerApi.Hooks.GameUpdate.Deregister(this, AlActualizar);
            ServerApi.Hooks.ServerLeave.Deregister(this, AlSalir);
            ServerApi.Hooks.NetGreetPlayer.Deregister(this, AlEntrar);
            PlayerHooks.PlayerPostLogin -= AlIniciarSesion;
            On.Terraria.Player.Hurt -= AlRecibirDano;
            On.Terraria.Player.ResetEffects -= AlResetEffects;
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
                jugador.SendInfoMessage("Uso: /mimic <enemigo> [variante] | skill 1|2 | rebote on|off | off | list | reload | give <jugador> <enemigo>");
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
            case "skill":
            case "habilidad":
                if (!jugador.RealPlayer || !_estados.TryGetValue(jugador.Index, out var estadoSkill)
                    || !EsFamiliaSlime(estadoSkill.Mimico.Id))
                    jugador.SendErrorMessage("Necesitas una imitación Slime activa para usar habilidades.");
                else
                {
                    int slot = p.Count > 1 && int.TryParse(p[1], out var parsedSlot) ? parsedSlot : 1;
                    ActivarHabilidadSlime(jugador, estadoSkill, slot);
                }
                break;
            case "rebote":
            case "bounce":
                if (!jugador.RealPlayer || !_estados.TryGetValue(jugador.Index, out var estadoRebote)
                    || !EsFamiliaSlime(estadoRebote.Mimico.Id))
                    jugador.SendErrorMessage("Necesitas una imitación Slime activa.");
                else if (p.Count < 2 || (p[1] != "on" && p[1] != "off"))
                    jugador.SendInfoMessage("Uso: /mimic rebote on|off");
                else
                {
                    estadoRebote.ReboteHabilitado = p[1] == "on";
                    jugador.SendSuccessMessage($"Rebote {(estadoRebote.ReboteHabilitado ? "activado" : "desactivado")}.");
                }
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
                else if (_estados.TryGetValue(jugador.Index, out var actual)
                    && EsFamiliaSlime(actual.Mimico.Id) && EsFamiliaSlime(mimico.Id)
                    && actual.Mimico.Id != mimico.Id && _tick < actual.ProximoCambioVariante)
                    jugador.SendErrorMessage($"Cambio de variante en cooldown: {(actual.ProximoCambioVariante - _tick) / 60.0:0.0} s.");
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
        int vanityDyeOriginal;
        string[] originales;
        if (previo != null)
        {
            vanityOriginal = previo.VanityOriginal;
            vanityDyeOriginal = previo.VanityDyeOriginal;
            originales = _guardados.TryGetValue(jugador.Name, out var guardadoPrevio)
                ? guardadoPrevio.Originales : LeerColores(jugador.TPlayer);
            Detener(jugador, previo);
        }
        else
        {
            bool tieneGuardado = _guardados.TryGetValue(jugador.Name, out var guardado);
            vanityOriginal = tieneGuardado ? guardado!.VanityOriginal : ObtenerVanity(jugador.TPlayer);
            vanityDyeOriginal = tieneGuardado && guardado!.VanityDyeOriginal.HasValue
                ? guardado.VanityDyeOriginal.Value : ObtenerDyeVanity(jugador.TPlayer);
            originales = (Main.ServerSideCharacter && tieneGuardado)
                ? guardado!.Originales : LeerColores(jugador.TPlayer);
        }

        _guardados[jugador.Name] = new Guardado(mimico.Id, originales, vanityOriginal, vanityDyeOriginal);
        Guardar();
        var estado = new Estado
        {
            Mimico = mimico,
            VanityOriginal = vanityOriginal,
            VanityDyeOriginal = vanityDyeOriginal,
            ProximoCambioVariante = habiaActivo && previo != null
                && EsFamiliaSlime(previo.Mimico.Id) && EsFamiliaSlime(mimico.Id)
                ? _tick + 150 : 0
        };
        _estados[jugador.Index] = estado;
        Pintar(jugador, mimico);
        AplicarVanity(jugador, mimico.VanityHead, vanityOriginal, mimico.VanityDye, vanityDyeOriginal);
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
            PonerDyeVanity(jugador.TPlayer, g.VanityDyeOriginal ?? 0);
            Guardar();
        }
        return true;
    }

    private void Detener(TSPlayer jugador, Estado estado)
    {
        LimpiarSlimeMinions(estado);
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
        NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, p.whoAmI, 59 + VanityHeadSlot);
    }

    private static void AplicarVanity(TSPlayer jugador, int itemType, int vanityOriginal,
        int dyeType, int dyeOriginal)
    {
        // Reemplaza la máscara y su tinte para que la variante Slime conserve su color.
        PonerVanity(jugador.TPlayer, itemType > 0 ? itemType : vanityOriginal);
        PonerDyeVanity(jugador.TPlayer, dyeType > 0 ? dyeType : dyeOriginal);
    }

    private static int ObtenerDyeVanity(Player p)
    {
        try { return p.dye[0].IsAir ? 0 : p.dye[0].type; }
        catch { return 0; }
    }

    private static void PonerDyeVanity(Player p, int itemType)
    {
        var item = new Item();
        if (itemType > 0) item.SetDefaults(itemType);
        p.dye[0] = item;
        NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, p.whoAmI, 79);
    }

    private static void AplicarRasgos(Player p, Mimico m)
    {
        if (m.VolatileGelatin) SetVolatileGelatin(p, true);
        if (m.Vuelo) AplicarVuelo(p);
    }

    private static void AplicarVuelo(Player p)
    {
        // Wing slot 2 corresponde a Angel Wings en Terraria vanilla.
        // Se activa tanto la lógica de vuelo como la representación visual.
        const int wingSlotAngel = 2;
        p.wingsLogic = wingSlotAngel;
        p.wings = wingSlotAngel;
        p.wingTimeMax = 180; // 3 segundos de vuelo por carga.
        if (p.wingTime <= 0f) p.wingTime = p.wingTimeMax;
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

    private void AlResetEffects(On.Terraria.Player.orig_ResetEffects orig, Player self)
    {
        orig(self);
        if (self == null || self.whoAmI < 0 || !_estados.TryGetValue(self.whoAmI, out var estado)) return;
        if (estado.Mimico.InmunidadSangrado)
            self.buffImmune[BuffID.Bleeding] = true;
        if (estado.Mimico.VolatileGelatin)
            SetVolatileGelatin(self, true);
        if (estado.Mimico.Vuelo)
            AplicarVuelo(self);
        if (EsFamiliaSlime(estado.Mimico.Id))
        {
            if (estado.FinImpulso > _tick) self.AddBuff(ResolverBuff("Swiftness", BuffID.Swiftness), 2);
            string variante = VarianteSlime(estado.Mimico.Id);
            bool pasivaAntiknockback = variante is "spiked_jungle" or "spiked_ice" or "spiked_cave" or "king" or "queen";
            if ((estado.FinGuardia > _tick || pasivaAntiknockback) && EstaEnSuelo(self))
                EstablecerNoRetroceso(self, true);
        }
    }

    private double AlRecibirDano(On.Terraria.Player.orig_Hurt orig, Player self,
        PlayerDeathReason damageSource, int Damage, int hitDirection, bool pvp = false,
        bool quiet = false, bool crit = false, int cooldownCounter = -1, bool dodgeable = true)
    {
        try
        {
            if (self != null && self.whoAmI >= 0 && self.whoAmI < Main.maxPlayers
                && _estados.TryGetValue(self.whoAmI, out var estado)
                && EsFamiliaSlime(estado.Mimico.Id) && !pvp && EsDanoCaida(damageSource))
                return 0d;
            if (self != null && self.whoAmI >= 0 && self.whoAmI < Main.maxPlayers
                && _estados.TryGetValue(self.whoAmI, out estado)
                && estado.Mimico.InmunidadSlimes && !pvp
                && EsDanoDeSlime(damageSource))
                return 0d;
        }
        catch (Exception ex) { TShock.Log.ConsoleError($"[Mimic] Error al evaluar inmunidad Slime: {ex.Message}"); }
        double recibido = orig(self, damageSource, Damage, hitDirection, pvp, quiet, crit, cooldownCounter, dodgeable);
        if (self != null && self.whoAmI >= 0 && self.whoAmI < Main.maxPlayers
            && _estados.TryGetValue(self.whoAmI, out var golpeado)
            && EsFamiliaSlime(golpeado.Mimico.Id)
            && EsVariante(golpeado.Mimico.Id, "mother", "baby")
            && Damage >= Math.Max(10, self.statLifeMax2 / 12)
            && _tick >= golpeado.ProximoBurst)
        {
            golpeado.ProximoBurst = _tick + 240;
            golpeado.FinImpulso = _tick + 120;
            self.velocity.X += hitDirection == 0 ? 0f : -Math.Sign(hitDirection) * 3.5f;
            CrearPolvoSlime(self, VarianteSlime(golpeado.Mimico.Id), 16);
        }
        return recibido;
    }

    private static bool EsDanoCaida(PlayerDeathReason source) =>
        source.SourceOtherIndex == 0 || source.SourceOtherIndex == 3;

    private static bool EsDanoDeSlime(PlayerDeathReason source)
    {
        // Terraria entrega la entidad causante real: NPC por contacto o proyectil.
        if (source.TryGetCausingEntity(out Entity causante))
        {
            if (causante is NPC npc && npc.active && EsNpcSlime(npc.type))
                return true;

            if (causante is Projectile projectile && projectile.active)
            {
                string? nombre = typeof(ProjectileID).GetFields(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(f => f.FieldType == typeof(int)
                        && f.GetValue(null) is int id && id == projectile.type)?.Name;
                if (nombre != null && (nombre.Contains("Slime", StringComparison.OrdinalIgnoreCase)
                    || nombre.Contains("Gel", StringComparison.OrdinalIgnoreCase)))
                    return true;
            }
        }
        return false;
    }

    private static bool EsNpcSlime(int npcType)
    {
        if (npcType == NPCID.KingSlime) return true;
        return typeof(NPCID).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Any(f => f.FieldType == typeof(int) && f.GetValue(null) is int id && id == npcType
                && f.Name.Contains("Slime", StringComparison.OrdinalIgnoreCase));
    }


    private static bool EsFamiliaSlime(string id) =>
        id.Equals("slime", StringComparison.OrdinalIgnoreCase)
        || id.StartsWith("slime/", StringComparison.OrdinalIgnoreCase)
        || id.Equals("lava_slime", StringComparison.OrdinalIgnoreCase);

    private static string VarianteSlime(string id) =>
        id.Contains('/') ? id[(id.LastIndexOf('/') + 1)..] :
        id.Equals("lava_slime", StringComparison.OrdinalIgnoreCase) ? "lava" : "base";

    private static bool EsVariante(string id, params string[] variantes) =>
        variantes.Contains(VarianteSlime(id), StringComparer.OrdinalIgnoreCase);

    private void ActualizarSlime(TSPlayer jugador, Estado estado)
    {
        var p = jugador.TPlayer;
        string variante = VarianteSlime(estado.Mimico.Id);

        // Rebote de servidor: sólo ante contacto vertical descendente con suelo.
        if (estado.ReboteHabilitado && _tick >= estado.ProximoRebote
            && EstaEnSuelo(p) && p.velocity.Y == 0f && p.oldVelocity.Y >= 2.0f)
        {
            float fuerza = variante is "king" or "queen" ? 8.8f : variante == "pinky" ? 8.0f : 7.2f;
            p.velocity.Y = -fuerza;
            estado.ProximoRebote = _tick + 42;
            CrearPolvoSlime(p, variante, variante is "king" or "queen" ? 18 : 10);
            if (estado.PisotonPendiente)
            {
                AplicarPulsoNpc(p, variante is "king" or "queen" ? 190f : 145f,
                    variante is "king" or "queen" ? 6.0f : 4.5f, "Confused", 45);
                estado.PisotonPendiente = false;
            }
            if (variante == "lava") AplicarPulsoNpc(p, 100f, 3.0f, "OnFire", 90);
            else if (variante is "king" or "queen") AplicarPulsoNpc(p, 160f, 5.0f, "Slimed", 60);
            else if (variante == "rainbow") LimpiarDebuffsMenores(p);
        }

        if (variante == "rainbow" && _tick - estado.UltimoPolvo >= 24)
        {
            estado.UltimoPolvo = _tick;
            estado.CicloArcoiris = (estado.CicloArcoiris + 1) % 3;
            CrearPolvoSlime(p, estado.CicloArcoiris == 0 ? "pinky" :
                estado.CicloArcoiris == 1 ? "verde" : "azul", 2);
        }

        if (variante is "spiked_jungle" or "spiked_ice" or "spiked_cave"
            && EstaEnSuelo(p) && p.velocity.Y == 0f)
            EstablecerNoRetroceso(p, true);
        if (variante is "king" or "queen" && EstaEnSuelo(p))
            EstablecerNoRetroceso(p, true);

        ActualizarSlimeMinions(estado, p);
    }

    private void ActivarHabilidadSlime(TSPlayer jugador, Estado estado, int slot)
    {
        if (slot is < 1 or > 2)
        {
            jugador.SendErrorMessage("Uso: /mimic skill 1|2");
            return;
        }
        if (_tick < estado.ProximaHabilidad)
        {
            jugador.SendErrorMessage($"Habilidad en cooldown: {(estado.ProximaHabilidad - _tick) / 60.0:0.0} s.");
            return;
        }

        estado.ProximaHabilidad = _tick + 150; // cooldown compartido de 2,5 s
        Player p = jugador.TPlayer;
        string v = VarianteSlime(estado.Mimico.Id);
        if (slot == 1)
        {
            switch (v)
            {
                case "mother":
                    InvocarSlimeSenuelos(jugador, estado, 2);
                    break;
                case "lava":
                    DispararSlime(p, "FireArrow", new Vector2(p.direction * 7.5f, -4.0f), 22);
                    break;
                case "dungeon":
                    p.velocity.Y = Math.Max(p.velocity.Y, 13f);
                    estado.PisotonPendiente = true;
                    break;
                case "spiked_jungle":
                case "spiked_ice":
                case "spiked_cave":
                    DispararAbanicoSlime(p, v == "spiked_ice" ? "IceBolt" : "SpikyBall", 5, 18);
                    break;
                case "illuminant":
                    AplicarPulsoNpc(p, 170f, 2.0f, "Confused", 90);
                    CrearPolvoSlime(p, v, 22);
                    break;
                case "rainbow":
                    string[] arco = ["WoodenArrowFriendly", "FireArrow", "IceBolt"];
                    DispararSlime(p, arco[estado.CicloArcoiris % arco.Length],
                        new Vector2(p.direction * 8f, -1.5f), 20);
                    estado.CicloArcoiris = (estado.CicloArcoiris + 1) % 3;
                    CrearPolvoSlime(p, "rainbow", 14);
                    break;
                case "queen":
                case "king":
                    p.velocity.Y = Math.Max(p.velocity.Y, 14f);
                    estado.PisotonPendiente = true;
                    CrearPolvoSlime(p, v, 16);
                    break;
                case "pinky":
                    p.velocity.Y = -9.0f;
                    p.velocity.X += p.direction * 2.4f;
                    CrearPolvoSlime(p, v, 12);
                    break;
                case "baby":
                    DashSlime(p, 9.0f);
                    break;
                default:
                    p.velocity.Y = -9.0f;
                    p.velocity.X += p.direction * 1.8f;
                    CrearPolvoSlime(p, v, 10);
                    break;
            }
        }
        else
        {
            switch (v)
            {
                case "mother":
                case "baby":
                    AplicarPulsoNpc(p, 150f, 5.0f, "Slimed", 90);
                    CrearPolvoSlime(p, v, 18);
                    break;
                case "lava":
                    AplicarPulsoNpc(p, 115f, 2.5f, "OnFire", 120);
                    CrearPolvoSlime(p, v, 18);
                    break;
                case "dungeon":
                    estado.FinGuardia = _tick + 120;
                    jugador.SetBuff(ResolverBuff("Ironskin", BuffID.Ironskin), 120);
                    jugador.SetBuff(ResolverBuff("Endurance", BuffID.Endurance), 120);
                    break;
                case "spiked_jungle":
                case "spiked_ice":
                case "spiked_cave":
                    estado.FinGuardia = _tick + 150;
                    jugador.SetBuff(ResolverBuff("Thorns", BuffID.Thorns), 150);
                    break;
                case "illuminant":
                case "pinky":
                    DashSlime(p, 10.5f);
                    CrearPolvoSlime(p, v, 12);
                    break;
                case "rainbow":
                    LimpiarDebuffsMenores(p);
                    CrearPolvoSlime(p, v, 20);
                    break;
                case "queen":
                case "king":
                    DashSlime(p, 12f);
                    CrearPolvoSlime(p, v, 16);
                    break;
                default:
                    AplicarPulsoNpc(p, 100f, 3.0f, "Slimed", 90);
                    CrearPolvoSlime(p, v, 10);
                    break;
            }
        }
        jugador.SendInfoMessage($"Habilidad Slime {(slot == 1 ? "principal" : "secundaria")} activada.");
    }

    private static bool EstaEnSuelo(Player p)
    {
        // En Terraria 1.4.5 Player no expone collideY; se consulta el tile bajo los pies.
        Vector2 debajo = p.position + new Vector2(0f, 1f);
        return Collision.SolidCollision(debajo, p.width, p.height);
    }

    private static void DashSlime(Player p, float fuerza)
    {
        Vector2 destino = p.position + new Vector2(p.direction * 64f, 0f);
        if (!Collision.SolidCollision(destino, p.width, p.height))
        {
            p.velocity.X = p.direction * fuerza;
            if (p.velocity.Y > 2f) p.velocity.Y = 2f;
        }
    }

    private static void DispararAbanicoSlime(Player p, string proyectil, int cantidad, int dano)
    {
        for (int i = 0; i < cantidad; i++)
        {
            float offset = (i - (cantidad - 1) / 2f) * 0.28f;
            DispararSlime(p, proyectil, new Vector2(p.direction * 8f, offset * 8f), dano);
        }
    }

    private static void DispararSlime(Player p, string nombre, Vector2 velocidad, int dano)
    {
        int tipo = ResolverId(typeof(ProjectileID), nombre, ProjectileID.WoodenArrowFriendly);
        int index = Projectile.NewProjectile(new EntitySource_DebugCommand(), p.Center, velocidad,
            tipo, dano, 2.0f, p.whoAmI);
        if (index >= 0 && index < Main.maxProjectiles)
        {
            var proyectil = Main.projectile[index];
            proyectil.friendly = true;
            proyectil.hostile = false;
            proyectil.netUpdate = true;
        }
    }

    private static void InvocarSlimeSenuelos(TSPlayer jugador, Estado estado, int cantidad)
    {
        LimpiarSlimeMinions(estado);
        Player p = jugador.TPlayer;
        for (int i = 0; i < cantidad; i++)
        {
            int x = (int)(p.Center.X + (i == 0 ? -28 : 28));
            int y = (int)(p.Center.Y - 20);
            int idx = NPC.NewNPC(new EntitySource_DebugCommand(), x, y, NPCID.BabySlime);
            if (idx < 0 || idx >= Main.maxNPCs) continue;
            NPC npc = Main.npc[idx];
            npc.friendly = true;
            npc.damage = 0;
            npc.lifeMax = 35;
            npc.life = 35;
            npc.defense = 0;
            npc.aiStyle = -1;
            npc.timeLeft = 180;
            npc.velocity = new Vector2(i == 0 ? -1f : 1f, -2f);
            npc.netUpdate = true;
            estado.SlimeMinions.Add(idx);
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, idx);
        }
        CrearPolvoSlime(p, VarianteSlime(estado.Mimico.Id), 16);
    }

    private static void ActualizarSlimeMinions(Estado estado, Player p)
    {
        for (int i = estado.SlimeMinions.Count - 1; i >= 0; i--)
        {
            int idx = estado.SlimeMinions[i];
            if (idx < 0 || idx >= Main.maxNPCs || !Main.npc[idx].active)
            {
                estado.SlimeMinions.RemoveAt(i);
                continue;
            }
            NPC npc = Main.npc[idx];
            Vector2 destino = p.Center + new Vector2((i % 2 == 0 ? -34f : 34f), -18f);
            Vector2 delta = destino - npc.Center;
            npc.velocity = delta.Length() > 100f ? Vector2.Normalize(delta) * 5f : delta * 0.08f;
            npc.timeLeft = Math.Min(npc.timeLeft, 180);
            npc.netUpdate = true;
        }
    }

    private static void LimpiarSlimeMinions(Estado estado)
    {
        foreach (int idx in estado.SlimeMinions)
        {
            if (idx < 0 || idx >= Main.maxNPCs) continue;
            NPC npc = Main.npc[idx];
            if (!npc.active) continue;
            npc.active = false;
            npc.netUpdate = true;
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, idx);
        }
        estado.SlimeMinions.Clear();
    }

    private static void AplicarPulsoNpc(Player p, float radio, float fuerza, string buff, int duracion)
    {
        int buffId = ResolverBuff(buff, 0);
        float radio2 = radio * radio;
        foreach (NPC npc in Main.npc)
        {
            if (!npc.active || npc.friendly || npc.lifeMax <= 5
                || Vector2.DistanceSquared(p.Center, npc.Center) > radio2) continue;
            Vector2 delta = npc.Center - p.Center;
            if (delta.LengthSquared() < 1f) delta = new Vector2(p.direction, -0.2f);
            npc.velocity += Vector2.Normalize(delta) * fuerza;
            if (buffId > 0) npc.AddBuff(buffId, duracion);
            npc.netUpdate = true;
        }
    }

    private static void CrearPolvoSlime(Player p, string variante, int cantidad)
    {
        string nombre = variante switch
        {
            "verde" or "spiked_jungle" => "GreenTorch",
            "pinky" or "queen" => "PinkTorch",
            "lava" => "Lava",
            "azul" or "king" or "base" => "BlueTorch",
            "illuminant" or "rainbow" => "RainbowMk2",
            "spiked_ice" => "IceTorch",
            _ => "PurpleTorch"
        };
        int dust = ResolverId(typeof(DustID), nombre, DustID.BlueTorch);
        for (int i = 0; i < cantidad; i++)
        {
            float vx = Main.rand.Next(-26, 27) / 10f;
            float vy = Main.rand.Next(-28, 19) / 10f;
            Dust.NewDust(p.position, p.width, p.height, dust, vx, vy, 80, default, 1.1f);
        }
    }

    private static void LimpiarDebuffsMenores(Player p)
    {
        foreach (string nombre in new[] { "Poisoned", "Bleeding", "OnFire", "Darkness" })
        {
            int id = ResolverBuff(nombre, 0);
            if (id > 0) p.ClearBuff(id);
        }
    }

    private static int ResolverBuff(string nombre, int fallback) =>
        ResolverId(typeof(BuffID), nombre, fallback);

    private static int ResolverId(Type tipo, string nombre, int fallback)
    {
        var campo = tipo.GetField(nombre, BindingFlags.Public | BindingFlags.Static);
        return campo?.GetValue(null) is IConvertible v ? Convert.ToInt32(v) : fallback;
    }

    private static void EstablecerNoRetroceso(Player p, bool valor)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var campo = typeof(Player).GetField("noKnockback", flags);
        if (campo?.FieldType == typeof(bool)) campo.SetValue(p, valor);
        else
        {
            var propiedad = typeof(Player).GetProperty("noKnockback", flags);
            if (propiedad?.PropertyType == typeof(bool) && propiedad.CanWrite)
                propiedad.SetValue(p, valor);
        }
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
            AplicarVanity(jugador, estado.Mimico.VanityHead, estado.VanityOriginal,
                estado.Mimico.VanityDye, estado.VanityDyeOriginal);
            AplicarRasgos(jugador.TPlayer, estado.Mimico);
        }
        else if (_guardados.TryGetValue(jugador.Name, out var g) && jugador.HasPermission(PermisoUsar)
                 && _catalogo.PorId(g.Mimic) is { } mimico)
            Activar(jugador, mimico);
    }

    private void AlSalir(LeaveEventArgs args) => Seguro(() =>
    {
        if (!_estados.Remove(args.Who, out var estado)) return;
        LimpiarSlimeMinions(estado);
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
            LimpiarSlimeMinions(estado);
            CortarTemporal(jugador.Name, estado);
            estado.EstabaBajo = false;
            estado.ProximoPulso = 0;
            return;
        }

        AplicarRasgos(p, estado.Mimico);
        if (EsFamiliaSlime(estado.Mimico.Id)) ActualizarSlime(jugador, estado);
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
