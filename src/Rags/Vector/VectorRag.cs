using Microsoft.Extensions.AI;

namespace Rags.Vector;

/// <summary>Ranks by the similarity of embeddings. What "similar" means depends on the generator.</summary>
public sealed class VectorRag : SearchRag
{
    private readonly IReadOnlyList<(Passage Passage, ReadOnlyMemory<float> Vector)> _index;
    private readonly EmbeddingSettings _embeddings;

    private VectorRag(
        IReadOnlyList<(Passage, ReadOnlyMemory<float>)> index, EmbeddingSettings embeddings, IChatClient chat) : base(chat)
    {
        _index = index;
        _embeddings = embeddings;
    }

    public static async Task<VectorRag> CreateAsync(
        IReadOnlyList<Passage> passages,
        EmbeddingSettings embeddings,
        IChatClient chat,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(embeddings.MinSimilarity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(embeddings.MinSimilarity, 1);

        var index = new List<(Passage, ReadOnlyMemory<float>)>();
        if (passages.Count > 0)
        {
            var vectors = await embeddings.Generator.GenerateAsync(
                passages.Select(p => p.SearchText), cancellationToken: cancellationToken);
            index.AddRange(passages.Zip(vectors, (p, v) => (p, v.Vector)));
        }
        return new VectorRag(index, embeddings, chat);
    }

    protected internal override async Task<IReadOnlyList<Passage>> RankAsync(
        string question, CancellationToken cancellationToken)
    {
        if (_index.Count == 0) return [];
        var wanted = (await _embeddings.Generator.GenerateAsync([question], cancellationToken: cancellationToken))[0].Vector;
        return Order(_index
            .Select(e => (e.Passage, Score: Similarity(wanted.Span, e.Vector.Span)))
            .Where(e => e.Score >= _embeddings.MinSimilarity));
    }

        private static double Similarity(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
        {
            if (a.Length != b.Length) throw new ArgumentException("The embeddings have different lengths.");
            double dot = 0, lengthA = 0, lengthB = 0;
            for (var i = 0; i < a.Length; i++)
            {
                dot += (double)a[i] * b[i];
                lengthA += (double)a[i] * a[i];
                lengthB += (double)b[i] * b[i];
            }
            return lengthA == 0 || lengthB == 0 ? 0 : dot / Math.Sqrt(lengthA * lengthB);
        }
}
