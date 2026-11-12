using OutlookMcp.Core.Configuration;

namespace OutlookMcp.Core.Policy;

public enum PolicyDecision
{
    /// <summary>Run without asking; allowed by the level.</summary>
    Allowed,

    /// <summary>Run without asking; allowed by "Für diese Sitzung immer erlauben".</summary>
    AllowedBySession,

    Ask,
    Blocked,
}

/// <summary>
/// Effective rights (spec section 5, decision 0013): tool override ?? group level ?? spec default;
/// read-only blocks every changing tool; session exceptions live in memory until the manager restarts.
/// </summary>
public sealed class PolicyEngine(Func<AppSettings> settings)
{
    private readonly HashSet<string> _session = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    public RightLevel Level(string tool)
    {
        var info = ToolInfos.Get(tool);
        var current = settings();
        if (current.ReadOnly && info.Changes)
        {
            return RightLevel.Blocked;
        }

        if (current.Rights.Tools.TryGetValue(tool, out var own))
        {
            return own;
        }

        return current.Rights.Groups.TryGetValue(info.Group, out var group) ? group : ToolInfos.DefaultLevel(info.Group);
    }

    /// <summary>Blocked tools are not offered to clients at all (spec section 5).</summary>
    public bool IsOffered(string tool) => Level(tool) != RightLevel.Blocked;

    /// <param name="othersAffected">For outlook_calendar_update: the appointment has attendees other than the user.</param>
    public PolicyDecision Decide(string tool, bool othersAffected = false)
    {
        var level = Level(tool);
        if (level == RightLevel.Blocked)
        {
            return PolicyDecision.Blocked;
        }

        var ask = level == RightLevel.Ask || (tool == ToolInfos.CalendarUpdate && othersAffected);
        if (!ask)
        {
            return PolicyDecision.Allowed;
        }

        lock (_gate)
        {
            return _session.Contains(tool) ? PolicyDecision.AllowedBySession : PolicyDecision.Ask;
        }
    }

    /// <summary>"Für diese Sitzung immer erlauben": until restart, never stored (spec section 5).</summary>
    public void AllowForSession(string tool)
    {
        _ = ToolInfos.Get(tool);
        lock (_gate)
        {
            _session.Add(tool);
        }
    }

    public int SessionExceptions
    {
        get
        {
            lock (_gate)
            {
                return _session.Count;
            }
        }
    }

    public void ClearSessionExceptions()
    {
        lock (_gate)
        {
            _session.Clear();
        }
    }
}
