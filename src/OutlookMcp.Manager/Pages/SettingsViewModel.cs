using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OutlookMcp.Core;
using OutlookMcp.Core.Autostart;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Hosting;
using OutlookMcp.Manager.Hosting;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Resources;

namespace OutlookMcp.Manager.Pages;

/// <summary>
/// Page Settings (artboard 6): start with Windows, audit retention, log level, version and update, data folders, and the
/// allowed attachment folders of outlook_mail_save_attachments (change mail-conversation-attachments).
/// No language choice: everything is English (decision 0018).
/// </summary>
internal sealed partial class SettingsViewModel : ObservableObject, IPage
{
    private readonly SettingsStore _settings;
    private readonly AutostartManager _autostart;
    private readonly ManagerEnvironment _environment;
    private readonly AppPaths _paths;
    private bool _loading;

    public SettingsViewModel(SettingsStore settings, AutostartManager autostart, ManagerEnvironment environment, AppPaths paths, UpdateService updates, UiDispatcher ui)
    {
        _settings = settings;
        _autostart = autostart;
        _environment = environment;
        _paths = paths;
        Updates = updates;
        settings.Changed += (_, _) => ui.Post(Load);
        updates.PropertyChanged += (_, _) => ui.Post(() =>
        {
            InstallUpdateCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(UpdateText));
        });
        Load();
    }

    public UpdateService Updates { get; }

    public IReadOnlyList<Choice<string>> LogLevels { get; } =
    [
        new("warning", Strings.Text("LogLevelWarning")),
        new("information", Strings.Text("LogLevelInformation")),
        new("debug", Strings.Text("LogLevelDebug")),
    ];

    public string Version { get; } = McpSession.ServerVersion;

    public string UpdateText => Updates.StatusText;

    public string ProgramFolder => _environment.Directory;

    public string SettingsFolder => _paths.SettingsDirectory;

    public string DataFolder => _paths.DataDirectory;

    [ObservableProperty]
    public partial bool StartWithWindows { get; set; }

    [ObservableProperty]
    public partial int RetentionDays { get; set; }

    [ObservableProperty]
    public partial Choice<string>? LogLevel { get; set; }

    [ObservableProperty]
    public partial string DebugText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    /// <summary>«Allowed attachment folders»: the only places outlook_mail_save_attachments writes to.</summary>
    public ObservableCollection<string> AttachmentFolders { get; } = [];

    public void OnShown() => Load();

    private void Load()
    {
        _loading = true;
        var current = _settings.Current;
        StartWithWindows = _autostart.GetState(_environment.ExecutablePath) == AutostartState.On;
        RetentionDays = current.AuditRetentionDays;
        LogLevel = LogLevels.FirstOrDefault(l => string.Equals(l.Value, current.LogLevel?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? LogLevels[1];
        AttachmentFolders.Clear();
        foreach (var folder in current.AllowedAttachmentFolders)
        {
            AttachmentFolders.Add(folder);
        }

        DebugText = current.DebugUntil is { } until
            ? Strings.Text("SettingsDebugUntilFormat", TimeZoneInfo.ConvertTime(until, TimeZoneInfo.Local).ToString("g", CultureInfo.CurrentCulture))
            : Strings.Text("SettingsDebugHint");
        _loading = false;
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_loading)
        {
            return;
        }

        try
        {
            if (value)
            {
                _autostart.Enable(_environment.ExecutablePath);
            }
            else
            {
                _autostart.Disable();
            }

            Message = Strings.Text("SavedMessage");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Message = ex.Message;
        }
    }

    partial void OnLogLevelChanged(Choice<string>? value)
    {
        if (!_loading && value is not null)
        {
            // Debug starts its 24-hour clock in Maintenance (LogLevelRule); any other level clears it.
            Save(s =>
            {
                s.LogLevel = value.Value;
                s.DebugUntil = null;
            });
        }
    }

    [RelayCommand]
    private void ApplyRetention()
    {
        var days = Math.Clamp(RetentionDays, 1, 3650);
        RetentionDays = days;
        Save(s => s.AuditRetentionDays = days);
    }

    [RelayCommand]
    private void AddAttachmentFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = Strings.Text("SettingsAttachmentFoldersPick") };
        if (dialog.ShowDialog() != true || string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            return;
        }

        var folder = Path.GetFullPath(dialog.FolderName);
        if (folder.StartsWith(@"\\", StringComparison.Ordinal))
        {
            Message = Strings.Text("SettingsAttachmentFoldersLocalOnly");
            return;
        }

        if (AttachmentFolders.Contains(folder, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        Save(s => s.AllowedAttachmentFolders = [.. s.AllowedAttachmentFolders, folder]);
    }

    [RelayCommand]
    private void RemoveAttachmentFolder(string? folder)
    {
        if (folder is not null)
        {
            Save(s => s.AllowedAttachmentFolders = [.. s.AllowedAttachmentFolders.Where(f => !string.Equals(f, folder, StringComparison.OrdinalIgnoreCase))]);
        }
    }

    [RelayCommand]
    private Task CheckUpdateAsync() => Updates.CheckAsync();

    [RelayCommand(CanExecute = nameof(CanInstallUpdate))]
    private Task InstallUpdateAsync() => Updates.ConfirmAndApplyAsync();

    private bool CanInstallUpdate() => Updates.CanApply;

    [RelayCommand]
    private void OpenReleasePage() => Open(UpdateService.ReleasePage);

    [RelayCommand]
    private void OpenSettingsFolder() => Open(SettingsFolder);

    [RelayCommand]
    private void OpenDataFolder() => Open(DataFolder);

    [RelayCommand]
    private void OpenLogFolder() => Open(_paths.LogDirectory);

    [RelayCommand]
    private void OpenManual() => Open(Path.Combine(ProgramFolder, "OutlookMcp-Manual.pdf"));

    private void Save(Action<AppSettings> change)
    {
        try
        {
            _settings.Update(change);
            Message = Strings.Text("SavedMessage");
        }
        catch (IOException ex)
        {
            Message = ex.Message;
        }
    }

    private void Open(string target)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            Message = ex.Message;
        }
    }
}
