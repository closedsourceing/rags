using Microsoft.Extensions.AI;
using Rags.Local;
using Rags.Postgres;
using Rags.Vector;

namespace Rags.Tests;

/// <summary>Runs the real code with a mock model of a few words. MockModel/create.py makes it.</summary>
public sealed class LocalEmbeddingTests : IDisposable
{
    public static readonly string MockModel = Path.Combine(AppContext.BaseDirectory, "MockModel");

    private static readonly Passage Parking = new("a.md", "", 0, "Every vehicle is behind the building.");
    private static readonly Passage Food = new("b.md", "", 0, "The cafeteria opens at noon.");

    private readonly LocalEmbeddingGenerator _generator = new(MockModel);
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();

    public void Dispose()
    {
        _generator.Dispose();
        _folder.Delete(recursive: true);
    }

    [Fact(DisplayName = "AC25 The search in memory finds another word with the same meaning")]
    public async Task Meaning_in_memory()
    {
        var search = await VectorSearch.CreateAsync([Parking, Food], _generator.Settings);

        Assert.Equal([Parking], await search.SearchAsync("Where is my car?"));
        Assert.Equal([Food], await search.SearchAsync("When is lunch?"));
    }

    [PostgresFact(DisplayName = "AC25 The search in PostgreSQL finds another word with the same meaning")]
    public async Task Meaning_in_postgres()
    {
        var search = new PostgresSearch(TestDatabase.Source.Value, _generator.Settings, TestDatabase.NewCollection());
        await search.UpdateAsync([Parking, Food]);

        Assert.Equal([Parking], await search.SearchAsync("Where is my car?"));
    }

    [Fact(DisplayName = "AC26 A text gets the same embedding alone and together with others")]
    public async Task Same_text_same_embedding()
    {
        var alone = await EmbedAsync("car and lunch");
        var together = await _generator.GenerateAsync(["holiday", "car and lunch", "vehicle vehicle vehicle"]);

        Assert.Equal(alone, together[1].Vector.ToArray());
    }

    [Theory(DisplayName = "AC27 A long text is read to its end")]
    [InlineData(254)]
    [InlineData(255)]
    [InlineData(700)]
    public async Task Long_text(int words)
    {
        var vector = await EmbedAsync(string.Join(' ', Enumerable.Repeat("car", words - 1).Append("lunch")));

        // All words count the same, wherever they stand.
        Assert.True(vector[1] > 0);
        Assert.Equal(words - 1, vector[0] / vector[1], tolerance: 0.5);
    }

    [Theory(DisplayName = "AC28 A text without any word gets zeros")]
    [InlineData("")]
    [InlineData("??? --- 💡")]
    public async Task No_words(string text) => Assert.Equal(new float[4], await EmbedAsync(text));

    [Fact(DisplayName = "AC29 A missing model is an error that names the folder")]
    public void Missing_model()
    {
        File.Copy(Path.Combine(MockModel, "model.onnx"), Path.Combine(_folder.FullName, "model.onnx"));

        foreach (var folder in new[] { "no-such-model", _folder.FullName })
            Assert.Contains(folder, Assert.Throws<FileNotFoundException>(() => new LocalEmbeddingGenerator(folder)).Message);
    }

    [Theory(DisplayName = "AC29 An unusable model is an error that names the folder")]
    [InlineData("model.onnx", "not a model")]
    [InlineData("model.onnx", "")]
    [InlineData("vocab.txt", "no\nspecial\nwords\n")]
    public void Unusable_model(string file, string content)
    {
        CopyMockModel();
        File.WriteAllText(Path.Combine(_folder.FullName, file), content);

        var error = Assert.Throws<InvalidDataException>(() => new LocalEmbeddingGenerator(_folder.FullName));
        Assert.Contains(_folder.FullName, error.Message);
    }

    [Fact(DisplayName = "AC31 The id of a model changes with its files, and not with its folder")]
    public void Model_id()
    {
        CopyMockModel();
        using (var copy = new LocalEmbeddingGenerator(_folder.FullName)) Assert.Equal(_generator.ModelId, copy.ModelId);

        File.AppendAllText(Path.Combine(_folder.FullName, "vocab.txt"), "extra\n");
        using var changed = new LocalEmbeddingGenerator(_folder.FullName);
        Assert.NotEqual(_generator.ModelId, changed.ModelId);
    }

        private async Task<float[]> EmbedAsync(string text) => (await _generator.GenerateVectorAsync(text)).ToArray();

        private void CopyMockModel()
        {
            foreach (var file in new[] { "model.onnx", "vocab.txt" })
                File.Copy(Path.Combine(MockModel, file), Path.Combine(_folder.FullName, file));
        }
}
