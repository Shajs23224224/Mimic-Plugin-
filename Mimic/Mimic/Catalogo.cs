using System.Reflection;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria.ID;
using TShockAPI;

namespace Mimic;

public interface IMimicModule
{
    string Nombre { get; }
    void AlActivar(TSPlayer jugador) { }
    void Actualizar(TSPlayer jugador, long tick) { }
    void AlDesactivar(TSPlayer jugador) { }
}

public static class Modulos
{
    private static readonly Dictionary<string, IMimicModule> Registro = new(StringComparer.OrdinalIgnoreCase);
    public static void Registrar(IMimicModule modulo) => Registro[modulo.Nombre] = modulo;
    internal static IMimicModule? Obtener(string nombre) => Registro.GetValueOrDefault(nombre);
}

internal sealed record Temporal(string Nombre, int Buff, int Duracion, int Cooldown, bool Reaplicar);
internal sealed record Mimico(string Id, string Nombre, Color? Color, int[] Permanentes,
    int UmbralPct, int[] BuffsUmbral, Temporal? Temporal, IMimicModule[] Modulos,
    int VanityHead, int VanityDye, bool VolatileGelatin, bool InmunidadSlimes, bool InmunidadSangrado, bool Vuelo);

internal sealed class RazaJson
{
    public Dictionary<string, string> Nombre { get; set; } = new();
    public string[]? Alias { get; set; }
    public string? Npc { get; set; }
    public string? Color { get; set; }
    public string? VanityHead { get; set; }
    public string? VanityDye { get; set; }
    public bool VolatileGelatin { get; set; }
    public bool InmunidadSlimes { get; set; }
    public bool InmunidadSangrado { get; set; }
    public bool Vuelo { get; set; }
    public Dictionary<string, RazaJson>? Variantes { get; set; }
    public string[]? EfectosPermanentes { get; set; }
    public UmbralJson? EfectosUmbral { get; set; }
    public TemporalJson? EfectosTemporizados { get; set; }
    public string[]? Modulos { get; set; }
}

internal sealed class UmbralJson
{
    public int UmbralVidaPct { get; set; } = 25;
    public string[] Buffs { get; set; } = [];
}

internal sealed class TemporalJson
{
    public string Buff { get; set; } = "";
    public int DuracionSeg { get; set; } = 30;
    public int CooldownSeg { get; set; } = 15;
    public bool ReaplicarTrasEsquivar { get; set; } = true;
}

internal sealed class Catalogo
{
    public const int TicksPorSegundo = 60;
    public static readonly JsonSerializerOptions Opciones = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true
    };

    private readonly Dictionary<string, Mimico> _porId = new();
    private readonly Dictionary<string, Mimico> _porNombre = new();
    public List<string> Lista { get; } = new();
    public Mimico? PorId(string id) => _porId.GetValueOrDefault(id);
    public Mimico? Buscar(string texto) => _porNombre.GetValueOrDefault(Normalizar(texto));

    private static string Normalizar(string texto)
    {
        const string conTilde = "áéíóúüñ", sinTilde = "aeiouun";
        return string.Concat(texto.ToLowerInvariant().Where(c => c is not (' ' or '_' or '-'))
            .Select(c => conTilde.IndexOf(c) is var i && i >= 0 ? sinTilde[i] : c));
    }

    public static Catalogo Cargar(string ruta)
    {
        if (!File.Exists(ruta))
        {
            using var origen = Assembly.GetExecutingAssembly().GetManifestResourceStream("Mimic.json")!;
            using var destino = File.Create(ruta);
            origen.CopyTo(destino);
        }
        var razas = JsonSerializer.Deserialize<Dictionary<string, RazaJson>>(File.ReadAllText(ruta), Opciones)
                    ?? throw new InvalidDataException("Mimic.json está vacío.");
        var catalogo = new Catalogo();
        foreach (var (id, raza) in razas)
        {
            try
            {
                var nombres = new List<string> { id };
                nombres.AddRange(raza.Nombre.Values);
                nombres.AddRange(raza.Alias ?? []);
                catalogo.Agregar(id, raza, null, nombres);
                var variantes = raza.Variantes ?? new();
                foreach (var (clave, variante) in variantes)
                {
                    var propios = nombres.Select(n => $"{n} {clave}")
                        .Concat(variante.Nombre.Values).Concat(variante.Alias ?? []);
                    catalogo.Agregar($"{id}/{clave}", variante, raza, propios);
                }
                var titulo = raza.Nombre.GetValueOrDefault("es", id);
                catalogo.Lista.Add(variantes.Count == 0 ? titulo : $"{titulo} ({string.Join(", ", variantes.Keys)})");
            }
            catch (Exception ex) { TShock.Log.ConsoleError($"[Mimic] Raza '{id}' omitida: {ex.Message}"); }
        }
        return catalogo;
    }

    private void Agregar(string id, RazaJson r, RazaJson? padre, IEnumerable<string> nombres)
    {
        var npc = r.Npc ?? padre?.Npc;
        if (npc != null && typeof(NPCID).GetField(npc, BindingFlags.Public | BindingFlags.Static) == null)
            TShock.Log.ConsoleError($"[Mimic] Aviso: NPC '{npc}' no existe en NPCID ({id}).");
        var umbral = r.EfectosUmbral ?? padre?.EfectosUmbral;
        var temp = r.EfectosTemporizados ?? padre?.EfectosTemporizados;
        Temporal? temporal = null;
        if (temp != null && Buff(temp.Buff, id) is { } buff)
            temporal = new Temporal(temp.Buff, buff, temp.DuracionSeg * TicksPorSegundo,
                temp.CooldownSeg * TicksPorSegundo, temp.ReaplicarTrasEsquivar);
        var modulos = new List<IMimicModule>();
        foreach (var nombre in r.Modulos ?? padre?.Modulos ?? [])
        {
            if (Modulos.Obtener(nombre) is { } modulo) modulos.Add(modulo);
            else TShock.Log.ConsoleError($"[Mimic] Aviso: módulo '{nombre}' no registrado ({id}).");
        }
        var color = r.Color ?? padre?.Color;
        var vanity = r.VanityHead ?? padre?.VanityHead;
        int vanityId = vanity == null ? 0 : ItemId(vanity, id);
        var vanityDye = r.VanityDye ?? padre?.VanityDye;
        int vanityDyeId = vanityDye == null ? 0 : ItemId(vanityDye, id);
        var mimico = new Mimico(id, r.Nombre.GetValueOrDefault("es") ?? nombres.First(),
            color == null ? null : AColor(color),
            Buffs(r.EfectosPermanentes ?? padre?.EfectosPermanentes ?? [], id),
            umbral?.UmbralVidaPct ?? (temporal != null ? 25 : 0),
            Buffs(umbral?.Buffs ?? [], id), temporal, modulos.ToArray(), vanityId, vanityDyeId,
            r.VolatileGelatin || (padre?.VolatileGelatin ?? false),
            r.InmunidadSlimes || (padre?.InmunidadSlimes ?? false),
            r.InmunidadSangrado || (padre?.InmunidadSangrado ?? false), r.Vuelo || (padre?.Vuelo ?? false));
        _porId[id] = mimico;
        foreach (var n in nombres) _porNombre[Normalizar(n)] = mimico;
    }

    private static int ItemId(string nombre, string raza)
    {
        var campo = typeof(ItemID).GetField(nombre, BindingFlags.Public | BindingFlags.Static);
        if (campo?.GetValue(null) is IConvertible valor) return Convert.ToInt32(valor);
        TShock.Log.ConsoleError($"[Mimic] Vanity '{nombre}' no válido ({raza}); se omite.");
        return 0;
    }

    private static int? Buff(string nombre, string raza)
    {
        var campo = typeof(BuffID).GetField(nombre, BindingFlags.Public | BindingFlags.Static);
        if (campo?.GetValue(null) is IConvertible valor) return Convert.ToInt32(valor);
        TShock.Log.ConsoleError($"[Mimic] Aviso: buff '{nombre}' no válido ({raza}); se omite.");
        return null;
    }

    private static int[] Buffs(string[] nombres, string raza) =>
        nombres.Select(n => Buff(n, raza)).OfType<int>().ToArray();

    public static Color AColor(string hex)
    {
        int v = Convert.ToInt32(hex.TrimStart('#'), 16);
        return new Color((v >> 16) & 255, (v >> 8) & 255, v & 255);
    }
    public static string AHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
}
