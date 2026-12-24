using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Ennichi;

/// <summary>購読 URL</summary>
/// <param name="Token">URL に入れる、推測できない文字列</param>
/// <param name="Query"><see cref="Filter.Query"/></param>
public sealed record Feed(long Id, string Token, string Query);

/// <summary>SQLite の DB。催しの事実は 1 列の JSON に入れ、絞り込みは読んでから行う (数百件なので足りる)</summary>
public sealed class Store
{
    /// <summary>i 番目 (0 から) がスキーマのバージョン i + 1。変えるときは末尾に足す</summary>
    static readonly string[] Migrations =
    [
        """
        CREATE TABLE listing (
          id INTEGER PRIMARY KEY AUTOINCREMENT,
          source TEXT NOT NULL,
          key TEXT NOT NULL,
          end TEXT NOT NULL,
          gone INTEGER NOT NULL DEFAULT 0,
          changedAt TEXT NOT NULL,
          facts TEXT NOT NULL,
          genres TEXT,
          UNIQUE (source, key)
        );
        CREATE TABLE decision (a INTEGER NOT NULL, b INTEGER NOT NULL, same INTEGER NOT NULL, PRIMARY KEY (a, b));
        CREATE TABLE source (id TEXT PRIMARY KEY, state TEXT NOT NULL);
        """,
        "CREATE TABLE feed (id INTEGER PRIMARY KEY, token TEXT NOT NULL UNIQUE, query TEXT NOT NULL);",
    ];

    readonly string connection;
    readonly TimeProvider time;

    public Store(string path, TimeProvider time)
    {
        this.time = time;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        connection = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
        Execute("PRAGMA journal_mode = WAL");
        var version = Query("PRAGMA user_version", r => r.GetInt32(0))[0];
        for (; version < Migrations.Length; version++)
            Execute($"BEGIN IMMEDIATE; {Migrations[version]} PRAGMA user_version = {version + 1}; COMMIT;");
    }

    int Execute(string sql, params (string Name, object? Value)[] args)
    {
        using var c = new SqliteConnection(connection);
        using var cmd = Command(c, sql, args);
        return cmd.ExecuteNonQuery();
    }

    List<T> Query<T>(string sql, Func<SqliteDataReader, T> read, params (string Name, object? Value)[] args)
    {
        using var c = new SqliteConnection(connection);
        using var cmd = Command(c, sql, args);
        using var r = cmd.ExecuteReader();
        var rows = new List<T>();
        while (r.Read()) rows.Add(read(r));
        return rows;
    }

    static SqliteCommand Command(SqliteConnection c, string sql, (string Name, object? Value)[] args)
    {
        c.Open();
        var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args) cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    static string Day(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary><paramref name="since"/> より後に終わる掲載</summary>
    public List<Listing> Listings(DateOnly since) =>
        Query("SELECT id, source, key, gone, changedAt, facts, genres FROM listing WHERE end >= @since ORDER BY id", r =>
            JsonSerializer.Deserialize(r.GetString(5), StoreJson.Default.Listing)! with
            {
                Id = r.GetInt64(0),
                Source = r.GetString(1),
                Key = r.GetString(2),
                Gone = r.GetBoolean(3),
                ChangedAt = DateTimeOffset.Parse(r.GetString(4), CultureInfo.InvariantCulture),
                Manual = r.IsDBNull(6) ? null : JsonSerializer.Deserialize(r.GetString(6), StoreJson.Default.StringArray),
            }, ("@since", Day(since)));

    /// <summary>掲載を入れるか、新しい中身にする。手で付けたジャンルは残す</summary>
    public void Save(Listing l) => Execute("""
        INSERT INTO listing (source, key, end, changedAt, facts) VALUES (@source, @key, @end, @now, @facts)
        ON CONFLICT (source, key) DO UPDATE SET end = @end, gone = 0, facts = @facts, changedAt = iif(facts = @facts AND gone = 0, changedAt, @now)
        """, ("@source", l.Source), ("@key", l.Key), ("@end", Day(l.End)), ("@now", Now), ("@facts", JsonSerializer.Serialize(l, StoreJson.Default.Listing)));

    /// <summary>掲載サイトから消えたものに印を付ける。終わった催しはそのまま</summary>
    public void MarkGone(string source, IReadOnlySet<string> seen, DateOnly today) => Execute("""
        UPDATE listing SET gone = 1, changedAt = @now
        WHERE source = @source AND gone = 0 AND end >= @today AND key NOT IN (SELECT value FROM json_each(@seen))
        """, ("@now", Now), ("@source", source), ("@today", Day(today)), ("@seen", JsonSerializer.Serialize([.. seen], StoreJson.Default.StringArray)));

    string Now => time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture);

    public List<Decision> Decisions() => Query("SELECT a, b, same FROM decision", r => new Decision(r.GetInt64(0), r.GetInt64(1), r.GetBoolean(2)));

    public void Decide(long a, long b, bool same) => Execute("INSERT INTO decision (a, b, same) VALUES (@a, @b, @same) ON CONFLICT (a, b) DO UPDATE SET same = @same",
        ("@a", Math.Min(a, b)), ("@b", Math.Max(a, b)), ("@same", same));

    public void SetGenres(long id, string[]? genres) => Execute("UPDATE listing SET genres = @genres, changedAt = @now WHERE id = @id",
        ("@id", id), ("@now", Now), ("@genres", genres is null ? null : JsonSerializer.Serialize(genres, StoreJson.Default.StringArray)));

    public List<Feed> Feeds() => Query("SELECT id, token, query FROM feed ORDER BY id", r => new Feed(r.GetInt64(0), r.GetString(1), r.GetString(2)));

    public void AddFeed(string token, string query) => Execute("INSERT INTO feed (token, query) VALUES (@token, @query)", ("@token", token), ("@query", query));

    public void RenewFeed(long id, string token) => Execute("UPDATE feed SET token = @token WHERE id = @id", ("@id", id), ("@token", token));

    public void DeleteFeed(long id) => Execute("DELETE FROM feed WHERE id = @id", ("@id", id));

    public SourceState State(string source) =>
        Query("SELECT state FROM source WHERE id = @id", r => JsonSerializer.Deserialize(r.GetString(0), StoreJson.Default.SourceState)!, ("@id", source)).SingleOrDefault() ?? new();

    public void SetState(string source, SourceState state) => Execute("INSERT INTO source (id, state) VALUES (@id, @state) ON CONFLICT (id) DO UPDATE SET state = @state",
        ("@id", source), ("@state", JsonSerializer.Serialize(state, StoreJson.Default.SourceState)));
}
