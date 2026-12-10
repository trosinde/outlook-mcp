using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace OutlookMcp.Core.Vacation;

/// <summary>What the placeholders of the decline template are filled with (design D5).</summary>
/// <param name="Start">Start of the invitation in local time.</param>
/// <param name="InvitationText">Plain text of the invitation; cut to 300 characters for {invitation_excerpt}.</param>
public sealed record DeclineValues(
    string? Organizer,
    string? Subject,
    DateTimeOffset Start,
    DateOnly VacationStart,
    DateOnly VacationEnd,
    DateOnly ReturnDate,
    string? MyName,
    string? InvitationText);

/// <param name="Unknown">Placeholders the template uses but that do not exist; they stay as written.</param>
public sealed record RenderedText(string Text, IReadOnlyList<string> Unknown);

/// <summary>
/// The decline template (design D5). The default text is the owner's German wording because it goes to his
/// colleagues; it is content, not user interface (decision 0021).
/// </summary>
public static partial class DeclineTemplate
{
    public const int ExcerptLength = 300;

    /// <summary>Default text with "\n" line ends, whatever the checkout uses for this source file.</summary>
    public static string Default { get; } = DefaultRaw.ReplaceLineEndings("\n");

    private const string DefaultRaw = """
        Hallo {organizer_first_name},

        vielen Dank für die Einladung zu «{subject}» am {start}. Leider kann ich den Termin nicht wahrnehmen, da ich vom {vacation_start} bis {vacation_end} in den Ferien bin.

        Falls ich vorab etwas zum Termin klären kann, lass es mich gerne wissen. Ab {return_date} bin ich wieder da.

        Viele Grüsse
        {my_name}
        """;

    public static IReadOnlyList<string> Placeholders { get; } =
    [
        "organizer",
        "organizer_first_name",
        "subject",
        "start",
        "vacation_start",
        "vacation_end",
        "return_date",
        "my_name",
        "invitation_excerpt",
    ];

    public static bool IsDefault(string? template) => template is not null && Normalize(template) == Normalize(Default);

    public static RenderedText Render(string template, DeclineValues values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);
        var map = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["organizer"] = values.Organizer?.Trim() ?? string.Empty,
            ["organizer_first_name"] = FirstName(values.Organizer),
            ["subject"] = values.Subject?.Trim() ?? string.Empty,
            ["start"] = values.Start.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture),
            ["vacation_start"] = Date(values.VacationStart),
            ["vacation_end"] = Date(values.VacationEnd),
            ["return_date"] = Date(values.ReturnDate),
            ["my_name"] = values.MyName?.Trim() ?? string.Empty,
            ["invitation_excerpt"] = Excerpt(values.InvitationText),
        };

        var unknown = new List<string>();
        var text = Placeholder().Replace(template, m =>
        {
            var name = m.Groups[1].Value;
            if (map.TryGetValue(name, out var value))
            {
                return value;
            }

            if (!unknown.Contains(name, StringComparer.Ordinal))
            {
                unknown.Add(name);
            }

            return m.Value;
        });
        return new RenderedText(text, unknown);
    }

    public static IReadOnlyList<string> UnknownPlaceholders(string template)
    {
        ArgumentNullException.ThrowIfNull(template);
        return [.. Placeholder().Matches(template).Select(m => m.Groups[1].Value)
            .Where(n => !Placeholders.Contains(n, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)];
    }

    /// <summary>First word of the display name; for "Muster, Max" (Exchange style) the word after the comma.</summary>
    public static string FirstName(string? displayName)
    {
        var name = displayName?.Trim() ?? string.Empty;
        var comma = name.IndexOf(',', StringComparison.Ordinal);
        if (comma >= 0 && comma < name.Length - 1)
        {
            name = name[(comma + 1)..].Trim();
        }

        var space = name.IndexOf(' ', StringComparison.Ordinal);
        return space > 0 ? name[..space] : name;
    }

    private static string Excerpt(string? text)
    {
        var plain = Whitespace().Replace(text ?? string.Empty, " ").Trim();
        return plain.Length > ExcerptLength ? plain[..ExcerptLength] + "…" : plain;
    }

    private static string Date(DateOnly day) => day.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    private static string Normalize(string text) => text.ReplaceLineEndings("\n").Trim().Normalize(NormalizationForm.FormC);

    [GeneratedRegex(@"\{([A-Za-z_]+)\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
