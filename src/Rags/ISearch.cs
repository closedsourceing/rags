namespace Rags;

/// <summary>Finds the passages that match a question.</summary>
public interface ISearch
{
    /// <summary>Every passage that matches, best match first. Equal matches are ordered by path, then position.</summary>
    Task<IReadOnlyList<Passage>> SearchAsync(string question, CancellationToken cancellationToken = default);
}
