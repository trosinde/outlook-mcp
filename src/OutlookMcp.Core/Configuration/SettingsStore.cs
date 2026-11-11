using System.Text.Json;
using System.Text.Json.Nodes;

namespace OutlookMcp.Core.Configuration;

/// <summary>
/// Loads and saves <see cref="OutlookMcpSettings"/>. Writes are atomic (temp file + replace),
/// older schema versions are migrated, a broken file is moved aside and replaced by defaults.
/// </summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions s_options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _path;
    private readonly TimeProvider _time;

    public SettingsStore(string path, TimeProvider? timeProvider = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
        _time = timeProvider ?? TimeProvider.System;
    }

    /// <summary>Full path of the settings file.</summary>
    public string FilePath => _path;

    /// <summary>Loads the settings. Missing file → defaults (not written).</summary>
    /// <exception cref="SettingsVersionException">The file was written by a newer version.</exception>
    public OutlookMcpSettings Load()
    {
        if (!File.Exists(_path))
        {
            return new OutlookMcpSettings();
        }

        JsonObject? root;
        try
        {
            root = JsonNode.Parse(File.ReadAllText(_path)) as JsonObject;
        }
        catch (JsonException)
        {
            root = null;
        }

        if (root is null)
        {
            MoveAsideBrokenFile();
            return new OutlookMcpSettings();
        }

        var version = root["schemaVersion"]?.GetValue<int>() ?? 0;
        if (version > OutlookMcpSettings.CurrentSchemaVersion)
        {
            throw new SettingsVersionException(version, OutlookMcpSettings.CurrentSchemaVersion);
        }

        Migrate(root, version);
        return root.Deserialize<OutlookMcpSettings>(s_options) ?? new OutlookMcpSettings();
    }

    /// <summary>Writes the settings atomically.</summary>
    public void Save(OutlookMcpSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var directory = Path.GetDirectoryName(Path.GetFullPath(_path))!;
        Directory.CreateDirectory(directory);

        var temp = Path.Combine(directory, $".{Path.GetFileName(_path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            var json = JsonSerializer.Serialize(settings with { SchemaVersion = OutlookMcpSettings.CurrentSchemaVersion }, s_options);
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(json);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            File.Move(temp, _path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    // Version 0 = file without schemaVersion (hand-written or pre-release). Future steps go here.
    private static void Migrate(JsonObject root, int fromVersion)
    {
        if (fromVersion < 1)
        {
            root["schemaVersion"] = 1;
        }
    }

    private void MoveAsideBrokenFile()
    {
        var stamp = _time.GetUtcNow().ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        File.Move(_path, $"{_path}.broken-{stamp}", overwrite: true);
    }
}

/// <summary>The settings file has a schema version this build does not know.</summary>
public sealed class SettingsVersionException : Exception
{
    public SettingsVersionException()
    {
    }

    public SettingsVersionException(string message)
        : base(message)
    {
    }

    public SettingsVersionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public SettingsVersionException(int fileVersion, int supportedVersion)
        : base($"Settings schema version {fileVersion} is newer than the supported version {supportedVersion}.")
    {
        FileVersion = fileVersion;
        SupportedVersion = supportedVersion;
    }

    public int FileVersion { get; }

    public int SupportedVersion { get; }
}
