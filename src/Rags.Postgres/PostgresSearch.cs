using System.Globalization;
using Microsoft.Extensions.AI;
using Npgsql;
using Rags.Vector;

namespace Rags.Postgres;

/// <summary>
/// Keeps passages and their embeddings in PostgreSQL with pgvector, and ranks by similarity.
/// A collection belongs to one embedding generator: vectors of different ones cannot be compared.
/// </summary>
public sealed class PostgresSearch(NpgsqlDataSource database, EmbeddingSettings embeddings, string collection) : ISearch
{
    // The lock makes updates wait for each other until the transaction ends. The number is arbitrary.
    private const string Prepare = """
        select pg_advisory_xact_lock(7246001);
        create extension if not exists vector;
        create table if not exists rag_passages (
            collection text not null,
            path text not null,
            position int not null,
            heading text not null,
            text text not null,
            embedding vector not null,
            primary key (collection, path, position));
        """;

    private const string SelectAll = """
        select path, heading, position, text from rag_passages where collection = @collection
        """;

    private const string Delete = """
        delete from rag_passages
        where collection = @collection and (path, position) in (select * from unnest(@paths, @positions))
        """;

    private const string Insert = """
        insert into rag_passages (collection, path, position, heading, text, embedding)
        select @collection, path, position, heading, text, embedding::vector
        from unnest(@paths, @positions, @headings, @texts, @embeddings) as p(path, position, heading, text, embedding)
        """;

    // A distance of 1 means nothing in common. Without any words the distance is NaN, and never below 1.
    private const string SelectNearest = """
        select path, heading, position, text
        from (select *, embedding <=> @question::vector as distance from rag_passages where collection = @collection) p
        where distance <= @maxDistance and distance < 1
        order by distance, path collate "C", position
        """;

    /// <summary>Makes the collection equal to these passages. Embeds only what is new or changed.</summary>
    public async Task UpdateAsync(IReadOnlyList<Passage> passages, CancellationToken cancellationToken = default)
    {
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var prepare = new NpgsqlCommand(Prepare, connection))
            await prepare.ExecuteNonQueryAsync(cancellationToken);

        await using var selectAll = Command(SelectAll, connection);
        var stored = await ReadAsync(selectAll, cancellationToken);

        await DeleteAsync(stored.Except(passages).ToList(), connection, cancellationToken);
        await InsertAsync(passages.Except(stored).ToList(), connection, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Passage>> SearchAsync(string question, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(question);

        var wanted = await embeddings.Generator.GenerateVectorAsync(question, cancellationToken: cancellationToken);
        await using var connection = await database.OpenConnectionAsync(cancellationToken);
        await using var selectNearest = Command(SelectNearest, connection);
        selectNearest.Parameters.AddWithValue("question", ToText(wanted));
        selectNearest.Parameters.AddWithValue("maxDistance", 1 - embeddings.MinSimilarity);
        return await ReadAsync(selectNearest, cancellationToken);
    }

        private async Task DeleteAsync(
            List<Passage> gone, NpgsqlConnection connection, CancellationToken cancellationToken)
        {
            if (gone.Count == 0) return;

            await using var delete = Command(Delete, connection);
            AddKeys(delete, gone);
            await delete.ExecuteNonQueryAsync(cancellationToken);
        }

        private async Task InsertAsync(
            List<Passage> added, NpgsqlConnection connection, CancellationToken cancellationToken)
        {
            if (added.Count == 0) return;

            var vectors = await embeddings.Generator.GenerateAsync(
                added.Select(p => p.SearchText), cancellationToken: cancellationToken);

            await using var insert = Command(Insert, connection);
            AddKeys(insert, added);
            insert.Parameters.AddWithValue("headings", added.Select(p => p.Heading).ToArray());
            insert.Parameters.AddWithValue("texts", added.Select(p => p.Text).ToArray());
            insert.Parameters.AddWithValue("embeddings", vectors.Select(v => ToText(v.Vector)).ToArray());
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        private NpgsqlCommand Command(string sql, NpgsqlConnection connection)
        {
            var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddWithValue("collection", collection);
            return command;
        }

        private static void AddKeys(NpgsqlCommand command, List<Passage> passages)
        {
            command.Parameters.AddWithValue("paths", passages.Select(p => p.Path).ToArray());
            command.Parameters.AddWithValue("positions", passages.Select(p => p.Position).ToArray());
        }

        private static async Task<List<Passage>> ReadAsync(NpgsqlCommand command, CancellationToken cancellationToken)
        {
            var passages = new List<Passage>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                passages.Add(new Passage(reader.GetString(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3)));
            return passages;
        }

        /// <summary>The way pgvector reads a vector, such as [0.5,1].</summary>
        private static string ToText(ReadOnlyMemory<float> vector) =>
            $"[{string.Join(',', vector.ToArray().Select(v => v.ToString("R", CultureInfo.InvariantCulture)))}]";
}
