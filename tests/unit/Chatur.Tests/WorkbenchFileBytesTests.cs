using System.Text;
using Chatur.Core.Files;
using Chatur.Tests.Support;
using Xunit;

namespace Chatur.Tests;

/// <summary>
/// What a save leaves on disk byte for byte (REQ-FN-044), and which solution the files tree is rooted in
/// (REQ-UI-039), against a migrated temporary database and a temporary project folder.
/// </summary>
public sealed class WorkbenchFileBytesTests : MigratedDatabaseFixture
{
    private readonly string objPath = Path.Combine(TestScratch.Root, $"chatur-tests-bytes-{Guid.NewGuid():N}");
    private readonly int objProjectId;

    /// <summary>Creates an empty project folder and its row.</summary>
    public WorkbenchFileBytesTests()
    {
        Directory.CreateDirectory(objPath);
        objProjectId = CreateProject("Bytes", objPath);
    }

    /// <summary>When a file with or without a byte order mark is saved, then it keeps its own encoding (REQ-FN-044).</summary>
    [Theory(DisplayName = "REQ-FN-044 a save keeps the file's encoding and byte order mark")]
    [InlineData("utf-8", true)]
    [InlineData("utf-8", false)]
    [InlineData("utf-16", true)]
    [InlineData("utf-16BE", true)]
    [InlineData("iso-8859-1", false)]
    public async Task SaveKeepsTheEncoding(string aName, bool aMarked)
    {
        var vEncoding = Encoding.GetEncoding(aName);
        byte[] vMark = aMarked ? vEncoding.GetPreamble() : [];
        var vFile = Path.Combine(objPath, "a.txt");
        File.WriteAllBytes(vFile, [.. vMark, .. vEncoding.GetBytes("café\r\n")]);
        var vFiles = new FileActions(CreateFactory());

        var vText = await vFiles.ReadAsync(objProjectId, "a.txt");
        await vFiles.SaveAsync(objProjectId, "a.txt", vText + "né\r\n");

        Assert.Equal("café\r\n", vText);
        Assert.Equal([.. vMark, .. vEncoding.GetBytes("café\r\nné\r\n")], File.ReadAllBytes(vFile));
    }

    /// <summary>When the editor hands back bare line feeds, then the file's own line endings are put back (REQ-FN-044).</summary>
    [Theory(DisplayName = "REQ-FN-044 an edit keeps the file's line endings")]
    [InlineData("a\r\nb\r\n", "a\nB\nc\n", "a\r\nB\r\nc\r\n")]
    [InlineData("a\nb\n", "a\nB\n", "a\nB\n")]
    [InlineData("a\rb", "a\nb\nc", "a\rb\rc")]
    [InlineData("one\r\ntwo\nthree\r\nfour\r\n", "one\ntwo\nTHREE\nfour\n", "one\r\ntwo\nTHREE\r\nfour\r\n")]
    [InlineData("x\r\ny\nz", "x\ny\nz", "x\r\ny\nz")]
    [InlineData("", "a\nb", "a\nb")]
    public void EditKeepsLineEndings(string aOriginal, string aEdited, string aExpected) =>
        Assert.Equal(aExpected, LineEndings.Keep(aOriginal, aEdited));

    /// <summary>When a solution is opened beside another one, then the tree is rooted in the opened one (REQ-UI-039).</summary>
    [Fact(DisplayName = "REQ-UI-039 the tree is rooted in the solution that was opened")]
    public async Task TreeIsRootedInTheOpenedSolution()
    {
        File.WriteAllText(Path.Combine(objPath, "Another.sln"), string.Empty);
        File.WriteAllText(Path.Combine(objPath, "Zed.sln"), string.Empty);
        var vId = CreateProject("Zed", Path.Combine(objPath, "Zed.sln"));

        var vRoot = Assert.Single(await new FileActions(CreateFactory()).TreeAsync(vId));

        Assert.Equal("Zed.sln", vRoot.RelativePath);
        Assert.Contains(vRoot.Children, n => n.Name == "Another.sln");
    }

    /// <summary>When a path names a sibling folder whose name begins with the project's, then it is refused (REQ-FN-044).</summary>
    [Fact(DisplayName = "REQ-FN-044 a sibling folder is outside the project")]
    public async Task SiblingFolderIsOutside()
    {
        var vSibling = "../" + Path.GetFileName(objPath) + "-other/x.txt";

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => new FileActions(CreateFactory()).SaveAsync(objProjectId, vSibling, "x"));
    }
}
