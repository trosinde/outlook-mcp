using System.Globalization;
using Microsoft.Data.Sqlite;

namespace OutlookMcp.Core.Vacation;

public enum VacationOutcome
{
    Declined,

    /// <summary>The owner clicked Reject in the pop-up.</summary>
    Rejected,

    /// <summary>Declining failed three times.</summary>
    Failed,
}

/// <param name="Outcome">Set once the occurrence is handled; it is then never offered again (design D6).</param>
/// <param name="LastAsked">Last pop-up; at most one per occurrence and day.</param>
/// <param name="Reported">Report-only finding already written to the audit log.</param>
public sealed record HandledState(VacationOutcome? Outcome, int Failures, DateTimeOffset? LastAsked, bool Reported);

/// <summary>What the helper remembers per occurrence (id + start), so a restart never declines or asks twice.</summary>
public interface IVacationHandledStore
{
    Task<HandledState?> GetAsync(string id, DateTimeOffset start, CancellationToken cancellationToken);

    Task SetOutcomeAsync(string id, DateTimeOffset start, VacationOutcome outcome, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Returns the number of failures so far, including this one.</summary>
    Task<int> AddFailureAsync(string id, DateTimeOffset start, DateTimeOffset now, CancellationToken cancellationToken);

    Task SetAskedAsync(string id, DateTimeOffset start, DateTimeOffset now, CancellationToken cancellationToken);

    Task SetReportedAsync(string id, DateTimeOffset start, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>
    /// "Offer again": forgets a rejected occurrence completely (outcome, last pop-up, report), so the next scan handles
    /// it like a new one. Other outcomes stay; returns false when nothing was rejected.
    /// </summary>
    Task<bool> ResetRejectedAsync(string id, DateTimeOffset start, CancellationToken cancellationToken);

    /// <summary>Declines since <paramref name="since"/> (tray: "declined today").</summary>
    Task<int> CountDeclinedSinceAsync(DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Retention: entries of occurrences that started before <paramref name="cutoff"/>.</summary>
    Task<int> DeleteStartedBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken);
}

/// <summary>Table vacation_handled in audit.db (design D6).</summary>
public sealed class SqliteVacationHandledStore : IVacationHandledStore, IDisposable
{
    private readonly string _connectionString;
    private readonly SemaphoreSlim _write = new(1, 1);

    public SqliteVacationHandledStore(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databasePath))!);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false }.ToString();
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS vacation_handled (
                id TEXT NOT NULL,
                start_utc TEXT NOT NULL,
                outcome TEXT NULL,
                failures INTEGER NOT NULL DEFAULT 0,
                last_asked_utc TEXT NULL,
                reported INTEGER NOT NULL DEFAULT 0,
                time_utc TEXT NOT NULL,
                PRIMARY KEY (id, start_utc)
            );
            """;
        command.ExecuteNonQuery();
    }

    public async Task<HandledState?> GetAsync(string id, DateTimeOffset start, CancellationToken cancellationToken)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT outcome, failures, last_asked_utc, reported FROM vacation_handled WHERE id = $id AND start_utc = $start";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$start", Utc(start));
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return new HandledState(
            reader.IsDBNull(0) ? null : Enum.Parse<VacationOutcome>(reader.GetString(0)),
            reader.GetInt32(1),
            reader.IsDBNull(2) ? null : Parse(reader.GetString(2)),
            reader.GetInt32(3) != 0);
    }

    public Task SetOutcomeAsync(string id, DateTimeOffset start, VacationOutcome outcome, DateTimeOffset now, CancellationToken cancellationToken) =>
        UpsertAsync(id, start, now, "outcome = $value", outcome.ToString(), cancellationToken);

    public async Task<int> AddFailureAsync(string id, DateTimeOffset start, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await UpsertAsync(id, start, now, "failures = failures + 1", null, cancellationToken).ConfigureAwait(false);
        return (await GetAsync(id, start, cancellationToken).ConfigureAwait(false))?.Failures ?? 1;
    }

    public Task SetAskedAsync(string id, DateTimeOffset start, DateTimeOffset now, CancellationToken cancellationToken) =>
        UpsertAsync(id, start, now, "last_asked_utc = $value", Utc(now), cancellationToken);

    public Task SetReportedAsync(string id, DateTimeOffset start, DateTimeOffset now, CancellationToken cancellationToken) =>
        UpsertAsync(id, start, now, "reported = 1", null, cancellationToken);

    public async Task<int> CountDeclinedSinceAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        await using var connection = Open();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM vacation_handled WHERE outcome = $outcome AND time_utc >= $since";
        command.Parameters.AddWithValue("$outcome", nameof(VacationOutcome.Declined));
        command.Parameters.AddWithValue("$since", Utc(since));
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false), CultureInfo.InvariantCulture);
    }

    public async Task<bool> ResetRejectedAsync(string id, DateTimeOffset start, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await _write.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var connection = Open();
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM vacation_handled WHERE id = $id AND start_utc = $start AND outcome = $outcome";
            command.Parameters.AddWithValue("$id", id);
            command.Parameters.AddWithValue("$start", Utc(start));
            command.Parameters.AddWithValue("$outcome", nameof(VacationOutcome.Rejected));
            return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) > 0;
        }
        finally
        {
            _write.Release();
        }
    }

    public async Task<int> DeleteStartedBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken)
    {
        await _write.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var connection = Open();
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM vacation_handled WHERE start_utc < $cutoff";
            command.Parameters.AddWithValue("$cutoff", Utc(cutoff));
            return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _write.Release();
        }
    }

    public void Dispose() => _write.Dispose();

    /// <summary>Inserts the row if missing, then applies <paramref name="assignment"/> and stamps the time.</summary>
    private async Task UpsertAsync(string id, DateTimeOffset start, DateTimeOffset now, string assignment, string? value, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        await _write.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var connection = Open();
            await using var command = connection.CreateCommand();
            // assignment is one of the fixed strings above, never user input.
#pragma warning disable CA2100
            command.CommandText = $"""
                INSERT OR IGNORE INTO vacation_handled (id, start_utc, time_utc) VALUES ($id, $start, $now);
                UPDATE vacation_handled SET {assignment}, time_utc = $now WHERE id = $id AND start_utc = $start;
                """;
#pragma warning restore CA2100
            command.Parameters.AddWithValue("$id", id);
            command.Parameters.AddWithValue("$start", Utc(start));
            command.Parameters.AddWithValue("$now", Utc(now));
            command.Parameters.AddWithValue("$value", (object?)value ?? DBNull.Value);
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _write.Release();
        }
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static string Utc(DateTimeOffset value) => value.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    private static DateTimeOffset Parse(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
}
