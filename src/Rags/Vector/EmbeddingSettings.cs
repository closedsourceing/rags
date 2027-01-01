using Microsoft.Extensions.AI;

namespace Rags.Vector;

/// <summary>An embedding generator, and the minimum similarity (0 to 1) that fits it.</summary>
public sealed record EmbeddingSettings(IEmbeddingGenerator<string, Embedding<float>> Generator, double MinSimilarity);
