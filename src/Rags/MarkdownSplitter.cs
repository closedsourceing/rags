using System.Text.RegularExpressions;

namespace Rags;

public static partial class MarkdownSplitter
{
    public const int MaxWords = 200;

    /// <summary>Reads all Markdown files of a folder and its subfolders.</summary>
    public static IReadOnlyList<Passage> ReadFolder(string folder)
    {
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException($"The folder '{folder}' does not exist.");

        return Directory.EnumerateFiles(folder, "*.md", SearchOption.AllDirectories)
            .Select(file => (File: file, Path: Path.GetRelativePath(folder, file).Replace('\\', '/')))
            .OrderBy(f => f.Path, StringComparer.Ordinal)
            .SelectMany(f => Split(f.Path, File.ReadAllText(f.File)))
            .ToList();
    }

    public static IReadOnlyList<Passage> Split(string path, string markdown)
    {
        var passages = new List<Passage>();
        var heading = "";
        var section = new List<string>();
        string? openFence = null;

        foreach (var line in markdown.ReplaceLineEndings("\n").Split('\n'))
        {
            // A line with # inside a code block is code, not a heading.
            if (openFence is null && Heading().Match(line) is { Success: true } match)
            {
                AddSection();
                heading = match.Groups[1].Value;
                continue;
            }
            openFence = FenceAfter(line, openFence);
            section.Add(line);
        }
        AddSection();
        return passages;

        void AddSection()
        {
            var text = string.Join('\n', section);
            section.Clear();
            foreach (var words in Word().Matches(text).Chunk(MaxWords))
            {
                var end = words[^1].Index + words[^1].Length;
                passages.Add(new Passage(path, heading, passages.Count, text[words[0].Index..end]));
            }
        }
    }

        /// <summary>The marker of the code block that is open after this line, or null.</summary>
        private static string? FenceAfter(string line, string? openFence)
        {
            var fence = Fence().Match(line);
            if (!fence.Success) return openFence;

            var marker = fence.Groups[1].Value;
            if (openFence is null) return marker;

            var closes = marker.StartsWith(openFence, StringComparison.Ordinal)
                && string.IsNullOrWhiteSpace(fence.Groups[2].Value);
            return closes ? null : openFence;
        }

        [GeneratedRegex(@"^ {0,3}#{1,6}[ \t]+(.*?)(?:[ \t]+#+)?[ \t]*$")]
        private static partial Regex Heading();

        // After ``` no other ` may follow: ```like this``` is code in one line, and opens no block.
        [GeneratedRegex(@"^ {0,3}(`{3,}(?=[^`]*$)|~{3,})(.*)$")]
        private static partial Regex Fence();

        [GeneratedRegex(@"\S+")]
        private static partial Regex Word();
}
