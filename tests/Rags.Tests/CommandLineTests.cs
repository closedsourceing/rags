using System.Diagnostics;

namespace Rags.Tests;

/// <summary>Runs the real program in its own process, with a mock of the Anthropic API.</summary>
public sealed class CommandLineTests : IDisposable
{
    private const string Question = "Can I return a lamp within 30 days?";
    private const string UnusablePostgres = "Host=127.0.0.1;Port=1;Username=rags;Password=secret-word";

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();
    private readonly Dictionary<string, string> _settings = new() { ["RAG_MODEL"] = "mock-model" };

    public CommandLineTests() =>
        File.WriteAllText(Path.Combine(_folder.FullName, "returns.md"), "# Returns\nCustomers can return a lamp within 30 days.");

    public void Dispose() => _folder.Delete(recursive: true);

    [Theory(DisplayName = "AC7 AC18 It prints the answer and its sources")]
    [InlineData]
    [InlineData("keyword")]
    [InlineData("vector")]
    [InlineData("hybrid")]
    public async Task Prints_the_answer(params string[] kind)
    {
        using var api = new MockAnthropicApi("Yes, within 30 days [1].");

        var run = await RunAsync(api, [_folder.FullName, Question, .. kind]);

        Assert.Equal(new Run(0, "Yes, within 30 days [1].\n\n[1] returns.md, \"Returns\"\n", ""), run);
        var request = Assert.Single(api.Requests);
        Assert.Equal("mock-model", request.GetProperty("model").GetString());
        Assert.Contains(Question, request.GetProperty("messages").ToString());
        Assert.False(request.TryGetProperty("tools", out _));
    }

    [PostgresFact(DisplayName = "AC24 The kind postgres prints the answer and its sources")]
    public async Task Answers_from_postgres()
    {
        using var api = new MockAnthropicApi("Yes [1].");
        _settings["RAG_POSTGRES"] = Environment.GetEnvironmentVariable("RAG_TEST_POSTGRES")!;

        var run = await RunAsync(api, _folder.FullName, Question, "postgres");

        Assert.Equal(new Run(0, "Yes [1].\n\n[1] returns.md, \"Returns\"\n", ""), run);
    }

    [Fact(DisplayName = "AC5 AC18 Nothing found: it says so, and does not call the API")]
    public async Task Nothing_found()
    {
        using var api = new MockAnthropicApi("Made up [1].");

        var run = await RunAsync(api, _folder.FullName, "quixotic jazz");

        Assert.Equal(new Run(1, "Not found: the documents do not hold the answer.\n", ""), run);
        Assert.Empty(api.Requests);
    }

    [Fact(DisplayName = "AC8 AC18 An answer without a source is withheld")]
    public async Task Answer_without_source()
    {
        using var api = new MockAnthropicApi("Trust me.");

        var run = await RunAsync(api, _folder.FullName, Question);

        Assert.Equal(new Run(1, "Not supported: the model gave no complete answer with a valid source.\n", ""), run);
    }

    [Fact(DisplayName = "AC18 An error of the API becomes a message")]
    public async Task Api_error()
    {
        using var api = new MockAnthropicApi("") { Fails = true };

        AssertStopped(await RunAsync(api, _folder.FullName, Question), "no such model");
    }

    [Theory(DisplayName = "AC9 AC18 Wrong arguments stop it with a message")]
    [InlineData("Usage:", "only-a-folder")]
    [InlineData("no RAG called 'graph'", "{folder}", "lamp", "graph")]
    [InlineData("no-such-folder", "no-such-folder", "lamp")]
    [InlineData("question is empty", "{folder}", " ")]
    public async Task Wrong_arguments(string message, params string[] arguments)
    {
        using var api = new MockAnthropicApi("Made up [1].");

        var run = await RunAsync(api, arguments.Select(a => a.Replace("{folder}", _folder.FullName)).ToArray());

        AssertStopped(run, message);
        Assert.Empty(api.Requests);
    }

    [Fact(DisplayName = "AC18 Without RAG_MODEL it stops with a message")]
    public async Task No_model()
    {
        using var api = new MockAnthropicApi("Made up [1].");
        _settings.Remove("RAG_MODEL");

        AssertStopped(await RunAsync(api, _folder.FullName, Question), "RAG_MODEL");
    }

    [Theory(DisplayName = "AC24 Without a usable database it stops with a message, and without the password")]
    [InlineData("", "RAG_POSTGRES")]
    [InlineData("postgres://rags:secret-word@127.0.0.1/rags", "RAG_POSTGRES")]
    [InlineData(UnusablePostgres, "Failed to connect")]
    public async Task No_usable_database(string connectionString, string message)
    {
        using var api = new MockAnthropicApi("Made up [1].");
        _settings["RAG_POSTGRES"] = connectionString;

        var run = await RunAsync(api, _folder.FullName, Question, "postgres");

        AssertStopped(run, message);
        Assert.DoesNotContain("secret-word", run.Errors);
    }

    [Theory(DisplayName = "AC30 With a local model it finds another word with the same meaning")]
    [InlineData("vector")]
    [InlineData("hybrid")]
    public async Task Local_model(string kind)
    {
        using var api = new MockAnthropicApi("Behind the building [1].");
        AddParkingPage();

        var before = await RunAsync(api, _folder.FullName, "car", kind);
        _settings["RAG_EMBEDDING_MODEL"] = LocalEmbeddingTests.MockModel;
        var after = await RunAsync(api, _folder.FullName, "car", kind);

        Assert.Equal(1, before.ExitCode);
        Assert.Equal(new Run(0, "Behind the building [1].\n\n[1] parking.md, \"Parking\"\n", ""), after);
    }

    [PostgresFact(DisplayName = "AC30 AC31 PostgreSQL keeps the embeddings of each model apart")]
    public async Task Local_model_in_postgres()
    {
        using var api = new MockAnthropicApi("Behind the building [1].");
        AddParkingPage();
        _settings["RAG_POSTGRES"] = Environment.GetEnvironmentVariable("RAG_TEST_POSTGRES")!;

        foreach (var (model, exitCode) in new[] { ("", 1), (LocalEmbeddingTests.MockModel, 0), ("", 1) })
        {
            _settings["RAG_EMBEDDING_MODEL"] = model;
            var run = await RunAsync(api, _folder.FullName, "car", "postgres");
            Assert.Equal((exitCode, ""), (run.ExitCode, run.Errors));
        }
    }

    [Fact(DisplayName = "AC30 An unusable model stops it with a message, unless the search needs none")]
    public async Task Unusable_model()
    {
        using var api = new MockAnthropicApi("Yes [1].");
        _settings["RAG_EMBEDDING_MODEL"] = _folder.FullName;

        AssertStopped(await RunAsync(api, _folder.FullName, Question, "vector"), _folder.FullName);
        Assert.Equal(0, (await RunAsync(api, _folder.FullName, Question, "keyword")).ExitCode);
    }

        private void AddParkingPage() =>
            File.WriteAllText(Path.Combine(_folder.FullName, "parking.md"), "# Parking\nEvery vehicle is behind the building.");

        private static void AssertStopped(Run run, string message)
        {
            Assert.Equal(2, run.ExitCode);
            Assert.Empty(run.Output);
            Assert.Contains(message, run.Errors);
            Assert.DoesNotContain("Unhandled exception", run.Errors);
        }

        private async Task<Run> RunAsync(MockAnthropicApi api, params string[] arguments)
        {
            var start = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, "Rags.Cli.dll"), .. arguments])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var name in start.Environment.Keys.Where(IsSetting).ToList()) start.Environment.Remove(name);
            start.Environment["ANTHROPIC_BASE_URL"] = api.Url;
            start.Environment["ANTHROPIC_API_KEY"] = "not-a-real-key";
            start.Environment["NO_PROXY"] = start.Environment["no_proxy"] = "127.0.0.1";
            foreach (var (name, value) in _settings) start.Environment[name] = value;

            using var process = Process.Start(start)!;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errors = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            return new Run(process.ExitCode, await output, await errors);
        }

        // The settings of the machine must not reach the program: a test never calls the real API.
        private static bool IsSetting(string name) => name.StartsWith("ANTHROPIC_") || name.StartsWith("RAG_");

    private sealed record Run(int ExitCode, string Output, string Errors);
}
