using System.Globalization;
using System.Runtime.InteropServices;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Outlook;

/// <summary>Accounts (stores) and folder lookup on the STA thread.</summary>
internal static class OutlookFolders
{
    private static readonly Dictionary<string, int> WellKnown = new(StringComparer.OrdinalIgnoreCase)
    {
        ["inbox"] = 6, // olFolderInbox
        ["sent"] = 5, // olFolderSentMail
        ["drafts"] = 16, // olFolderDrafts
        ["deleted"] = 3, // olFolderDeletedItems
        ["junk"] = 23, // olFolderJunk
        ["outbox"] = 4, // olFolderOutbox
    };

    public const int CalendarFolder = 9; // olFolderCalendar

    /// <summary>First and last name of the account's user from the Exchange address book; null when unknown.</summary>
    private static PersonName? Owner(dynamic account, ComScope scope)
    {
        try
        {
            dynamic user = scope.Track(account.CurrentUser);
            dynamic entry = scope.Track(user.AddressEntry);
            return DirectoryName(entry, scope);
        }
        catch (COMException)
        {
            return null; // not Exchange, offline address book missing, or blocked by the security prompt
        }
    }

    /// <summary>First and last name of an address entry from the Exchange address book; null for external addresses.</summary>
    internal static PersonName? DirectoryName(dynamic? entry, ComScope scope)
    {
        if ((object?)entry is null)
        {
            return null;
        }

        try
        {
            dynamic? user = entry.GetExchangeUser();
            if ((object?)user is null)
            {
                return null;
            }

            scope.Track(user);
            var first = user.FirstName as string;
            var last = user.LastName as string;
            return string.IsNullOrWhiteSpace(first) ? null : new PersonName(first.Trim(), last?.Trim());
        }
        catch (COMException)
        {
            return null;
        }
    }

    public static List<MailAccount> Accounts(dynamic session, ComScope scope)
    {
        var addresses = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var owners = new Dictionary<string, PersonName?>(StringComparer.OrdinalIgnoreCase);
        dynamic accounts = scope.Track(session.Accounts);
        for (var i = 1; i <= (int)accounts.Count; i++)
        {
            dynamic account = scope.Track(accounts.Item(i));
            try
            {
                dynamic delivery = scope.Track(account.DeliveryStore);
                var deliveryId = (string)delivery.StoreID;
                addresses[deliveryId] = (string)account.SmtpAddress;
                owners[deliveryId] = Owner(account, scope);
            }
            catch (COMException)
            {
                // Accounts without delivery store (e.g. some IMAP setups) have no own store.
            }
        }

        dynamic defaultStore = scope.Track(session.DefaultStore);
        var defaultId = (string)defaultStore.StoreID;

        var result = new List<MailAccount>();
        dynamic stores = scope.Track(session.Stores);
        for (var i = 1; i <= (int)stores.Count; i++)
        {
            dynamic store = scope.Track(stores.Item(i));
            var storeId = (string)store.StoreID;
            var type = (int)store.ExchangeStoreType;
            if (type == 2)
            {
                continue; // public folders
            }

            var own = addresses.TryGetValue(storeId, out var address);
            var kind = type switch
            {
                0 => AccountKind.Exchange, // olPrimaryExchangeMailbox
                1 or 4 => own ? AccountKind.Exchange : AccountKind.Shared, // olExchangeMailbox, olAdditionalExchangeMailbox
                _ => IsPst((string?)SafeFilePath(store)) ? AccountKind.DataFile : AccountKind.Other,
            };
            result.Add(new MailAccount(OutlookIds.Account(storeId), (string)store.DisplayName, address, kind, storeId == defaultId,
                owners.GetValueOrDefault(storeId)));
        }

        return result;
    }

    public static dynamic Store(dynamic session, ComScope scope, string? accountId)
    {
        if (accountId is null)
        {
            return scope.Track(session.DefaultStore);
        }

        var storeId = OutlookIds.StoreOfAccount(accountId) ?? throw OutlookException.NotFound("Account");
        dynamic stores = scope.Track(session.Stores);
        for (var i = 1; i <= (int)stores.Count; i++)
        {
            dynamic store = scope.Track(stores.Item(i));
            if (string.Equals((string)store.StoreID, storeId, StringComparison.OrdinalIgnoreCase))
            {
                return store;
            }
        }

        throw OutlookException.NotFound("Account");
    }

    /// <summary>Well-known name or path "A/B"; the first segment may be a well-known name ("Inbox/Projekte").</summary>
    public static dynamic Folder(dynamic store, ComScope scope, string path, int? defaultFolder = null)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        dynamic current;
        var start = 0;
        if (segments.Length == 0 && defaultFolder is { } id)
        {
            return Default(store, scope, id, path);
        }

        if (segments.Length > 0 && WellKnown.TryGetValue(segments[0], out var known))
        {
            current = Default(store, scope, known, segments[0]);
            start = 1;
        }
        else
        {
            current = scope.Track(store.GetRootFolder());
        }

        for (var s = start; s < segments.Length; s++)
        {
            current = Child(current, scope, segments[s]) ?? throw OutlookException.NotFound($"Folder '{path}'");
        }

        return current;
    }

    public static dynamic Default(dynamic store, ComScope scope, int folderType, string label)
    {
        try
        {
            return scope.Track(store.GetDefaultFolder(folderType));
        }
        catch (COMException ex) when (!OutlookConnection.IsDisconnected(ex))
        {
            throw OutlookException.NotFound($"Folder '{label}'");
        }
    }

    private static dynamic? Child(dynamic parent, ComScope scope, string name)
    {
        dynamic folders = scope.Track(parent.Folders);
        for (var i = 1; i <= (int)folders.Count; i++)
        {
            dynamic folder = scope.Track(folders.Item(i));
            if (string.Equals((string)folder.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return folder;
            }
        }

        return null;
    }

    /// <summary>Outlook stores categories as one string joined by the list separator.</summary>
    public static IReadOnlyList<string> SplitCategories(object? value) =>
        value is string text && text.Length > 0
            ? text.Split([',', ';', CultureInfo.CurrentCulture.TextInfo.ListSeparator[0]], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : [];

    /// <summary>DASL string literal.</summary>
    public static string Quote(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    private static object? SafeFilePath(dynamic store)
    {
        try
        {
            return store.FilePath;
        }
        catch (COMException)
        {
            return null;
        }
    }

    private static bool IsPst(string? path) => path is not null && path.EndsWith(".pst", StringComparison.OrdinalIgnoreCase);
}
