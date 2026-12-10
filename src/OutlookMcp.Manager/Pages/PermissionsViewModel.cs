using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OutlookMcp.Core.Configuration;
using OutlookMcp.Core.Policy;
using OutlookMcp.Manager.Platform;
using OutlookMcp.Manager.Resources;

namespace OutlookMcp.Manager.Pages;

/// <summary>Entry of a level box; Level null = "Same as group" (only for single tools).</summary>
internal sealed record LevelChoice(RightLevel? Level, string Label)
{
    public static IReadOnlyList<LevelChoice> ForGroup { get; } =
    [
        new(RightLevel.Allowed, Strings.Text("LevelAllowed")),
        new(RightLevel.Ask, Strings.Text("LevelAsk")),
        new(RightLevel.Blocked, Strings.Text("LevelBlocked")),
    ];

    public static IReadOnlyList<LevelChoice> ForTool { get; } = [new(null, Strings.Text("LevelSameAsGroup")), .. ForGroup];
}

internal sealed partial class ToolRow(PermissionsViewModel page, ToolInfo tool) : ObservableObject
{
    public string Name => tool.Name;

    public IReadOnlyList<LevelChoice> Choices { get; } = LevelChoice.ForTool;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Differs))]
    public partial LevelChoice Choice { get; set; } = LevelChoice.ForTool[0];

    /// <summary>"differs" badge of artboard 4.</summary>
    public bool Differs => Choice.Level is not null;

    internal void Load(RightLevel? own) => SetSilently(LevelChoice.ForTool.First(c => c.Level == own));

    private bool _loading;

    private void SetSilently(LevelChoice choice)
    {
        _loading = true;
        Choice = choice;
        _loading = false;
    }

    partial void OnChoiceChanged(LevelChoice value)
    {
        if (!_loading && value is not null)
        {
            page.SaveTool(tool.Name, value.Level);
        }
    }

    [RelayCommand]
    private void Reset() => Choice = LevelChoice.ForTool[0];
}

internal sealed partial class GroupRow : ObservableObject
{
    private readonly PermissionsViewModel _page;
    private bool _loading;

    public GroupRow(PermissionsViewModel page, ToolGroup group)
    {
        _page = page;
        Group = group;
        Name = Strings.Text("Group_" + group);
        Tools = [.. ToolInfos.All.Where(t => t.Group == group).Select(t => new ToolRow(page, t))];
    }

    public ToolGroup Group { get; }

    public string Name { get; }

    public IReadOnlyList<ToolRow> Tools { get; }

    public IReadOnlyList<LevelChoice> Choices { get; } = LevelChoice.ForGroup;

    [ObservableProperty]
    public partial LevelChoice Choice { get; set; } = LevelChoice.ForGroup[0];

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    public string Summary => Strings.Text("PermissionsToolsFormat", Tools.Count, Tools.Count(t => t.Differs));

    internal void Load(AppSettings settings)
    {
        _loading = true;
        var level = settings.Rights.Groups.TryGetValue(Group, out var own) ? own : ToolInfos.DefaultLevel(Group);
        Choice = LevelChoice.ForGroup.First(c => c.Level == level);
        foreach (var tool in Tools)
        {
            tool.Load(settings.Rights.Tools.TryGetValue(tool.Name, out var t) ? t : null);
        }

        _loading = false;
        OnPropertyChanged(nameof(Summary));
    }

    partial void OnChoiceChanged(LevelChoice value)
    {
        if (!_loading && value?.Level is { } level)
        {
            _page.SaveGroup(Group, level);
        }
    }
}

/// <summary>
/// Page Tools &amp; permissions (artboard 4): level per group with overrides per tool, read only, approval timeout
/// and the session exceptions. Every change is saved at once; clients see the new tool list right away.
/// </summary>
internal sealed partial class PermissionsViewModel : ObservableObject, IPage
{
    private readonly SettingsStore _settings;
    private readonly PolicyEngine _policy;
    private bool _saving;

    public PermissionsViewModel(SettingsStore settings, PolicyEngine policy, UiDispatcher ui)
    {
        _settings = settings;
        _policy = policy;
        Groups = [.. Enum.GetValues<ToolGroup>().Select(g => new GroupRow(this, g))];
        settings.Changed += (_, _) => ui.Post(() =>
        {
            if (!_saving)
            {
                Load();
            }
        });
        Load();
    }

    public IReadOnlyList<GroupRow> Groups { get; }

    [ObservableProperty]
    public partial bool IsReadOnly { get; set; }

    [ObservableProperty]
    public partial int TimeoutSeconds { get; set; }

    [ObservableProperty]
    public partial int SessionExceptions { get; private set; }

    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    public void OnShown() => Load();

    private bool _loading;

    private void Load()
    {
        _loading = true;
        var current = _settings.Current;
        foreach (var group in Groups)
        {
            group.Load(current);
        }

        IsReadOnly = current.ReadOnly;
        TimeoutSeconds = current.ApprovalTimeoutSeconds;
        SessionExceptions = _policy.SessionExceptions;
        _loading = false;
    }

    internal void SaveGroup(ToolGroup group, RightLevel level) => Save(s => s.Rights.Groups[group] = level);

    internal void SaveTool(string tool, RightLevel? level) => Save(s =>
    {
        if (level is { } l)
        {
            s.Rights.Tools[tool] = l;
        }
        else
        {
            s.Rights.Tools.Remove(tool);
        }
    });

    partial void OnIsReadOnlyChanged(bool value)
    {
        if (!_loading)
        {
            Save(s => s.ReadOnly = value);
        }
    }

    [RelayCommand]
    private void ApplyTimeout()
    {
        var seconds = Math.Clamp(TimeoutSeconds, 10, 3600);
        TimeoutSeconds = seconds;
        Save(s => s.ApprovalTimeoutSeconds = seconds);
    }

    [RelayCommand]
    private void ClearSessionExceptions()
    {
        _policy.ClearSessionExceptions();
        SessionExceptions = _policy.SessionExceptions;
    }

    private void Save(Action<AppSettings> change)
    {
        _saving = true;
        try
        {
            _settings.Update(change);
            Message = Strings.Text("SavedMessage");
            foreach (var group in Groups)
            {
                group.Load(_settings.Current);
            }
        }
        catch (IOException ex)
        {
            Message = ex.Message;
        }
        finally
        {
            _saving = false;
        }
    }
}
