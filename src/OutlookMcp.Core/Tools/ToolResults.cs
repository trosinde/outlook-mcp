using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol.Protocol;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Tools;

/// <summary>Uniform tool answers: JSON with snake_case names; failures as error results (decision 0011).</summary>
public static class ToolResults
{
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    public static CallToolResult Ok(object value) => new()
    {
        Content = [new TextContentBlock { Text = JsonSerializer.Serialize(value, Json) }],
    };

    public static CallToolResult Error(string code, string message) => new()
    {
        IsError = true,
        Content = [new TextContentBlock { Text = JsonSerializer.Serialize(new { Error = new { Code = code, Message = message } }, Json) }],
    };

    public static async Task<CallToolResult> RunAsync(Func<Task<object>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        try
        {
            return Ok(await work().ConfigureAwait(false));
        }
        catch (OutlookException ex)
        {
            return Error(ex.Code, ex.Message);
        }
    }
}
