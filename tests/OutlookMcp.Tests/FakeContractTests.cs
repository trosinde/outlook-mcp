using OutlookMcp.Contracts;
using OutlookMcp.Core.Stores;
using OutlookMcp.Fake;

namespace OutlookMcp.Tests;

public sealed class FakeContractFixture
{
    public FakeContractFixture()
    {
        var seed = new DateTimeOffset(2026, 11, 12, 12, 0, 0, TimeSpan.Zero);
        var window = new DateTimeOffset(2099, 1, 5, 0, 0, 0, TimeSpan.FromHours(1)); // a Monday
        var world = new FakeWorld();
        var account = world.Add(new FakeAccount(new MailAccount("contract", "Contract", "contract@example.com", AccountKind.DataFile, IsDefault: true)));
        account.MasterCategories.Add(new Category(ContractData.Category, ContractData.CategoryColor, null, true, null));
        foreach (var (subject, minutesAgo, isRead, category, body) in ContractData.Mails)
        {
            var attachment = subject == "Contract A1";
            account.Mails.Add(new FakeMail
            {
                Attachments = attachment ? [new MailAttachment(ContractData.AttachmentName, ContractData.AttachmentText.Length)] : [],
                AttachmentContent = attachment
                    ? new(StringComparer.OrdinalIgnoreCase) { [ContractData.AttachmentName] = System.Text.Encoding.UTF8.GetBytes(ContractData.AttachmentText) }
                    : [],
                Folder = "Contract/Mails",
                Subject = subject,
                Received = seed.AddMinutes(-minutesAgo),
                IsRead = isRead,
                Categories = category is null ? [] : [category],
                Body = $"<p>{body}</p>",
                BodyFormat = BodyFormat.Html,
            });
        }

        foreach (var (subject, day, hour, hours, status) in ContractData.Appointments)
        {
            account.Appointments.Add(new FakeAppointment
            {
                Calendar = "Contract/Kalender",
                Subject = subject,
                Start = window.AddDays(day).AddHours(hour),
                End = window.AddDays(day).AddHours(hour + hours),
                Status = status,
            });
        }

        World = new ContractWorld(new FakeOutlookAdapter(world), "contract", "Contract/Mails", "Contract/Kalender", seed, window);
    }

    public ContractWorld World { get; }
}

/// <summary>The fake adapter against the shared contract.</summary>
public sealed class FakeContractTests(FakeContractFixture fixture) : StoreContractTests(fixture.World), IClassFixture<FakeContractFixture>;
