namespace OutlookMcp.Core.Stores;

/// <summary>List sizes (spec section 4): 50 by default, 500 at most.</summary>
public static class Limits
{
    public const int Default = 50;
    public const int Maximum = 500;

    public static int Normalize(int? limit) => limit switch
    {
        null => Default,
        < 1 => throw OutlookException.Invalid("limit must be at least 1."),
        > Maximum => Maximum,
        _ => limit.Value,
    };

    public static int NormalizeOffset(int? offset) => offset switch
    {
        null => 0,
        < 0 => throw OutlookException.Invalid("offset must not be negative."),
        _ => offset.Value,
    };
}
