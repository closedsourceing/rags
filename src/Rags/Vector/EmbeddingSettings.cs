using Microsoft.Extensions.AI;

namespace Rags.Vector;

/// <summary>An embedding generator, and the minimum similarity (0 to 1) that fits it.</summary>
public sealed record EmbeddingSettings(IEmbeddingGenerator<string, Embedding<float>> Generator, double MinSimilarity)
{
    public double MinSimilarity { get; } = MinSimilarity is >= 0 and <= 1
        ? MinSimilarity
        : throw new ArgumentOutOfRangeException(nameof(MinSimilarity), MinSimilarity, "Must be between 0 and 1.");
}
