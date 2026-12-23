namespace Chatur.Core.Files;

/// <summary>
/// Keeps a file's own line endings through an edit (REQ-FN-044). The editor is a browser text area, which
/// hands every line break back as a bare line feed, so what it returns is put back into the file's style.
/// </summary>
public static class LineEndings
{
    /// <summary>The text with every line break as a bare line feed, as a text area holds it.</summary>
    /// <param name="aText">The text as the file holds it.</param>
    public static string ToEditor(string aText) =>
        aText.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    /// <summary>
    /// The edited text in the original's line endings. Lines left untouched at the start and the end keep their
    /// own ending, so a file with mixed endings keeps them; changed and new lines take the ending most lines use.
    /// An edit that only comes back to the original returns the original itself.
    /// </summary>
    /// <param name="aOriginal">The text as the file holds it.</param>
    /// <param name="aEdited">The editor's text.</param>
    public static string Keep(string aOriginal, string aEdited)
    {
        var vEdited = ToEditor(aEdited);
        if (string.Equals(vEdited, ToEditor(aOriginal), StringComparison.Ordinal))
        {
            return aOriginal;
        }

        var vOld = Split(aOriginal);
        var vNew = vEdited.Split('\n');
        var vMain = vOld.Where(l => l.Ending.Length > 0).GroupBy(l => l.Ending)
            .OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? "\n";

        var vHead = 0;
        while (vHead < vOld.Count && vHead < vNew.Length - 1 && vOld[vHead].Ending.Length > 0 && vOld[vHead].Text == vNew[vHead])
        {
            vHead++;
        }

        var vTail = 0;
        while (vTail < vOld.Count - vHead && vTail < vNew.Length - vHead && vOld[^(vTail + 1)].Text == vNew[^(vTail + 1)])
        {
            vTail++;
        }

        var vResult = new System.Text.StringBuilder(aEdited.Length + vNew.Length);
        for (var vI = 0; vI < vNew.Length; vI++)
        {
            vResult.Append(vNew[vI]);
            if (vI == vNew.Length - 1)
            {
                break;
            }

            var vFromEnd = vNew.Length - vI;
            var vKept = vI < vHead ? vOld[vI].Ending : vFromEnd <= vTail ? vOld[^vFromEnd].Ending : vMain;
            vResult.Append(vKept.Length > 0 ? vKept : vMain);
        }

        return vResult.ToString();
    }

    // Each line with the break that ends it; the last line's break is empty.
    private static List<(string Text, string Ending)> Split(string aText)
    {
        var vLines = new List<(string, string)>();
        var vStart = 0;
        for (var vI = 0; vI < aText.Length; vI++)
        {
            if (aText[vI] is not ('\r' or '\n'))
            {
                continue;
            }

            var vLength = aText[vI] == '\r' && vI + 1 < aText.Length && aText[vI + 1] == '\n' ? 2 : 1;
            vLines.Add((aText[vStart..vI], aText.Substring(vI, vLength)));
            vI += vLength - 1;
            vStart = vI + 1;
        }

        vLines.Add((aText[vStart..], string.Empty));
        return vLines;
    }
}
