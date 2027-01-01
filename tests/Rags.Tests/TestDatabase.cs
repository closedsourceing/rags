using Npgsql;

namespace Rags.Tests;

/// <summary>The database that RAG_TEST_POSTGRES names. Use one that may be thrown away: the tests leave data behind.</summary>
internal static class TestDatabase
{
    private static readonly string? ConnectionString = Environment.GetEnvironmentVariable("RAG_TEST_POSTGRES");

    public static bool Exists => !string.IsNullOrWhiteSpace(ConnectionString);

    public static Lazy<NpgsqlDataSource> Source { get; } = new(() => NpgsqlDataSource.Create(ConnectionString!));

    public static string NewCollection() => $"test-{Guid.NewGuid()}";
}

/// <summary>A test that needs the database. Without one it is skipped.</summary>
internal sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (!TestDatabase.Exists) Skip = "RAG_TEST_POSTGRES is not set.";
    }
}
