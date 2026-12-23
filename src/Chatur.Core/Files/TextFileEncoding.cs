using System.Text;

namespace Chatur.Core.Files;

/// <summary>
/// Reads and writes a text file in the encoding it already has (REQ-FN-044): its byte order mark stays or stays
/// absent, a UTF-16 or UTF-32 file stays one, and a file that is not valid UTF-8 (an old code page) is read and
/// written byte for byte, so a save never replaces its letters with question marks.
/// </summary>
internal static class TextFileEncoding
{
    // Longest mark first: UTF-32's begins with UTF-16's.
    private static readonly Encoding[] Marked =
    [
        new UTF32Encoding(false, true), new UTF32Encoding(true, true), new UTF8Encoding(true),
        new UnicodeEncoding(false, true), new UnicodeEncoding(true, true)
    ];

    private static readonly UTF8Encoding Strict = new(false, true);

    /// <summary>The file's text, without its byte order mark.</summary>
    public static string Decode(byte[] aBytes)
    {
        var vEncoding = Detect(aBytes, out var vMark);
        return vEncoding.GetString(aBytes, vMark, aBytes.Length - vMark);
    }

    /// <summary>The new text's bytes, in the encoding of the bytes the file holds now.</summary>
    public static byte[] Encode(string aText, byte[] aExisting)
    {
        var vEncoding = Detect(aExisting, out var vMark);
        if (vEncoding.Equals(Encoding.Latin1) && aText.Any(c => c > 'ÿ'))
        {
            // The old code page cannot hold what was typed.
            vEncoding = new UTF8Encoding(false);
        }

        return [.. aExisting.AsSpan(0, vMark), .. vEncoding.GetBytes(aText)];
    }

    private static Encoding Detect(byte[] aBytes, out int aMark)
    {
        foreach (var vCandidate in Marked)
        {
            if (aBytes.AsSpan().StartsWith(vCandidate.Preamble))
            {
                aMark = vCandidate.Preamble.Length;
                return vCandidate;
            }
        }

        aMark = 0;
        try
        {
            Strict.GetCharCount(aBytes);
            return new UTF8Encoding(false);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1;
        }
    }
}
