using Microsoft.Extensions.AI;

namespace Rags.Vector;

/// <summary>
/// Embeddings from groups of three letters, made locally. They find other forms of a word
/// and small typing mistakes. They know nothing about meaning: "car" is not near "vehicle".
/// </summary>
public sealed class TrigramEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    /// <summary>These embeddings with a minimum similarity that fits them. Chosen by hand, not measured.</summary>
    public static EmbeddingSettings Settings => new(new TrigramEmbeddingGenerator(), MinSimilarity: 0.15);

    private const int Dimensions = 2048;

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values, EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(values.Select(v => new Embedding<float>(Embed(v)))));

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }

        private static float[] Embed(string text)
        {
            var vector = new float[Dimensions];
            // Each word once: otherwise long texts are mostly "the" and "is".
            foreach (var word in Words.Of(text).Distinct())
            {
                var padded = $" {word} ";
                for (var i = 0; i + 3 <= padded.Length; i++)
                {
                    // The sign makes trigrams that share a place cancel out instead of adding up.
                    var hash = Hash(padded.AsSpan(i, 3));
                    vector[hash % Dimensions] += hash >> 31 == 0 ? 1 : -1;
                }
            }
            return vector;
        }

        // FNV-1a. string.GetHashCode gives other values in each process.
        private static uint Hash(ReadOnlySpan<char> text)
        {
            var hash = 2166136261u;
            foreach (var c in text) hash = unchecked((hash ^ c) * 16777619u);
            return hash;
        }
}
