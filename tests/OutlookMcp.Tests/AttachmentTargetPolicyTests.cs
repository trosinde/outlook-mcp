using OutlookMcp.Core;
using OutlookMcp.Core.Attachments;
using OutlookMcp.Core.Stores;

namespace OutlookMcp.Tests;

/// <summary>Where outlook_mail_save_attachments may write (spec «Attachments only into allowed folders», design D3).</summary>
public sealed class AttachmentTargetPolicyTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "attach-" + Guid.NewGuid().ToString("N"));

    public AttachmentTargetPolicyTests()
    {
        Directory.CreateDirectory(Allowed);
        Directory.CreateDirectory(Other);
    }

    private string Allowed => Path.Combine(_root, "tp", "daten");

    private string Other => Path.Combine(_root, "other");

    private static string Code(Action action) => Assert.Throws<OutlookException>(action).Code;

    [Fact]
    public void Empty_list_allows_nothing()
    {
        Assert.Equal(ErrorCodes.TargetNotAllowed, Code(() => AttachmentTargetPolicy.ResolveFolder(Allowed, [])));
    }

    [Fact]
    public void Allowed_folder_and_its_subfolders_are_accepted()
    {
        var sub = Path.Combine(Allowed, "aufgaben", "7", "anhaenge");

        Assert.Equal(Path.GetFullPath(Allowed), AttachmentTargetPolicy.ResolveFolder(Allowed, [Allowed]));
        Assert.Equal(Path.GetFullPath(sub), AttachmentTargetPolicy.ResolveFolder(sub, [Allowed + Path.DirectorySeparatorChar]));
        Assert.False(Directory.Exists(sub)); // the check creates nothing
    }

    [Fact]
    public void Folder_outside_is_refused()
    {
        Assert.Equal(ErrorCodes.TargetNotAllowed, Code(() => AttachmentTargetPolicy.ResolveFolder(Other, [Allowed])));
    }

    [Fact]
    public void Sibling_with_the_same_prefix_is_refused()
    {
        Assert.Equal(ErrorCodes.TargetNotAllowed, Code(() => AttachmentTargetPolicy.ResolveFolder(Allowed + "-copy", [Allowed])));
    }

    [Fact]
    public void Escape_with_dots_is_refused()
    {
        var escape = Allowed + Path.DirectorySeparatorChar + ".." + Path.DirectorySeparatorChar + "other";

        Assert.Equal(ErrorCodes.TargetNotAllowed, Code(() => AttachmentTargetPolicy.ResolveFolder(escape, [Allowed])));
    }

    [Theory]
    [InlineData(@"\\server\share\daten")]
    [InlineData(@"\\?\C:\daten")]
    [InlineData(@"\\.\C:\daten")]
    [InlineData("//server/share/daten")]
    [InlineData("relative/daten")]
    public void Network_device_and_relative_paths_are_refused(string target)
    {
        Assert.Equal(ErrorCodes.TargetNotAllowed, Code(() => AttachmentTargetPolicy.ResolveFolder(target, [Allowed, @"\\server\share"])));
    }

    [Fact]
    public void Link_inside_the_allowed_folder_that_points_outside_is_refused()
    {
        var link = Path.Combine(Allowed, "link");
        try
        {
            Directory.CreateSymbolicLink(link, Other);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            Assert.Skip("Symbolic links need developer mode on Windows: " + ex.Message);
        }

        Assert.Equal(ErrorCodes.TargetNotAllowed, Code(() => AttachmentTargetPolicy.ResolveFolder(Path.Combine(link, "sub"), [Allowed])));
    }

    [Theory]
    [InlineData(@"..\..\evil.txt", "evil.txt")]
    [InlineData("../../evil.txt", "evil.txt")]
    [InlineData(@"C:\Windows\win.ini", "win.ini")]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("com1.pdf", "_com1.pdf")]
    [InlineData("a<b>c:d|e?f*g\".pdf", "a_b_c_d_e_f_g_.pdf")]
    [InlineData("offer.pdf. ", "offer.pdf")]
    [InlineData("", "attachment")]
    [InlineData("..", "attachment")]
    [InlineData("console.txt", "console.txt")]
    public void File_names_are_reduced_to_a_safe_plain_name(string name, string expected)
    {
        Assert.Equal(expected, AttachmentTargetPolicy.SafeFileName(name));
    }

    [Fact]
    public void Long_names_keep_their_extension()
    {
        var name = AttachmentTargetPolicy.SafeFileName(new string('x', 400) + ".pdf");

        Assert.Equal(AttachmentTargetPolicy.MaxNameLength, name.Length);
        Assert.EndsWith(".pdf", name, StringComparison.Ordinal);
    }

    [Fact]
    public void Existing_files_get_a_counter_and_stay_unchanged()
    {
        File.WriteAllText(Path.Combine(Allowed, "offer.pdf"), "old");
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var first = AttachmentTargetPolicy.UniquePath(Allowed, "offer.pdf", taken);
        var second = AttachmentTargetPolicy.UniquePath(Allowed, "offer.pdf", taken);

        Assert.Equal(Path.Combine(Allowed, "offer (2).pdf"), first);
        Assert.Equal(Path.Combine(Allowed, "offer (3).pdf"), second);
        Assert.Equal("old", File.ReadAllText(Path.Combine(Allowed, "offer.pdf")));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
