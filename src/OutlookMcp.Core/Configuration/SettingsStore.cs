using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace OutlookMcp.Core.Configuration;

/// <summary>
/// Loads, migrates and atomically saves settings.json (configuration spec). Thread-safe; raises
/// <see cref="Changed"/> after every save so the manager can re-publish tools.
/// </summary>
public sealed class SettingsStore
{
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DictionaryKeyPolicy = null,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly string _path;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();
    private AppSettings _current = new();

    public SettingsStore(string path, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
        _time = time;
    }

    public event EventHandler? Changed;

    public string Path => _path;

    /// <summary>Set when the file could not be read at start-up and was kept as a backup.</summary>
    public string? BrokenBackup { get; private set; }

    public AppSettings Current
    {
        get
        {
            lock (_gate)
            {
                return Clone(_current);
            }
        }
    }

    /// <summary>Reads the file; creates it with defaults on first start; keeps a broken file as backup.</summary>
    public AppSettings Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_path))
            {
                _current = new AppSettings();
                WriteFile(_current);
                return Clone(_current);
            }

            try
            {
                var node = JsonNode.Parse(File.ReadAllText(_path)) as JsonObject
                    ?? throw new JsonException("settings.json is not a JSON object.");
                var migrated = Migrate(node);
                _current = node.Deserialize<AppSettings>(Json) ?? new AppSettings();
                if (migrated)
                {
                    WriteFile(_current);
                }
            }
            catch (JsonException)
            {
                BrokenBackup = $"{_path}.broken-{_time.GetUtcNow():yyyyMMddHHmmss}";
                File.Move(_path, BrokenBackup, overwrite: true);
                _current = new AppSettings();
                WriteFile(_current);
            }

            return Clone(_current);
        }
    }

    /// <summary>Applies <paramref name="change"/> to a copy, saves it atomically and raises <see cref="Changed"/>.</summary>
    public AppSettings Update(Action<AppSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        AppSettings saved;
        lock (_gate)
        {
            var next = Clone(_current);
            change(next);
            next.SchemaVersion = AppSettings.CurrentSchemaVersion;
            WriteFile(next);
            _current = next;
            saved = Clone(next);
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return saved;
    }

    /// <summary>
    /// Schema 0 (no version) had no other differences. Schema 2 adds vacation_decline; a file without it gets the
    /// defaults (mode Off, default rule and template) on deserialization. Schema 3 adds allowed_attachment_folders (empty)
    /// and stores the catalog's per-tool defaults (outlook_mail_save_attachments: ask) unless the file already has a level
    /// for that tool.
    /// </summary>
    internal static bool Migrate(JsonObject node)
    {
        var version = node["schema_version"]?.GetValue<int>() ?? 0;
        if (version >= AppSettings.CurrentSchemaVersion)
        {
            return false; // current or newer file: read what we know, keep the rest in Extra
        }

        if (version < 3)
        {
            node["allowed_attachment_folders"] ??= new JsonArray();
            if (node["rights"] is not JsonObject rights)
            {
                rights = new JsonObject();
                node["rights"] = rights;
            }

            if (rights["tools"] is not JsonObject tools)
            {
                tools = new JsonObject();
                rights["tools"] = tools;
            }

            foreach (var (tool, level) in Policy.ToolInfos.DefaultOverrides)
            {
                if (!tools.ContainsKey(tool))
                {
                    tools[tool] = JsonNamingPolicy.SnakeCaseLower.ConvertName(level.ToString());
                }
            }
        }

        node["schema_version"] = AppSettings.CurrentSchemaVersion;
        return true;
    }

    /// <summary>Temp file in the same folder, then replace: a crash leaves the old or the new file, never half of one.</summary>
    private void WriteFile(AppSettings settings)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
        var temp = _path + "." + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture) + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Json));
        try
        {
            if (File.Exists(_path))
            {
                File.Replace(temp, _path, destinationBackupFileName: null, ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(temp, _path);
            }
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    private static AppSettings Clone(AppSettings settings) =>
        JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings, Json), Json)!;
}
