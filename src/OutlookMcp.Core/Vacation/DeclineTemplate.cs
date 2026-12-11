using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Vacation;

/// <summary>What the placeholders of the decline template are filled with (design D5).</summary>
/// <param name="Start">Start of the invitation in local time.</param>
/// <param name="InvitationText">Plain text of the invitation; cut to 300 characters for {invitation_excerpt}.</param>
/// <param name="OrganizerName">Names from the directory; when known they win over the display name.</param>
/// <param name="Me">The mailbox owner's names from the directory; when known they win over <paramref name="MyName"/>.</param>
public sealed record DeclineValues(
    string? Organizer,
    string? Subject,
    DateTimeOffset Start,
    DateOnly VacationStart,
    DateOnly VacationEnd,
    DateOnly ReturnDate,
    string? MyName,
    string? InvitationText,
    PersonName? OrganizerName = null,
    PersonName? Me = null);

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
        "organizer_last_name",
        "subject",
        "start",
        "vacation_start",
        "vacation_end",
        "return_date",
        "my_name",
        "my_first_name",
        "my_last_name",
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
            ["organizer_first_name"] = First(values.OrganizerName, values.Organizer),
            ["organizer_last_name"] = Last(values.OrganizerName, values.Organizer),
            ["subject"] = values.Subject?.Trim() ?? string.Empty,
            ["start"] = values.Start.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture),
            ["vacation_start"] = Date(values.VacationStart),
            ["vacation_end"] = Date(values.VacationEnd),
            ["return_date"] = Date(values.ReturnDate),
            ["my_name"] = FullName(values.Me, values.MyName),
            ["my_first_name"] = First(values.Me, values.MyName),
            ["my_last_name"] = Last(values.Me, values.MyName),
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

    /// <summary>
    /// Guess when the directory has no names: first word of the display name; for "Muster, Max" the word after the
    /// comma; for a mail address "max.muster@…" the first part, capitalised.
    /// </summary>
    public static string FirstName(string? displayName)
    {
        var name = displayName?.Trim() ?? string.Empty;
        if (MailParts(name) is { } parts)
        {
            return parts[0];
        }

        var comma = name.IndexOf(',', StringComparison.Ordinal);
        if (comma >= 0 && comma < name.Length - 1)
        {
            name = name[(comma + 1)..].Trim();
        }

        var space = name.IndexOf(' ', StringComparison.Ordinal);
        return space > 0 ? name[..space] : name;
    }

    /// <summary>Guess when the directory has no names: last word; for "Muster, Max" the part before the comma.</summary>
    public static string LastName(string? displayName)
    {
        var name = displayName?.Trim() ?? string.Empty;
        if (MailParts(name) is { } parts)
        {
            return parts.Length > 1 ? parts[^1] : string.Empty;
        }

        var comma = name.IndexOf(',', StringComparison.Ordinal);
        if (comma > 0)
        {
            return name[..comma].Trim();
        }

        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length > 1 ? words[^1] : string.Empty;
    }

    private static string First(PersonName? directory, string? displayName) =>
        directory is { HasFirst: true } ? directory.First!.Trim() : FirstName(displayName);

    private static string Last(PersonName? directory, string? displayName) =>
        directory is { HasFirst: true } ? directory.Last?.Trim() ?? string.Empty : LastName(displayName);

    /// <summary>"First Last" from the directory; else the display name, unless it is only a mail address.</summary>
    private static string FullName(PersonName? directory, string? displayName)
    {
        if (directory is { HasFirst: true })
        {
            return $"{directory.First!.Trim()} {directory.Last?.Trim()}".Trim();
        }

        var name = displayName?.Trim() ?? string.Empty;
        return MailParts(name) is not null ? $"{FirstName(name)} {LastName(name)}".Trim() : name;
    }

    /// <summary>"max.muster@example.com" → ["Max", "Muster"]; null for anything that is not a mail address.</summary>
    private static string[]? MailParts(string name)
    {
        var at = name.IndexOf('@', StringComparison.Ordinal);
        if (at <= 0 || name.Contains(' ', StringComparison.Ordinal))
        {
            return null;
        }

        var parts = name[..at].Split(['.', '_', '-'], StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? null : [.. parts.Select(p => char.ToUpperInvariant(p[0]) + p[1..])];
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
