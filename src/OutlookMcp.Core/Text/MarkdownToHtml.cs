using Markdig;

namespace OutlookMcp.Core.Text;

/// <summary>
/// Markdown from the model becomes HTML for Outlook (spec section 4). Raw HTML in the input is not passed
/// through, so text cannot be hidden or scripts added (decision 0017).
/// </summary>
public static class MarkdownToHtml
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseEmphasisExtras()
        .UseListExtras()
        .UseTaskLists()
        .UseAutoLinks()
        .UseSoftlineBreakAsHardlineBreak()
        .DisableHtml()
        .Build();

    public static string Convert(string? markdown) =>
        string.IsNullOrWhiteSpace(markdown) ? string.Empty : Markdown.ToHtml(markdown, Pipeline).Trim();

    /// <summary>Plain text for places where Outlook stores no HTML (appointment bodies, decision 0017).</summary>
    public static string ToPlainText(string? markdown) =>
        string.IsNullOrWhiteSpace(markdown) ? string.Empty : Markdown.ToPlainText(markdown, Pipeline).Trim();
}
