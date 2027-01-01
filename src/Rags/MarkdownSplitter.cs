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
        string? fence = null;

        foreach (var line in markdown.ReplaceLineEndings("\n").Split('\n'))
        {
            // A line with # inside a code block is code, not a heading.
            var marker = Fence().Match(line);
            if (fence is null && marker.Success)
                fence = marker.Groups[1].Value;
            else if (fence is not null && marker.Success && marker.Groups[2].Value.Trim() == ""
                     && marker.Groups[1].Value.StartsWith(fence, StringComparison.Ordinal))
                fence = null;

            var match = Heading().Match(line);
            if (fence is null && match.Success)
            {
                AddSection();
                heading = match.Groups[1].Value;
            }
            else
            {
                section.Add(line);
            }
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

    [GeneratedRegex(@"^ {0,3}#{1,6}[ \t]+(.*?)(?:[ \t]+#+)?[ \t]*$")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^ {0,3}(`{3,}|~{3,})(.*)$")]
    private static partial Regex Fence();

    [GeneratedRegex(@"\S+")]
    private static partial Regex Word();
}
