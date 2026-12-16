using System.Text;
using DocumentFormat.OpenXml.Packaging;
using UglyToad.PdfPig;
using Drawing = DocumentFormat.OpenXml.Drawing;
using Sheet = DocumentFormat.OpenXml.Spreadsheet;
using Word = DocumentFormat.OpenXml.Wordprocessing;

namespace OutlookMcp.Core.Attachments;

/// <param name="Text">Extracted text, cut at the limit; null when the type is not supported or extraction failed.</param>
/// <param name="Failed">True when the type is supported but the file could not be read.</param>
public sealed record ExtractedText(string? Text, bool Truncated, bool Failed)
{
    public static ExtractedText Unsupported { get; } = new(null, false, false);

    public static ExtractedText Failure { get; } = new(null, false, true);
}

/// <summary>Text of saved attachments (design D2, D5). Pure .NET: starts no Office process and runs no macros.</summary>
public interface IAttachmentTextExtractor
{
    Task<ExtractedText> ExtractAsync(string path, int maxChars, CancellationToken cancellationToken);
}

/// <summary>txt, md, csv (BOM detection, else UTF-8, else Windows-1252), docx, xlsx, pptx (Open XML SDK), pdf (PdfPig).</summary>
public sealed class AttachmentTextExtractor : IAttachmentTextExtractor
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    private static readonly HashSet<string> PlainText = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".md", ".csv" };

    private readonly TimeSpan _timeout;

    public AttachmentTextExtractor(TimeSpan? timeout = null) => _timeout = timeout ?? DefaultTimeout;

    public static bool IsSupported(string path)
    {
        var extension = Path.GetExtension(path);
        return PlainText.Contains(extension) || extension.ToUpperInvariant() is ".DOCX" or ".XLSX" or ".PPTX" or ".PDF";
    }

    public async Task<ExtractedText> ExtractAsync(string path, int maxChars, CancellationToken cancellationToken)
    {
        if (!IsSupported(path))
        {
            return ExtractedText.Unsupported;
        }

        var limit = Math.Max(1, maxChars);
        try
        {
            // A worker thread with a timeout: a broken or huge file must not hold the call (design, risks).
            var text = await Task.Run(() => Read(path, limit + 1), cancellationToken).WaitAsync(_timeout, cancellationToken).ConfigureAwait(false);
            return text.Length > limit ? new ExtractedText(text[..limit], true, false) : new ExtractedText(text, false, false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // Any failure of a third-party parser means "text_failed", never a failed call.
        catch (Exception)
#pragma warning restore CA1031
        {
            return ExtractedText.Failure;
        }
    }

    private static string Read(string path, int stopAt)
    {
        var extension = Path.GetExtension(path).ToUpperInvariant();
        var text = new LimitedText(stopAt);
        switch (extension)
        {
            case ".DOCX":
                ReadWord(path, text);
                break;
            case ".XLSX":
                ReadExcel(path, text);
                break;
            case ".PPTX":
                ReadPowerPoint(path, text);
                break;
            case ".PDF":
                ReadPdf(path, text);
                break;
            default:
                ReadPlain(path, text);
                break;
        }

        return text.ToString();
    }

    private static void ReadPlain(string path, LimitedText text)
    {
        var bytes = File.ReadAllBytes(path);
        string content;
        if (HasBom(bytes))
        {
            using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            content = reader.ReadToEnd();
        }
        else
        {
            try
            {
                content = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                content = Encoding.Latin1.GetString(bytes); // Windows files without BOM are mostly Windows-1252
            }
        }

        text.Append(content);
    }

    private static bool HasBom(byte[] b) =>
        (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF)
        || (b.Length >= 2 && ((b[0] == 0xFF && b[1] == 0xFE) || (b[0] == 0xFE && b[1] == 0xFF)));

    private static void ReadWord(string path, LimitedText text)
    {
        using var document = WordprocessingDocument.Open(path, false);
        var body = document.MainDocumentPart?.Document?.Body;
        if (body is null)
        {
            return;
        }

        foreach (var paragraph in body.Descendants<Word.Paragraph>())
        {
            if (!text.AppendLine(paragraph.InnerText))
            {
                return;
            }
        }
    }

    private static void ReadExcel(string path, LimitedText text)
    {
        using var document = SpreadsheetDocument.Open(path, false);
        var workbook = document.WorkbookPart;
        if (workbook?.Workbook?.Sheets is null)
        {
            return;
        }

        var shared = workbook.SharedStringTablePart?.SharedStringTable?.Elements<Sheet.SharedStringItem>().Select(s => s.InnerText).ToList() ?? [];
        foreach (var sheet in workbook.Workbook.Sheets.Elements<Sheet.Sheet>())
        {
            if (sheet.Id?.Value is not { } relation || workbook.GetPartById(relation) is not WorksheetPart part)
            {
                continue;
            }

            if (!text.AppendLine("# " + sheet.Name?.Value))
            {
                return;
            }

            foreach (var row in part.Worksheet?.Descendants<Sheet.Row>() ?? [])
            {
                var cells = row.Elements<Sheet.Cell>().Select(c => CellText(c, shared));
                if (!text.AppendLine(string.Join('\t', cells)))
                {
                    return;
                }
            }
        }
    }

    private static string CellText(Sheet.Cell cell, List<string> shared)
    {
        var value = cell.CellValue?.Text ?? cell.InnerText;
        if (cell.DataType?.Value == Sheet.CellValues.SharedString
            && int.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var index)
            && index >= 0 && index < shared.Count)
        {
            return shared[index];
        }

        return value;
    }

    private static void ReadPowerPoint(string path, LimitedText text)
    {
        using var document = PresentationDocument.Open(path, false);
        var presentation = document.PresentationPart;
        var slides = presentation?.Presentation?.SlideIdList?.Elements<DocumentFormat.OpenXml.Presentation.SlideId>();
        if (presentation is null || slides is null)
        {
            return;
        }

        var number = 0;
        foreach (var slide in slides)
        {
            number++;
            if (slide.RelationshipId?.Value is not { } relation || presentation.GetPartById(relation) is not SlidePart part)
            {
                continue;
            }

            if (!text.AppendLine($"# Slide {number}"))
            {
                return;
            }

            foreach (var paragraph in part.Slide?.Descendants<Drawing.Paragraph>() ?? [])
            {
                if (!text.AppendLine(paragraph.InnerText))
                {
                    return;
                }
            }
        }
    }

    private static void ReadPdf(string path, LimitedText text)
    {
        using var document = PdfDocument.Open(path);
        foreach (var page in document.GetPages())
        {
            if (!text.AppendLine(string.Join(' ', page.GetWords().Select(w => w.Text))))
            {
                return;
            }
        }
    }

    /// <summary>Stops collecting once the limit is passed, so a huge file is not read to the end.</summary>
    private sealed class LimitedText(int stopAt)
    {
        private readonly StringBuilder _text = new();

        public bool Append(string? value)
        {
            _text.Append(value);
            return _text.Length < stopAt;
        }

        public bool AppendLine(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return _text.Length < stopAt;
            }

            if (_text.Length > 0)
            {
                _text.Append('\n');
            }

            return Append(value);
        }

        public override string ToString() => _text.Length > stopAt ? _text.ToString(0, stopAt) : _text.ToString();
    }
}
