using System.Globalization;
using Microsoft.Data.Sqlite;

namespace OutlookMcp.Core.Audit;

/// <summary>
/// Audit log in %LOCALAPPDATA%\OutlookMcp\audit.db (spec section 7, decision 0015). One table;
/// times stored as UTC ISO strings so they sort and filter as text.
/// </summary>
public sealed class SqliteAuditLog : IAuditLog, IDisposable
{
    private readonly string _connectionString;
    private readonly SemaphoreSlim _write = new(1, 1);

    public SqliteAuditLog(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString();
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS calls (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                time_utc TEXT NOT NULL,
                client TEXT NOT NULL,
                tool TEXT NOT NULL,
                parameters TEXT NOT NULL,
                result TEXT NOT NULL,
                approval TEXT NOT NULL,
                duration_ms INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS calls_time ON calls (time_utc);
            PRAGMA journal_mode = WAL;
            """;
        command.ExecuteNonQuery();
    }

    public async Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await _write.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var connection = Open();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO calls (time_utc, client, tool, parameters, result, approval, duration_ms)
                VALUES ($time, $client, $tool, $parameters, $result, $approval, $duration)
                """;
            command.Parameters.AddWithValue("$time", Utc(entry.Time));
            command.Parameters.AddWithValue("$client", entry.Client);
            command.Parameters.AddWithValue("$tool", entry.Tool);
            command.Parameters.AddWithValue("$parameters", entry.Parameters);
            command.Parameters.AddWithValue("$result", entry.Result);
            command.Parameters.AddWithValue("$approval", entry.Approval.ToString());
            command.Parameters.AddWithValue("$duration", entry.DurationMs);
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _write.Release();
        }
    }

    /// <summary>Newest first; the Protokoll page (milestone 4) builds on this.</summary>
    public async Task<IReadOnlyList<AuditEntry>> ReadAsync(DateTimeOffset since, int limit, CancellationToken cancellationToken)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT time_utc, client, tool, parameters, result, approval, duration_ms
            FROM calls WHERE time_utc >= $since ORDER BY time_utc DESC, id DESC LIMIT $limit
            """;
        command.Parameters.AddWithValue("$since", Utc(since));
        command.Parameters.AddWithValue("$limit", limit);
        var result = new List<AuditEntry>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            result.Add(new AuditEntry(
                DateTimeOffset.Parse(reader.GetString(0), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                Enum.Parse<ApprovalSource>(reader.GetString(5)),
                reader.GetInt64(6)));
        }

        return result;
    }

    /// <summary>Retention (default 30 days, spec section 7); returns the number of deleted entries.</summary>
    public async Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, CancellationToken cancellationToken)
    {
        await _write.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var connection = Open();
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM calls WHERE time_utc < $cutoff";
            command.Parameters.AddWithValue("$cutoff", Utc(cutoff));
            return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _write.Release();
        }
    }

    public void Dispose() => _write.Dispose();

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static string Utc(DateTimeOffset value) => value.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
}
