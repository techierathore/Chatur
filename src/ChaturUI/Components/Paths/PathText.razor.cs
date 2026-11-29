using Microsoft.AspNetCore.Components;

namespace ChaturUI.Components.Paths;

/// <summary>
/// Shows a path so it wraps at its separators (<c>/</c> or <c>\</c>) and never overflows its box. Presentation only:
/// the text read and copied is the path exactly as given.
/// </summary>
public partial class PathText
{
    /// <summary>The path to show.</summary>
    [Parameter]
    public string Path { get; set; } = string.Empty;

    /// <summary>The path cut after each separator, so a line can break there; joined, the parts are the path again.</summary>
    private IEnumerable<string> Parts
    {
        get
        {
            var vStart = 0;
            for (var vIndex = 0; vIndex < Path.Length; vIndex++)
            {
                if (Path[vIndex] is '/' or '\\')
                {
                    yield return Path[vStart..(vIndex + 1)];
                    vStart = vIndex + 1;
                }
            }

            if (vStart < Path.Length)
            {
                yield return Path[vStart..];
            }
        }
    }
}
