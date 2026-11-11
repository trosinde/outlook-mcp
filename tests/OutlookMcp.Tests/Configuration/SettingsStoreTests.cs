using Microsoft.Extensions.Time.Testing;
using OutlookMcp.Core.Configuration;
using Shouldly;

namespace OutlookMcp.Tests.Configuration;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "outlookmcp-tests", Guid.NewGuid().ToString("N"));

    private string SettingsPath => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaultsWithoutWriting()
    {
        var settings = new SettingsStore(SettingsPath).Load();

        settings.ShouldBe(new OutlookMcpSettings());
        settings.ApprovalTimeoutSeconds.ShouldBe(120);
        settings.AuditRetentionDays.ShouldBe(30);
        settings.StartWithWindows.ShouldBeFalse();
        File.Exists(SettingsPath).ShouldBeFalse();
    }

    [Fact]
    public void Save_ThenLoad_RoundTrips()
    {
        var store = new SettingsStore(SettingsPath);
        var settings = new OutlookMcpSettings { ReadOnly = true, ApprovalTimeoutSeconds = 60, Language = "en" };

        store.Save(settings);

        store.Load().ShouldBe(settings);
    }

    [Fact]
    public void Save_LeavesNoTempFiles()
    {
        var store = new SettingsStore(SettingsPath);

        store.Save(new OutlookMcpSettings());
        store.Save(new OutlookMcpSettings { ReadOnly = true });

        Directory.GetFiles(_dir).ShouldBe([SettingsPath]);
    }

    [Fact]
    public void Load_FileWithoutSchemaVersion_IsMigrated()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(SettingsPath, """{ "readOnly": true }""");

        var settings = new SettingsStore(SettingsPath).Load();

        settings.SchemaVersion.ShouldBe(OutlookMcpSettings.CurrentSchemaVersion);
        settings.ReadOnly.ShouldBeTrue();
    }

    [Fact]
    public void Load_NewerSchema_Throws()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(SettingsPath, """{ "schemaVersion": 99 }""");

        var ex = Should.Throw<SettingsVersionException>(() => new SettingsStore(SettingsPath).Load());

        ex.FileVersion.ShouldBe(99);
    }

    [Fact]
    public void Load_BrokenFile_IsMovedAsideAndDefaultsReturned()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(SettingsPath, "{ broken");
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 11, 14, 0, 0, TimeSpan.Zero));

        var settings = new SettingsStore(SettingsPath, time).Load();

        settings.ShouldBe(new OutlookMcpSettings());
        File.Exists(SettingsPath).ShouldBeFalse();
        File.Exists(SettingsPath + ".broken-20261111-140000").ShouldBeTrue();
    }
}
