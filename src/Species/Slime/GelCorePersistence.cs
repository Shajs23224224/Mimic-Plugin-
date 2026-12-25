using System.Data;
using TShockAPI;

namespace Mimic.Species.Slime;

/// <summary>
/// Stores the Slime Gel Core in TShock's existing SQLite database.
/// Player UUID is used instead of slot index so energy survives reconnects
/// and player slot changes.
/// </summary>
public sealed class GelCorePersistence
{
    private readonly IDbConnection _connection;
    private bool _available;

    public GelCorePersistence(IDbConnection connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        Initialize();
    }

    public bool TryLoad(string playerUuid, out float energy)
    {
        energy = 0f;
        if (!_available || string.IsNullOrWhiteSpace(playerUuid))
            return false;

        try
        {
            using IDbCommand command = _connection.CreateCommand();
            command.CommandText = "SELECT Energy FROM MimicGelCore WHERE PlayerUuid = @uuid LIMIT 1;";
            AddParameter(command, "@uuid", playerUuid);
            object? result = command.ExecuteScalar();
            if (result is null || result == DBNull.Value)
                return false;

            energy = Convert.ToSingle(result, System.Globalization.CultureInfo.InvariantCulture);
            return float.IsFinite(energy) && energy >= 0f;
        }
        catch (Exception ex)
        {
            TShock.Log.ConsoleError("[Mimic] No se pudo cargar el Núcleo Gelatinoso: {0}", ex.Message);
            return false;
        }
    }

    public void Save(string playerUuid, float energy)
    {
        if (!_available || string.IsNullOrWhiteSpace(playerUuid) ||
            !float.IsFinite(energy) || energy < 0f)
            return;

        try
        {
            using IDbCommand command = _connection.CreateCommand();
            command.CommandText = @"INSERT INTO MimicGelCore (PlayerUuid, Energy, UpdatedAtUtc)
VALUES (@uuid, @energy, @updated)
ON CONFLICT(PlayerUuid) DO UPDATE SET
Energy = excluded.Energy,
UpdatedAtUtc = excluded.UpdatedAtUtc;";
            AddParameter(command, "@uuid", playerUuid);
            AddParameter(command, "@energy", energy);
            AddParameter(command, "@updated", DateTimeOffset.UtcNow.ToString("O"));
            command.ExecuteNonQuery();
        }
        catch (Exception ex)
        {
            TShock.Log.ConsoleError("[Mimic] No se pudo guardar el Núcleo Gelatinoso: {0}", ex.Message);
        }
    }

    private void Initialize()
    {
        try
        {
            using IDbCommand command = _connection.CreateCommand();
            command.CommandText = @"CREATE TABLE IF NOT EXISTS MimicGelCore (
PlayerUuid TEXT NOT NULL PRIMARY KEY,
Energy REAL NOT NULL,
UpdatedAtUtc TEXT NOT NULL
);";
            command.ExecuteNonQuery();
            _available = true;
        }
        catch (Exception ex)
        {
            _available = false;
            TShock.Log.ConsoleError("[Mimic] No se pudo inicializar la tabla persistente: {0}", ex.Message);
        }
    }

    private static void AddParameter(IDbCommand command, string name, object value)
    {
        IDbDataParameter parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
