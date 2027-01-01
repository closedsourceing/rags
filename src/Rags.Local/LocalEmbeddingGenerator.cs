using System.Security.Cryptography;
using Microsoft.Extensions.AI;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Microsoft.ML.Tokenizers;
using Rags.Vector;

namespace Rags.Local;

/// <summary>
/// Embeddings from a model that runs in this process, such as all-MiniLM-L6-v2. They compare
/// meaning: "car" is near "vehicle". The folder holds model.onnx and vocab.txt.
/// </summary>
public sealed class LocalEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    private const int MaxPieces = 254; // the model reads 256, and two of them mark the start and the end

    private readonly InferenceSession _model;
    private readonly BertTokenizer _tokenizer;
    private readonly int _dimensions;

    public LocalEmbeddingGenerator(string folder)
    {
        var (model, vocabulary) = (Path.Combine(folder, "model.onnx"), Path.Combine(folder, "vocab.txt"));
        if (!File.Exists(model) || !File.Exists(vocabulary))
            throw new FileNotFoundException($"The folder '{folder}' does not hold model.onnx and vocab.txt.");

        try
        {
            _tokenizer = BertTokenizer.Create(vocabulary);
            _model = new InferenceSession(model);
            _dimensions = Read([]).Dimensions[2]; // also shows that the model runs
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _model?.Dispose();
            throw new InvalidDataException($"The folder '{folder}' does not hold a usable model: {e.Message}", e);
        }
        ModelId = Fingerprint(model, vocabulary);
    }

    /// <summary>Changes when the files of the model change. Vectors of different models cannot be compared.</summary>
    public string ModelId { get; }

    /// <summary>This model with a minimum similarity that fits all-MiniLM-L6-v2. Chosen by hand.</summary>
    public EmbeddingSettings Settings => new(this, MinSimilarity: 0.25);

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values, EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var embeddings = new GeneratedEmbeddings<Embedding<float>>();
        foreach (var value in values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            embeddings.Add(new Embedding<float>(Embed(value)));
        }
        return Task.FromResult(embeddings);
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() => _model.Dispose();

        /// <summary>The average over all word pieces. A long text is read in parts, so that nothing is ignored.</summary>
        private float[] Embed(string text)
        {
            var average = new float[_dimensions];
            if (!text.Any(char.IsLetterOrDigit)) return average;

            var parts = _tokenizer.EncodeToIds(text, addSpecialTokens: false).Chunk(MaxPieces).Select(Read).ToList();
            var pieces = parts.Sum(part => part.Dimensions[1]);
            foreach (var part in parts)
                for (var piece = 0; piece < part.Dimensions[1]; piece++)
                    for (var i = 0; i < _dimensions; i++)
                        average[i] += part[0, piece, i] / pieces;
            return average;
        }

        /// <summary>What the model knows about each word piece: one row of numbers for each.</summary>
        private DenseTensor<float> Read(int[] pieces)
        {
            long[] ids = [_tokenizer.ClassificationTokenId, .. pieces, _tokenizer.SeparatorTokenId];
            using var output = _model.Run(
            [
                Input("input_ids", ids),
                Input("attention_mask", Enumerable.Repeat(1L, ids.Length).ToArray()),
                Input("token_type_ids", new long[ids.Length]),
            ]);
            return output[0].AsTensor<float>().ToDenseTensor();
        }

        private static NamedOnnxValue Input(string name, long[] values) =>
            NamedOnnxValue.CreateFromTensor(name, new DenseTensor<long>(values, [1, values.Length]));

        private static string Fingerprint(params string[] files)
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (var file in files)
            {
                using var stream = File.OpenRead(file);
                hash.AppendData(SHA256.HashData(stream));
            }
            return Convert.ToHexStringLower(hash.GetHashAndReset())[..12];
        }
}
