using System.Text.Json;

namespace OutlookMcp.Core.Tools;

/// <summary>Read access to the raw call arguments, for the gate (approval details, audit) only.</summary>
internal sealed class ToolArguments(IDictionary<string, JsonElement>? arguments)
{
    private static readonly HashSet<string> BodyKeys = new(StringComparer.Ordinal) { "body", "message" };
    private static readonly HashSet<string> RecipientKeys = new(StringComparer.Ordinal) { "to", "cc", "bcc", "attendees", "optional_attendees" };

    public string? String(string name) =>
        arguments is not null && arguments.TryGetValue(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    public bool Bool(string name) =>
        arguments is not null && arguments.TryGetValue(name, out var v) && v.ValueKind == JsonValueKind.True;

    public IReadOnlyList<string> Strings(params string[] names) =>
    [
        .. names.SelectMany(n => arguments is not null && arguments.TryGetValue(n, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!)
            : []),
    ];

    /// <summary>
    /// Arguments for the audit log: body texts dropped, recipient lists reduced to their count
    /// (spec section 5: parameters without mail text).
    /// </summary>
    public string ForAudit()
    {
        if (arguments is null || arguments.Count == 0)
        {
            return "{}";
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var (key, value) in arguments.OrderBy(a => a.Key, StringComparer.Ordinal))
            {
                if (BodyKeys.Contains(key))
                {
                    writer.WriteString(key, "(not logged)");
                }
                else if (RecipientKeys.Contains(key) && value.ValueKind == JsonValueKind.Array)
                {
                    writer.WriteNumber(key, value.GetArrayLength());
                }
                else
                {
                    writer.WritePropertyName(key);
                    value.WriteTo(writer);
                }
            }

            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }
}
