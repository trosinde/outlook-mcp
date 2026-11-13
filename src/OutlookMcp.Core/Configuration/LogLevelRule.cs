namespace OutlookMcp.Core.Configuration;

/// <summary>
/// Spec section 7: log level Debug may write mail content and therefore ends by itself after 24 hours.
/// Pure rule; the manager applies the result.
/// </summary>
public static class LogLevelRule
{
    public static readonly TimeSpan DebugDuration = TimeSpan.FromHours(24);

    public enum Action
    {
        /// <summary>Use the stored level as it is.</summary>
        Keep,

        /// <summary>Debug was just switched on: store DebugUntil = now + 24 h.</summary>
        StartDebugClock,

        /// <summary>Debug has run 24 h: store level information and clear DebugUntil.</summary>
        ResetToInformation,
    }

    public static Action Evaluate(AppSettings settings, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!string.Equals(settings.LogLevel?.Trim(), "debug", StringComparison.OrdinalIgnoreCase))
        {
            return Action.Keep;
        }

        return settings.DebugUntil switch
        {
            null => Action.StartDebugClock,
            { } until when until <= now => Action.ResetToInformation,
            _ => Action.Keep,
        };
    }

    public static void Apply(AppSettings settings, Action action, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(settings);
        switch (action)
        {
            case Action.StartDebugClock:
                settings.DebugUntil = now + DebugDuration;
                break;
            case Action.ResetToInformation:
                settings.LogLevel = "information";
                settings.DebugUntil = null;
                break;
        }
    }
}
