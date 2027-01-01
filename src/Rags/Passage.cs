namespace Rags;

/// <summary>A part of a document. Position counts the passages of one file, from 0.</summary>
public sealed record Passage(string Path, string Heading, int Position, string Text)
{
    /// <summary>What a search compares with the question.</summary>
    public string SearchText => $"{Heading}\n{Text}";
}
