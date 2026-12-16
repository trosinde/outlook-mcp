using OutlookMcp.Core.Stores;

namespace OutlookMcp.Core.Attachments;

/// <summary>
/// Where outlook_mail_save_attachments may write (design D3): only at or below a folder of «Allowed attachment folders»,
/// after resolving "..", symbolic links and junctions; never to UNC or device paths. File names are reduced to a plain,
/// safe name and never overwrite an existing file.
/// </summary>
public static class AttachmentTargetPolicy
{
    /// <summary>Longest file name we write; longer names are cut before the extension.</summary>
    public const int MaxNameLength = 150;

    private const int MaxLinkDepth = 32;

    private static readonly char[] Separators = ['\\', '/'];

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>
    /// Checks <paramref name="targetFolder"/> against <paramref name="allowedFolders"/> and returns its resolved full path.
    /// Throws <see cref="ErrorCodes.TargetNotAllowed"/> when it is not allowed; nothing is created then.
    /// </summary>
    public static string ResolveFolder(string? targetFolder, IReadOnlyList<string> allowedFolders)
    {
        ArgumentNullException.ThrowIfNull(allowedFolders);
        if (string.IsNullOrWhiteSpace(targetFolder))
        {
            throw OutlookException.Invalid("target_folder is required.");
        }

        var target = targetFolder.Trim();
        if (IsNetworkOrDevice(target) || !Path.IsPathFullyQualified(target))
        {
            throw NotAllowed("target_folder must be an absolute local folder.");
        }

        var resolved = Canonical(target);
        foreach (var allowed in allowedFolders)
        {
            if (string.IsNullOrWhiteSpace(allowed) || IsNetworkOrDevice(allowed.Trim()) || !Path.IsPathFullyQualified(allowed.Trim()))
            {
                continue;
            }

            if (IsAtOrBelow(resolved, Canonical(allowed.Trim())))
            {
                return resolved;
            }
        }

        throw NotAllowed(allowedFolders.Count == 0
            ? "No attachment folder is allowed. The owner adds one under Settings → Allowed attachment folders."
            : "target_folder is not inside an allowed attachment folder.");
    }

    /// <summary>A plain file name: no path parts, no invalid characters, no reserved device name, at most <see cref="MaxNameLength"/> characters.</summary>
    public static string SafeFileName(string? name)
    {
        var plain = name ?? string.Empty;
        var cut = plain.LastIndexOfAny(Separators);
        if (cut >= 0)
        {
            plain = plain[(cut + 1)..];
        }

        var chars = plain.Select(c => c < 32 || "<>:\"|?*".Contains(c, StringComparison.Ordinal) ? '_' : c).ToArray();
        plain = new string(chars).Trim().TrimEnd('.', ' ');
        if (plain.Length == 0 || plain.All(c => c == '.'))
        {
            plain = "attachment";
        }

        var dot = plain.IndexOf('.', StringComparison.Ordinal);
        var stem = dot < 0 ? plain : plain[..dot];
        if (Reserved.Contains(stem.TrimEnd(' ')))
        {
            plain = "_" + plain;
        }

        if (plain.Length > MaxNameLength)
        {
            var extension = Path.GetExtension(plain);
            extension = extension.Length > 20 ? string.Empty : extension;
            plain = plain[..(MaxNameLength - extension.Length)].TrimEnd('.', ' ') + extension;
        }

        return plain;
    }

    /// <summary>
    /// Full path in <paramref name="folder"/> for <paramref name="name"/> that exists neither on disk nor in <paramref name="taken"/>:
    /// "offer.pdf", then "offer (2).pdf", "offer (3).pdf" … The returned path is added to <paramref name="taken"/>.
    /// </summary>
    public static string UniquePath(string folder, string name, ISet<string> taken)
    {
        ArgumentNullException.ThrowIfNull(taken);
        var stem = Path.GetFileNameWithoutExtension(name);
        var extension = Path.GetExtension(name);
        for (var n = 1; n < 10_000; n++)
        {
            var candidate = Path.Combine(folder, n == 1 ? name : $"{stem} ({n}){extension}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate) && taken.Add(candidate))
            {
                return candidate;
            }
        }

        throw OutlookException.Invalid("Too many files with the same name in the target folder.");
    }

    internal static bool IsNetworkOrDevice(string path) =>
        path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal)
        || path.StartsWith(@"\/", StringComparison.Ordinal) || path.StartsWith(@"/\", StringComparison.Ordinal);

    internal static bool IsAtOrBelow(string path, string folder)
    {
        var root = folder.TrimEnd(Separators);
        if (root.Length == 0)
        {
            root = folder; // "/" itself
        }

        var candidate = path.TrimEnd(Separators);
        if (string.Equals(candidate, root, PathComparison))
        {
            return true;
        }

        var prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, PathComparison);
    }

    /// <summary>Full path with "..", symbolic links and junctions of every existing part resolved.</summary>
    internal static string Canonical(string path) => Canonical(Path.GetFullPath(path), 0);

    private static string Canonical(string full, int depth)
    {
        if (depth > MaxLinkDepth)
        {
            throw NotAllowed("target_folder has too many nested links.");
        }

        var root = Path.GetPathRoot(full) ?? string.Empty;
        var parts = full[root.Length..].Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        var current = root;
        for (var i = 0; i < parts.Length; i++)
        {
            var next = Path.Combine(current, parts[i]);
            FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
            if (info.Exists && info.LinkTarget is not null)
            {
                var target = info.ResolveLinkTarget(returnFinalTarget: true)?.FullName
                    ?? throw NotAllowed("target_folder contains a broken link.");
                var rest = string.Join(Path.DirectorySeparatorChar, parts[(i + 1)..]);
                var joined = rest.Length == 0 ? target : Path.Combine(target, rest);
                return Canonical(Path.GetFullPath(joined), depth + 1);
            }

            current = next;
        }

        return current;
    }

    private static OutlookException NotAllowed(string message) => new(ErrorCodes.TargetNotAllowed, message);
}
