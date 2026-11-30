using System.Text.Json;
using System.Xml.Linq;

namespace Chatur.Core.Browsers;

/// <summary>What a Mac application's <c>Info.plist</c> says that decides whether it is a browser (REQ-UI-134).</summary>
/// <param name="BundleId">The <c>CFBundleIdentifier</c>.</param>
/// <param name="Name">The <c>CFBundleDisplayName</c>, else the <c>CFBundleName</c>; empty when it has neither.</param>
/// <param name="UrlSchemes">Every scheme in <c>CFBundleURLTypes</c>, lower case.</param>
/// <param name="OpensHtml">Whether <c>CFBundleDocumentTypes</c> says it opens HTML documents (<c>public.html</c> or the <c>html</c> extension).</param>
public sealed record InfoPlist(string BundleId, string Name, IReadOnlyList<string> UrlSchemes, bool OpensHtml = true)
{
    /// <summary>
    /// Whether the application is a browser, by the rule macOS itself uses to offer a default browser: it opens <c>http</c> and
    /// <c>https</c> addresses and HTML documents. An application that only handles the web schemes (a screen recorder, a chat
    /// client's link handler) is not one.
    /// </summary>
    public bool OpensWebAddresses => UrlSchemes.Contains("http") && UrlSchemes.Contains("https") && OpensHtml;

    /// <summary>Reads the JSON that <c>plutil -convert json</c> writes for a property list.</summary>
    /// <param name="aJson">The JSON text.</param>
    /// <returns>The reading, or <see langword="null"/> when it is not a property list with a bundle identifier.</returns>
    public static InfoPlist? FromJson(string aJson)
    {
        try
        {
            using var vDocument = JsonDocument.Parse(aJson);
            var vRoot = vDocument.RootElement;
            if (vRoot.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var vSchemes = new List<string>();
            if (vRoot.TryGetProperty("CFBundleURLTypes", out var vTypes) && vTypes.ValueKind == JsonValueKind.Array)
            {
                foreach (var vType in vTypes.EnumerateArray())
                {
                    if (vType.ValueKind == JsonValueKind.Object
                        && vType.TryGetProperty("CFBundleURLSchemes", out var vList)
                        && vList.ValueKind == JsonValueKind.Array)
                    {
                        vSchemes.AddRange(vList.EnumerateArray()
                            .Where(e => e.ValueKind == JsonValueKind.String)
                            .Select(e => e.GetString()!.ToLowerInvariant()));
                    }
                }
            }

            var vHtml = false;
            if (vRoot.TryGetProperty("CFBundleDocumentTypes", out var vDocTypes) && vDocTypes.ValueKind == JsonValueKind.Array)
            {
                foreach (var vDocType in vDocTypes.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object))
                {
                    vHtml |= StringsOf(vDocType, "LSItemContentTypes").Contains("public.html", StringComparer.OrdinalIgnoreCase)
                        || StringsOf(vDocType, "CFBundleTypeExtensions").Contains("html", StringComparer.OrdinalIgnoreCase);
                }
            }

            var vId = StringOf(vRoot, "CFBundleIdentifier");
            return vId.Length == 0 ? null : new InfoPlist(vId, StringOf(vRoot, "CFBundleDisplayName") is { Length: > 0 } vDisplay ? vDisplay : StringOf(vRoot, "CFBundleName"), vSchemes, vHtml);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Reads an XML property list directly, which needs no program to be run (most browsers ship this form).</summary>
    /// <param name="aXml">The XML text.</param>
    /// <returns>The reading, or <see langword="null"/> when it is not a property list with a bundle identifier.</returns>
    public static InfoPlist? FromXml(string aXml)
    {
        try
        {
            var vDocument = XDocument.Parse(aXml);
            var vDict = vDocument.Root?.Element("dict");
            if (vDict is null)
            {
                return null;
            }

            var vValues = DictOf(vDict);
            var vSchemes = new List<string>();
            if (vValues.TryGetValue("CFBundleURLTypes", out var vTypes) && vTypes.Name == "array")
            {
                foreach (var vType in vTypes.Elements("dict"))
                {
                    if (DictOf(vType).TryGetValue("CFBundleURLSchemes", out var vList) && vList.Name == "array")
                    {
                        vSchemes.AddRange(vList.Elements("string").Select(e => e.Value.ToLowerInvariant()));
                    }
                }
            }

            var vHtml = false;
            if (vValues.TryGetValue("CFBundleDocumentTypes", out var vDocTypes) && vDocTypes.Name == "array")
            {
                foreach (var vDocType in vDocTypes.Elements("dict"))
                {
                    var vDoc = DictOf(vDocType);
                    vHtml |= TextsOf(vDoc, "LSItemContentTypes").Contains("public.html", StringComparer.OrdinalIgnoreCase)
                        || TextsOf(vDoc, "CFBundleTypeExtensions").Contains("html", StringComparer.OrdinalIgnoreCase);
                }
            }

            var vId = TextOf(vValues, "CFBundleIdentifier");
            return vId.Length == 0 ? null : new InfoPlist(vId, TextOf(vValues, "CFBundleDisplayName") is { Length: > 0 } vDisplay ? vDisplay : TextOf(vValues, "CFBundleName"), vSchemes, vHtml);
        }
        catch (System.Xml.XmlException)
        {
            return null;
        }
    }

    private static string StringOf(JsonElement aObject, string aName) =>
        aObject.TryGetProperty(aName, out var vValue) && vValue.ValueKind == JsonValueKind.String ? vValue.GetString() ?? string.Empty : string.Empty;

    private static IEnumerable<string> StringsOf(JsonElement aObject, string aName) =>
        aObject.TryGetProperty(aName, out var vList) && vList.ValueKind == JsonValueKind.Array
            ? vList.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!)
            : [];

    private static IEnumerable<string> TextsOf(Dictionary<string, XElement> aValues, string aName) =>
        aValues.TryGetValue(aName, out var vList) && vList.Name == "array" ? vList.Elements("string").Select(e => e.Value) : [];

    private static string TextOf(Dictionary<string, XElement> aValues, string aName) =>
        aValues.TryGetValue(aName, out var vValue) && vValue.Name == "string" ? vValue.Value : string.Empty;

    /// <summary>A plist dict is a flat run of key elements, each followed by its value element.</summary>
    private static Dictionary<string, XElement> DictOf(XElement aDict)
    {
        var vResult = new Dictionary<string, XElement>(StringComparer.Ordinal);
        var vElements = aDict.Elements().ToList();
        for (var vIndex = 0; vIndex + 1 < vElements.Count; vIndex++)
        {
            if (vElements[vIndex].Name == "key")
            {
                vResult[vElements[vIndex].Value] = vElements[vIndex + 1];
            }
        }

        return vResult;
    }
}
