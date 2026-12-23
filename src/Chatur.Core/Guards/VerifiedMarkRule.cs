using System.Text.RegularExpressions;

namespace Chatur.Core.Guards;

/// <summary>
/// Says whether a proposed file write marks a requirement verified in a project's checklist
/// (REQ-FN-030). Text in, answer out: <see cref="RoleRightsGuard"/> decides who may do it.
/// </summary>
/// <remarks>
/// A checklist is any markdown file with "checklist" in its name (what the board reads). A requirement
/// is marked verified when the new text holds more "Verified" rows or detail bullets for its id than
/// the text on disk, or when a row already there with another status becomes "Done (pre-existing)",
/// which the board counts as verified. Rows that were already verified pass through untouched.
/// </remarks>
public static partial class VerifiedMarkRule
{
    private const string VerifiedWord = "verified";
    private const string PreExistingWord = "done (pre-existing)";

    [GeneratedRegex(@"REQ-[A-Z]+-\d+", RegexOptions.IgnoreCase)]
    private static partial Regex RequirementId();

    [GeneratedRegex(@"^\s*[-*]\s+\*\*(?<id>REQ-[A-Z]+-\d+)\*\*.*\s\*\*\s*Verified[^*]*\*\*\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex VerifiedBullet();

    [GeneratedRegex(@"(?<!\\)\|")]
    private static partial Regex CellBorder();

    /// <summary>True when the file's name makes it a requirements checklist.</summary>
    /// <param name="aPath">The file's path or name.</param>
    public static bool IsChecklist(string aPath)
    {
        var vName = Path.GetFileName(aPath.Replace('\\', '/').TrimEnd('/', ' ', '.'));
        return vName.EndsWith(".md", StringComparison.OrdinalIgnoreCase) && vName.Contains("checklist", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The requirements the new text marks verified that the old text did not, in id order.</summary>
    /// <param name="aBefore">The checklist's text on disk; empty for a new file.</param>
    /// <param name="aAfter">The text the write would leave.</param>
    public static IReadOnlyList<string> NewlyVerified(string? aBefore, string? aAfter)
    {
        var vBefore = Read(aBefore);
        var vAfter = Read(aAfter);
        var vMarked = new List<string>();
        foreach (var (vId, vNow) in vAfter)
        {
            var vWas = vBefore.GetValueOrDefault(vId) ?? new Marks();
            var vPreExisting = vNow.PreExisting > vWas.PreExisting && vWas.Rows > 0 && vWas.Verified == 0 && vWas.PreExisting == 0;
            if (vNow.Verified > vWas.Verified || vPreExisting)
            {
                vMarked.Add(vId);
            }
        }

        vMarked.Sort(StringComparer.Ordinal);
        return vMarked;
    }

    private static Dictionary<string, Marks> Read(string? aText)
    {
        var vMarks = new Dictionary<string, Marks>(StringComparer.OrdinalIgnoreCase);
        foreach (var vLine in (aText ?? string.Empty).Split('\n', '\r'))
        {
            var vBullet = VerifiedBullet().Match(vLine);
            if (vBullet.Success)
            {
                Of(vMarks, vBullet.Groups["id"].Value).Verified++;
                continue;
            }

            var vTrimmed = vLine.Trim();
            if (!vTrimmed.StartsWith('|'))
            {
                continue;
            }

            var vCells = CellBorder().Split(vTrimmed[1..]);
            var vId = RequirementId().Match(vCells[0]);
            if (!vId.Success || vCells.Length < 3)
            {
                continue;
            }

            var vStatus = vCells[2].Trim().Trim('*', '_', '`', ' ');
            var vEntry = Of(vMarks, vId.Value);
            vEntry.Rows++;
            if (vStatus.StartsWith(VerifiedWord, StringComparison.OrdinalIgnoreCase))
            {
                vEntry.Verified++;
            }
            else if (vStatus.StartsWith(PreExistingWord, StringComparison.OrdinalIgnoreCase))
            {
                vEntry.PreExisting++;
            }
        }

        return vMarks;
    }

    private static Marks Of(Dictionary<string, Marks> aMarks, string aId)
    {
        if (!aMarks.TryGetValue(aId, out var vMarks))
        {
            vMarks = new Marks();
            aMarks[aId] = vMarks;
        }

        return vMarks;
    }

    private sealed class Marks
    {
        public int Rows { get; set; }

        public int Verified { get; set; }

        public int PreExisting { get; set; }
    }
}
