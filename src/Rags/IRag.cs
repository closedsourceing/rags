namespace Rags;

/// <summary>Answers questions from a set of documents, and names its sources.</summary>
public interface IRag
{
    Task<RagResult> AskAsync(string question, CancellationToken cancellationToken = default);
}

public abstract record RagResult
{
    private RagResult() { }

    /// <summary>An answer, with the passages that it cites.</summary>
    public sealed record Answered(string Text, IReadOnlyList<Source> Sources) : RagResult;

    /// <summary>The documents do not hold the answer.</summary>
    public sealed record NotFound : RagResult;

    /// <summary>The model answered without a valid source, or did not finish. The text is withheld.</summary>
    public sealed record NotSupported : RagResult;
}

/// <summary>A cited passage. The number is the one in the text of the answer, such as [1].</summary>
public sealed record Source(int Number, Passage Passage);
