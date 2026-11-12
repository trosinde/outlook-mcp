using System.Text.Json.Nodes;
using System.Windows.Automation;
using OutlookMcp.Core;

namespace OutlookMcp.IntegrationTests;

/// <summary>
/// The real approval dialog (UI template screen 8), driven through Windows UI Automation like a user would.
/// Needs a desktop session; a toast may appear briefly.
/// </summary>
[Trait("Category", "Process")]
[Collection(ProcessTests.Name)]
public sealed class ApprovalDialogTests : IDisposable
{
    private readonly AppUnderTest _app = new();

    [Fact]
    public async Task Approving_in_the_dialog_sends_the_mail()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = new McpClientProcess(_app);
        await client.InitializeAsync(ct);

        var call = client.CallToolAsync("outlook_mail_send", Mail(), ct);
        var dialog = await FindDialogAsync(_app, ct);
        var headline = dialog.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "Headline"));
        Assert.Contains("integration-test", headline?.Current.Name, StringComparison.Ordinal);
        Invoke(dialog, "ApproveButton");
        var (result, payload) = await call;

        Assert.NotEqual(true, result["isError"]?.GetValue<bool>());
        Assert.True(payload["sent"]?.GetValue<bool>());
        await WaitUntilNoDialogAsync(ct);
    }

    [Fact]
    public async Task Closing_the_dialog_rejects()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = new McpClientProcess(_app);
        await client.InitializeAsync(ct);

        var call = client.CallToolAsync("outlook_mail_send", Mail(), ct);
        var dialog = await FindDialogAsync(_app, ct);
        ((WindowPattern)dialog.GetCurrentPattern(WindowPattern.Pattern)).Close();
        var (_, payload) = await call;

        Assert.Equal(ErrorCodes.DeniedByUser, payload["error"]?["code"]?.GetValue<string>());
    }

    private static JsonObject Mail() => new()
    {
        ["to"] = new JsonArray("kunde@example.com"),
        ["subject"] = "Dialogtest",
        ["body"] = "Hallo",
    };

    /// <summary>The dialog is a top-level window of the test manager process.</summary>
    private static async Task<AutomationElement> FindDialogAsync(AppUnderTest app, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            if (FindDialog() is { } dialog)
            {
                return dialog;
            }

            await Task.Delay(250, ct);
        }

        var windows = string.Join("; ", AppUnderTest.RunningManagers().SelectMany(m =>
        {
            using (m)
            {
                return AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, m.Id))
                    .Cast<AutomationElement>().Select(w => $"{m.Id}:{w.Current.ControlType.ProgrammaticName}:'{w.Current.Name}'").ToList();
            }
        }));
        throw new TimeoutException($"Approval dialog did not appear within 30 s. Manager windows: [{windows}]{app.Diagnostics()}");
    }

    private static AutomationElement? FindDialog()
    {
        foreach (var manager in AppUnderTest.RunningManagers())
        {
            using (manager)
            {
                var windows = AutomationElement.RootElement.FindAll(TreeScope.Children, new AndCondition(
                    new PropertyCondition(AutomationElement.ProcessIdProperty, manager.Id),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Window)));
                foreach (AutomationElement window in windows)
                {
                    if (window.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "ApproveButton")) is not null)
                    {
                        return window;
                    }
                }
            }
        }

        return null;
    }

    private static void Invoke(AutomationElement dialog, string automationId)
    {
        var button = dialog.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, automationId))
            ?? throw new InvalidOperationException($"{automationId} not found.");
        ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }

    private static async Task WaitUntilNoDialogAsync(CancellationToken ct)
    {
        for (var i = 0; i < 40; i++)
        {
            if (FindDialog() is null)
            {
                return;
            }

            await Task.Delay(250, ct);
        }

        throw new TimeoutException("Approval dialog did not close.");
    }

    public void Dispose() => _app.Dispose();
}
