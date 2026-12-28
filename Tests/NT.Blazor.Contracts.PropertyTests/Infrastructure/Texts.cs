namespace NT.Blazor.Contracts.PropertyTests.Infrastructure;

/// <summary>
///     Generators of valid Unicode text, weighted towards what URLs, headers, forms and C# give a meaning.
/// </summary>
internal static class Texts {
    private static readonly string[] _special = [" ", "&", "=", "?", "#", "%", "%2F", "%00", "+", "/", "\\", ".", "..", ",", ";", ":", "\"", "'", "<", ">", "{", "}", "|", "~", "@", "\t", "\r", "\n", "\r\n", "\0", "\u00e9", "\u6f22", "\ud83d\ude00", "\u202e", "\ufeff"];

    /// <summary>Any text, empty included.</summary>
    public static readonly Gen<string> Any = Gen.OneOf(Gen.OneOf(_special), Gen.String[Gen.Char.AlphaNumeric, 0, 4]).Array[0, 6].Select(string.Concat);

    /// <summary>Text HTTP can carry in a header: printable ASCII, not blank, with no space at either end.</summary>
    public static readonly Gen<string> HeaderValue = Gen.Char[' ', '~'].Array[1, 12].Select(chars => new string(chars).Trim()).Where(text => text.Length > 0);
}