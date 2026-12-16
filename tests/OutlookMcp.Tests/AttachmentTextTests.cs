using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using OutlookMcp.Core.Attachments;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using A = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;
using S = DocumentFormat.OpenXml.Spreadsheet;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace OutlookMcp.Tests;

/// <summary>Text from attachments (spec «Text from attachments»). Fixture files are built here, so no binary sits in the repository.</summary>
public sealed class AttachmentTextTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "text-" + Guid.NewGuid().ToString("N"));
    private readonly AttachmentTextExtractor _extractor = new();

    public AttachmentTextTests() => Directory.CreateDirectory(_dir);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string PathOf(string name) => Path.Combine(_dir, name);

    [Fact]
    public async Task Utf8_text_with_bom()
    {
        File.WriteAllText(PathOf("a.txt"), "Grüsse aus Zürich", new UTF8Encoding(true));

        var text = await _extractor.ExtractAsync(PathOf("a.txt"), 1000, Ct);

        Assert.Equal("Grüsse aus Zürich", text.Text);
    }

    [Fact]
    public async Task Windows_1252_text_without_bom()
    {
        File.WriteAllBytes(PathOf("b.csv"), Encoding.Latin1.GetBytes("Menge;Preis\nWaage;Fr. 12 ä"));

        var text = await _extractor.ExtractAsync(PathOf("b.csv"), 1000, Ct);

        Assert.Equal("Menge;Preis\nWaage;Fr. 12 ä", text.Text);
    }

    [Fact]
    public async Task Word_document()
    {
        using (var doc = WordprocessingDocument.Create(PathOf("c.docx"), WordprocessingDocumentType.Document))
        {
            var main = doc.AddMainDocumentPart();
            main.Document = new W.Document(new W.Body(
                new W.Paragraph(new W.Run(new W.Text("Abgabe bis Freitag"))),
                new W.Paragraph(new W.Run(new W.Text("Zweiter Absatz")))));
        }

        var text = await _extractor.ExtractAsync(PathOf("c.docx"), 1000, Ct);

        Assert.Equal("Abgabe bis Freitag\nZweiter Absatz", text.Text);
    }

    [Fact]
    public async Task Excel_workbook_with_shared_strings()
    {
        using (var doc = SpreadsheetDocument.Create(PathOf("d.xlsx"), SpreadsheetDocumentType.Workbook))
        {
            var workbook = doc.AddWorkbookPart();
            var strings = workbook.AddNewPart<SharedStringTablePart>();
            strings.SharedStringTable = new S.SharedStringTable(new S.SharedStringItem(new S.Text("Position")));
            var sheet = workbook.AddNewPart<WorksheetPart>();
            sheet.Worksheet = new S.Worksheet(new S.SheetData(new S.Row(
                new S.Cell { CellValue = new S.CellValue("0"), DataType = S.CellValues.SharedString },
                new S.Cell { CellValue = new S.CellValue("42") })));
            workbook.Workbook = new S.Workbook(new S.Sheets(new S.Sheet { Id = workbook.GetIdOfPart(sheet), SheetId = 1, Name = "Liste" }));
        }

        var text = await _extractor.ExtractAsync(PathOf("d.xlsx"), 1000, Ct);

        Assert.Equal("# Liste\nPosition\t42", text.Text);
    }

    [Fact]
    public async Task PowerPoint_presentation()
    {
        using (var doc = PresentationDocument.Create(PathOf("e.pptx"), PresentationDocumentType.Presentation))
        {
            var presentation = doc.AddPresentationPart();
            var slide = presentation.AddNewPart<SlidePart>();
            slide.Slide = new P.Slide(new P.CommonSlideData(new P.ShapeTree(new P.Shape(
                new P.TextBody(new A.BodyProperties(), new A.Paragraph(new A.Run(new A.Text("Ziele 2027"))))))));
            presentation.Presentation = new P.Presentation(new P.SlideIdList(
                new P.SlideId { Id = 256U, RelationshipId = presentation.GetIdOfPart(slide) }));
        }

        var text = await _extractor.ExtractAsync(PathOf("e.pptx"), 1000, Ct);

        Assert.Equal("# Slide 1\nZiele 2027", text.Text);
    }

    [Fact]
    public async Task Pdf_document()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        builder.AddPage(PageSize.A4).AddText("Lieferung bis Ende Monat", 12, new PdfPoint(50, 700), font);
        File.WriteAllBytes(PathOf("f.pdf"), builder.Build());

        var text = await _extractor.ExtractAsync(PathOf("f.pdf"), 1000, Ct);

        Assert.Equal("Lieferung bis Ende Monat", text.Text);
    }

    [Fact]
    public async Task Broken_file_is_reported_as_failed()
    {
        File.WriteAllText(PathOf("g.pdf"), "not a pdf");

        var text = await _extractor.ExtractAsync(PathOf("g.pdf"), 1000, Ct);

        Assert.True(text.Failed);
        Assert.Null(text.Text);
    }

    [Fact]
    public async Task Unsupported_type_has_no_text_and_is_no_failure()
    {
        File.WriteAllBytes(PathOf("h.zip"), [1, 2, 3]);

        var text = await _extractor.ExtractAsync(PathOf("h.zip"), 1000, Ct);

        Assert.Null(text.Text);
        Assert.False(text.Failed);
    }

    [Fact]
    public async Task Text_is_cut_at_the_limit()
    {
        File.WriteAllText(PathOf("i.md"), new string('x', 50));

        var text = await _extractor.ExtractAsync(PathOf("i.md"), 10, Ct);

        Assert.Equal(10, text.Text!.Length);
        Assert.True(text.Truncated);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
