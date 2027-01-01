namespace Rags.Tests;

public class MarkdownSplitterTests
{
    [Fact(DisplayName = "AC1 A file is split at its headings, and each passage keeps path and heading")]
    public void Splits_at_headings()
    {
        var passages = MarkdownSplitter.Split("a.md", "Intro\n# First\nOne\r\n## Second ##\nTwo\n");

        Assert.Equal(
            [new("a.md", "", 0, "Intro"), new("a.md", "First", 1, "One"), new Passage("a.md", "Second", 2, "Two")],
            passages);
    }

    [Fact(DisplayName = "AC1 A line with # inside a code block is not a heading")]
    public void Code_is_not_a_heading()
    {
        var passages = MarkdownSplitter.Split("a.md", "# Setup\n```bash\n# a comment\nrun\n```\n# Next\nText");

        Assert.Equal(["Setup", "Next"], passages.Select(p => p.Heading));
        Assert.Contains("# a comment", passages[0].Text);
    }

    [Fact(DisplayName = "AC1 Code in one line does not hide the headings after it")]
    public void Inline_code_opens_no_block()
    {
        var passages = MarkdownSplitter.Split("a.md", "# One\n```run```\n# Two\nText");

        Assert.Equal(["One", "Two"], passages.Select(p => p.Heading));
    }

    [Theory(DisplayName = "AC2 A long section is split into passages of at most 200 words, and no word is lost")]
    [InlineData(200, 1)]
    [InlineData(201, 2)]
    [InlineData(450, 3)]
    public void Splits_long_sections(int words, int expected)
    {
        var all = Enumerable.Range(1, words).Select(i => $"w{i}").ToList();

        var passages = MarkdownSplitter.Split("a.md", "# Long\n" + string.Join(' ', all));

        Assert.Equal(expected, passages.Count);
        Assert.All(passages, p => Assert.Equal("Long", p.Heading));
        Assert.All(passages, p => Assert.InRange(p.Text.Split(' ').Length, 1, 200));
        Assert.Equal(all, passages.SelectMany(p => p.Text.Split(' ')));
    }

    [Fact(DisplayName = "AC1 A folder is read with its subfolders, and only Markdown files")]
    public void Reads_a_folder()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            Directory.CreateDirectory(Path.Combine(folder.FullName, "sub"));
            File.WriteAllText(Path.Combine(folder.FullName, "sub", "b.md"), "# B\nText b");
            File.WriteAllText(Path.Combine(folder.FullName, "a.md"), "# A\nText a");
            File.WriteAllText(Path.Combine(folder.FullName, "c.txt"), "Text c");

            Assert.Equal(["a.md", "sub/b.md"], MarkdownSplitter.ReadFolder(folder.FullName).Select(p => p.Path));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact(DisplayName = "AC9 A missing folder is an error that names the folder")]
    public void Missing_folder()
    {
        var error = Assert.Throws<DirectoryNotFoundException>(() => MarkdownSplitter.ReadFolder("no-such-folder"));
        Assert.Contains("no-such-folder", error.Message);
    }
}
