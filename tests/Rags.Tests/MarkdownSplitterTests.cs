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

    [Fact(DisplayName = "AC39 AC40 Each table row is a passage with the header row, and the text around it stays")]
    public void Table_rows()
    {
        var passages = MarkdownSplitter.Split("a.md",
            "# Team\nBefore.\n\n| Role | Does |\n|---|:---:|\n| Tester | Tests |\n| Sponsor | Pays |\n\nAfter.\n# Next\nText");

        Assert.Equal(
            [
                new("a.md", "Team", 0, "Before."),
                new("a.md", "Team", 1, "| Role | Does |\n| Tester | Tests |"),
                new("a.md", "Team", 2, "| Role | Does |\n| Sponsor | Pays |"),
                new("a.md", "Team", 3, "After."),
                new Passage("a.md", "Next", 4, "Text"),
            ],
            passages);
    }

    [Theory(DisplayName = "AC39 Tables are found without outer lines, at the end of a file, and next to a heading or code")]
    [InlineData("Role | Does\n--- | ---\nTester | Tests", "Role | Does\nTester | Tests")]
    [InlineData("| Role |\n|---|\n| Tester |\n# A | B", "| Role |\n| Tester |")]
    [InlineData("| Role |\n|---|\n| Tester |\n```a | b\ncode\n```", "| Role |\n| Tester |", "```a | b\ncode\n```")]
    [InlineData("| Role | Does |\n|---|---|", "| Role | Does |")]
    public void Kinds_of_tables(string markdown, params string[] expected) =>
        Assert.Equal(expected, MarkdownSplitter.Split("a.md", markdown).Select(p => p.Text));

    [Theory(DisplayName = "AC40 What only looks like a table stays as it is")]
    [InlineData("```\n| Role | Does |\n|---|---|\n| Tester | Tests |\n```")]
    [InlineData("This | that\nand more")]
    [InlineData("This | that\n---\nand more")]
    [InlineData("No table\n|---|---|")]
    public void No_table(string markdown) =>
        Assert.Equal(markdown, Assert.Single(MarkdownSplitter.Split("a.md", markdown)).Text);

    [Theory(DisplayName = "AC41 A long table row is split, and each part has the header row")]
    [InlineData(195, 1)]
    [InlineData(196, 2)]
    [InlineData(500, 3)]
    public void Long_table_row(int words, int expected)
    {
        var all = Enumerable.Range(1, words).Select(i => $"w{i}").ToList();

        var passages = MarkdownSplitter.Split("a.md", $"| Role |\n|---|\n| Tester {string.Join(' ', all)}");

        Assert.Equal(expected, passages.Count);
        Assert.All(passages, p => Assert.StartsWith("| Role |\n", p.Text));
        Assert.All(passages, p => Assert.InRange(p.Text.Split([' ', '\n']).Length, 1, 200));
        Assert.Equal(all, passages.SelectMany(p => p.Text.Split([' ', '\n'])).Where(w => w.StartsWith('w')));
    }

    [Fact(DisplayName = "AC41 A table with a very long header is read as text, and no word is lost")]
    public void Long_header()
    {
        var header = string.Join(" | ", Enumerable.Range(1, 120).Select(i => $"h{i}"));

        var passages = MarkdownSplitter.Split("a.md", $"{header}\n---|---\na | b");

        Assert.All(passages, p => Assert.InRange(p.Text.Split([' ', '\n']).Length, 1, 200));
        Assert.Equal(120, passages.SelectMany(p => p.Text.Split([' ', '\n'])).Count(w => w.StartsWith('h')));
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
