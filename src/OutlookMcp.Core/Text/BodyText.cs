using System.Text.RegularExpressions;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Text;

/// <summary>Mail and appointment bodies are read as Markdown (spec section 4).</summary>
public static partial class BodyText
{
    public const int DefaultMaxChars = 20_000;

    private static readonly ReverseMarkdown.Converter Converter = new(new ReverseMarkdown.Config
    {
        GithubFlavored = true,
        Tags = { Unknown = ReverseMarkdown.Config.UnknownTagsOption.Bypass },
        Formatting = { RemoveComments = true },
        Links = { SmartHref = true },
    });

    public static string ToMarkdown(string? body, BodyFormat format)
    {
        if (string.IsNullOrEmpty(body))
        {
            return string.Empty;
        }

        if (format == BodyFormat.Text)
        {
            return Normalize(body);
        }

        // Outlook HTML carries large <head>/<style> blocks and conditional comments; they are not content.
        var html = NonContent().Replace(body, string.Empty);
        return Normalize(Converter.Convert(html));
    }

    /// <summary>Cuts at <paramref name="maxChars"/>; returns whether something was cut.</summary>
    public static (string Text, bool Truncated) Limit(string text, int maxChars)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (maxChars < 1)
        {
            throw OutlookException.Invalid("max_body_chars must be at least 1.");
        }

        return text.Length <= maxChars ? (text, false) : (text[..maxChars], true);
    }

    private static string Normalize(string text) =>
        ManyBlankLines().Replace(text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace(' ', ' '), "\n\n").Trim();

    [GeneratedRegex(@"<head\b.*?</head>|<style\b.*?</style>|<script\b.*?</script>|<!--.*?-->", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex NonContent();

    [GeneratedRegex(@"\n[ \t]*(\n[ \t]*){2,}")]
    private static partial Regex ManyBlankLines();
}
