using OutlookMcp.Core;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Contracts;

/// <summary>
/// The shared contract (spec section 3): every adapter runs these tests and must pass them.
/// A derived class supplies the world through a fixture. A fixture that cannot build its world
/// (e.g. Outlook refuses programmatic writes) passes a skip reason instead; the tests are then skipped.
/// </summary>
public abstract class StoreContractTests(ContractWorld? world, string? skipReason = null)
{
    private ContractWorld W
    {
        get
        {
            if (world is null)
            {
                Assert.Skip(skipReason ?? "No contract world available.");
            }

            return world;
        }
    }

    private static readonly TimeSpan Tolerance = TimeSpan.FromSeconds(25);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<Page<MailSummary>> ListAsync(Func<MailQuery, MailQuery>? change = null)
    {
        var query = new MailQuery { AccountId = W.AccountId, Folder = W.MailFolder, Limit = 10 };
        return W.Adapter.Mail.ListAsync(change is null ? query : change(query), Ct);
    }

    [Fact]
    public async Task Accounts_include_the_test_account_once()
    {
        var accounts = await W.Adapter.Mail.ListAccountsAsync(Ct);

        Assert.Single(accounts, a => a.Id == W.AccountId);
        Assert.Equal(accounts.Count, accounts.Select(a => a.Id).Distinct().Count());
        Assert.True(accounts.Count(a => a.IsDefault) <= 1);
    }

    [Fact]
    public async Task Mail_list_is_newest_first_with_ids_and_categories()
    {
        var page = await ListAsync();

        Assert.Equal(["Contract B1", "Contract A2", "Contract A1"], page.Items.Select(m => m.Subject));
        Assert.False(page.HasMore);
        Assert.All(page.Items, m => Assert.False(string.IsNullOrWhiteSpace(m.Id)));
        Assert.All(page.Items, m => Assert.Equal(W.AccountId, m.AccountId));
        Assert.Equal([ContractData.Category], page.Items[1].Categories);
        var newest = page.Items[0].Received ?? throw new Xunit.Sdk.XunitException("Received missing");
        Assert.InRange(newest, W.SeedTime.AddMinutes(-1) - Tolerance, W.SeedTime.AddMinutes(-1) + Tolerance);
    }

    [Fact]
    public async Task Mail_list_can_be_sorted_oldest_first()
    {
        var page = await ListAsync(q => q with { Sort = MailSort.ReceivedAscending });

        Assert.Equal(["Contract A1", "Contract A2", "Contract B1"], page.Items.Select(m => m.Subject));
    }

    [Fact]
    public async Task Limit_and_offset_page_through_the_list()
    {
        var first = await ListAsync(q => q with { Limit = 2 });
        var rest = await ListAsync(q => q with { Limit = 2, Offset = 2 });

        Assert.Equal(2, first.Items.Count);
        Assert.True(first.HasMore);
        Assert.Equal("Contract A1", Assert.Single(rest.Items).Subject);
        Assert.False(rest.HasMore);
    }

    [Fact]
    public async Task Category_filter_ignores_case_and_returns_newest_first()
    {
        var page = await ListAsync(q => q with { Category = ContractData.Category.ToUpperInvariant() });

        Assert.Equal(["Contract A2", "Contract A1"], page.Items.Select(m => m.Subject));
    }

    [Fact]
    public async Task Unread_filter_returns_only_unread_mails()
    {
        var page = await ListAsync(q => q with { UnreadOnly = true });

        Assert.Equal("Contract B1", Assert.Single(page.Items).Subject);
        Assert.False(page.Items[0].IsRead);
    }

    [Fact]
    public async Task Date_filter_uses_the_received_time()
    {
        var page = await ListAsync(q => q with { ReceivedFrom = W.SeedTime.AddMinutes(-2.5) });

        Assert.Equal(["Contract B1", "Contract A2"], page.Items.Select(m => m.Subject));
    }

    [Fact]
    public async Task Subject_filter_matches_parts_of_the_subject()
    {
        var page = await ListAsync(q => q with { SubjectContains = "b1" });

        Assert.Equal("Contract B1", Assert.Single(page.Items).Subject);
    }

    [Fact]
    public async Task Get_returns_the_listed_mail_with_body()
    {
        var listed = (await ListAsync()).Items.Single(m => m.Subject == "Contract A2");

        var mail = await W.Adapter.Mail.GetAsync(listed.Id, Ct);

        Assert.Equal("Contract A2", mail.Summary.Subject);
        Assert.Equal(listed.Id, mail.Summary.Id);
        Assert.Contains("Hallo A2", mail.Body, StringComparison.Ordinal);
        Assert.Equal([ContractData.Category], mail.Summary.Categories);
    }

    [Fact]
    public async Task List_and_get_carry_the_same_conversation_id_and_a_change_time()
    {
        var listed = (await ListAsync()).Items.Single(m => m.Subject == "Contract A2");

        var mail = await W.Adapter.Mail.GetAsync(listed.Id, Ct);

        Assert.Equal(listed.ConversationId, mail.Summary.ConversationId);
        Assert.NotNull(listed.LastModified);
        Assert.Equal(listed.LastModified, mail.Summary.LastModified);
    }

    [Fact]
    public async Task Attachment_is_saved_to_the_given_path_and_the_mail_stays_unchanged()
    {
        var listed = (await ListAsync()).Items.Single(m => m.Subject == "Contract A1");
        var mail = await W.Adapter.Mail.GetAsync(listed.Id, Ct);
        var index = mail.Attachments.ToList().FindIndex(a => a.Name == ContractData.AttachmentName);
        var folder = Path.Combine(Path.GetTempPath(), "contract-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "saved.txt");

            await W.Adapter.Mail.SaveAttachmentsAsync(listed.Id, [new AttachmentTarget(index, path)], Ct);

            Assert.True(index >= 0);
            Assert.Equal(ContractData.AttachmentText, File.ReadAllText(path));
            var after = await W.Adapter.Mail.GetAsync(listed.Id, Ct);
            Assert.Equal(mail.Summary.LastModified, after.Summary.LastModified);
            Assert.Equal(mail.Summary.IsRead, after.Summary.IsRead);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("does-not-exist")]
    [InlineData("o1:00:00")]
    [InlineData("")]
    public async Task Unknown_mail_id_is_not_found(string id)
    {
        var error = await Assert.ThrowsAsync<OutlookException>(() => W.Adapter.Mail.GetAsync(id, Ct));

        Assert.Equal(ErrorCodes.NotFound, error.Code);
    }

    [Fact]
    public async Task Unknown_folder_is_not_found()
    {
        var error = await Assert.ThrowsAsync<OutlookException>(() => ListAsync(q => q with { Folder = "Gibt/Es/Nicht" }));

        Assert.Equal(ErrorCodes.NotFound, error.Code);
    }

    [Fact]
    public async Task Categories_include_master_list_with_color_and_orphans()
    {
        var categories = await W.Adapter.Categories.ListAsync(W.AccountId, W.MailFolder, includeCounts: true, Ct);

        var master = Assert.Single(categories, c => c.Name == ContractData.Category);
        Assert.Equal(ContractData.CategoryColor, master.Color);
        Assert.True(master.InMasterList);
        Assert.Equal(2, master.InboxCount);
        var orphan = Assert.Single(categories, c => string.Equals(c.Name, ContractData.OrphanCategory, StringComparison.OrdinalIgnoreCase));
        Assert.False(orphan.InMasterList);
        Assert.Equal(1, orphan.InboxCount);
    }

    [Fact]
    public async Task Categories_without_counts_carry_no_count()
    {
        var categories = await W.Adapter.Categories.ListAsync(W.AccountId, W.MailFolder, includeCounts: false, Ct);

        Assert.All(categories, c => Assert.Null(c.InboxCount));
    }

    [Fact]
    public async Task Calendar_list_returns_appointments_in_the_window_in_order()
    {
        var page = await W.Adapter.Calendar.ListAsync(Window(), Ct);

        Assert.Equal(["Contract Termin 1", "Contract Termin 2"], page.Items.Select(a => a.Subject));
        var first = page.Items[0];
        Assert.Equal(W.WindowStart.AddHours(10), first.Start);
        Assert.Equal(W.WindowStart.AddHours(11), first.End);
        Assert.Equal(BusyStatus.Busy, first.BusyStatus);
        Assert.Equal(BusyStatus.Tentative, page.Items[1].BusyStatus);
        Assert.All(page.Items, a => Assert.Equal(W.AccountId, a.AccountId));
    }

    [Fact]
    public async Task Calendar_list_excludes_appointments_outside_the_window()
    {
        var page = await W.Adapter.Calendar.ListAsync(Window() with { End = W.WindowStart.AddHours(12) }, Ct);

        Assert.Equal("Contract Termin 1", Assert.Single(page.Items).Subject);
    }

    [Fact]
    public async Task Calendar_get_returns_the_listed_appointment()
    {
        var listed = (await W.Adapter.Calendar.ListAsync(Window(), Ct)).Items[1];

        var item = await W.Adapter.Calendar.GetAsync(listed.Id, Ct);

        Assert.Equal("Contract Termin 2", item.Summary.Subject);
        Assert.Equal(listed.Start, item.Summary.Start);
    }

    [Fact]
    public async Task Unknown_appointment_id_is_not_found()
    {
        var error = await Assert.ThrowsAsync<OutlookException>(() => W.Adapter.Calendar.GetAsync("does-not-exist", Ct));

        Assert.Equal(ErrorCodes.NotFound, error.Code);
    }

    [Fact]
    public async Task Own_appointment_has_the_user_as_organizer()
    {
        var page = await W.Adapter.Calendar.ListAsync(Window(), Ct);

        var item = await W.Adapter.Calendar.GetAsync(page.Items[0].Id, Ct);

        Assert.True(item.UserIsOrganizer);
        Assert.Equal(AttendeeResponse.Organizer, item.MyResponse);
        Assert.False(item.OthersAffected);
    }

    [Fact]
    public async Task Adapter_reports_ready()
    {
        var status = await W.Adapter.GetStatusAsync(Ct);

        Assert.Equal(AdapterState.Ready, status.State);
    }

    private CalendarQuery Window() => new()
    {
        AccountId = W.AccountId,
        Calendar = W.CalendarFolder,
        Start = W.WindowStart,
        End = W.WindowStart.AddDays(5),
        Limit = 10,
    };
}
