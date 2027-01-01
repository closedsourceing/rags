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

    /// <summary>Splits at headings. Each row of a table is a passage of its own, with the header row above it.</summary>
    public static IReadOnlyList<Passage> Split(string path, string markdown)
    {
        var passages = new List<Passage>();
        var heading = "";
        var text = new List<string>();
        string? openFence = null;

        var lines = markdown.ReplaceLineEndings("\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            // Inside a code block, a line with # is no heading, and a line with | is no table.
            if (openFence is null && Heading().Match(lines[i]) is { Success: true } match)
            {
                AddText();
                heading = match.Groups[1].Value;
            }
            else if (openFence is null && StartsTable(lines, i))
            {
                AddText();
                var rows = lines.Skip(i + 2).TakeWhile(IsTableRow).ToList();
                AddTable(lines[i], rows);
                i += 1 + rows.Count; // the line of dashes, and the rows
            }
            else
            {
                openFence = FenceAfter(lines[i], openFence);
                text.Add(lines[i]);
            }
        }
        AddText();
        return passages;

        void AddText()
        {
            foreach (var part in Parts(string.Join('\n', text), MaxWords)) Add(part);
            text.Clear();
        }

        void AddTable(string header, List<string> rows)
        {
            if (rows.Count == 0) Add(header.Trim());
            foreach (var part in rows.SelectMany(row => Parts(row, MaxWords - CountWords(header))))
                Add($"{header.Trim()}\n{part}");
        }

        void Add(string passage) => passages.Add(new Passage(path, heading, passages.Count, passage));
    }

        /// <summary>A table starts with a header row and a line of dashes. With a very long header it is read as text.</summary>
        private static bool StartsTable(string[] lines, int i) =>
            i + 1 < lines.Length && IsTableRow(lines[i]) && lines[i + 1].Contains('|')
            && Dashes().IsMatch(lines[i + 1]) && CountWords(lines[i]) <= MaxWords / 2;

        private static bool IsTableRow(string line) =>
            line.Contains('|') && !Heading().IsMatch(line) && !Fence().IsMatch(line);

        private static int CountWords(string text) => Word().Count(text);

        private static IEnumerable<string> Parts(string text, int maxWords) =>
            Word().Matches(text).Chunk(maxWords).Select(words => text[words[0].Index..(words[^1].Index + words[^1].Length)]);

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

        [GeneratedRegex(@"^ {0,3}\|?[ \t]*:?-+:?[ \t]*(?:\|[ \t]*:?-+:?[ \t]*)*\|?[ \t]*$")]
        private static partial Regex Dashes();

        [GeneratedRegex(@"\S+")]
        private static partial Regex Word();
}
