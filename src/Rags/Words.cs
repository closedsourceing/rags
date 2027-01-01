using System.Text.RegularExpressions;

namespace Rags;

internal static partial class Words
{
    /// <summary>The words and numbers of a text, in lower case.</summary>
    public static IEnumerable<string> Of(string text) =>
        Word().Matches(text).Select(m => m.Value.ToLowerInvariant());

        [GeneratedRegex(@"[\p{L}\p{M}\p{N}]+")]
        private static partial Regex Word();
}
