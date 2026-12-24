using System.Text.Json.Serialization;

namespace Ennichi;

public enum Status { Scheduled, Postponed, Cancelled }

/// <summary>1 つの掲載サイトに載っている催し 1 件。持つのは事実と元のページの URL だけで、説明文と画像は持たない</summary>
public sealed record Listing
{
    /// <summary>DB の番号。保存するまで 0</summary>
    [JsonIgnore] public long Id { get; init; }
    [JsonIgnore] public string Source { get; init; } = "";
    /// <summary>情報源の中で 1 件を指す文字列</summary>
    [JsonIgnore] public string Key { get; init; } = "";
    /// <summary>掲載サイトから消えた</summary>
    [JsonIgnore] public bool Gone { get; init; }
    /// <summary>中身が最後に変わった時刻</summary>
    [JsonIgnore] public DateTimeOffset ChangedAt { get; init; }

    public required string Name { get; init; }
    public required DateOnly Start { get; init; }
    public required DateOnly End { get; init; }
    /// <summary>予備日 (延期になったときの日)</summary>
    public DateOnly[] Reserve { get; init; } = [];
    /// <summary>延期する前の日</summary>
    public DateOnly? Before { get; init; }
    public string? Pref { get; init; }
    public string? Venue { get; init; }
    public string? Address { get; init; }
    public double? Lat { get; init; }
    public double? Lng { get; init; }
    public string? Hours { get; init; }
    public string? Fee { get; init; }
    /// <summary>掲載サイトのページ</summary>
    public required string Url { get; init; }
    /// <summary>主催者のページ</summary>
    public string? Link { get; init; }
    public Status Status { get; init; }
    /// <summary>規則で決めたジャンル</summary>
    public string[] Genres { get; init; } = [];
    /// <summary>ジャンルを決めたときの <see cref="Genre.Version"/></summary>
    public int GenreVersion { get; init; }
}

/// <summary>情報源ごとの取得の結果</summary>
public sealed record SourceState
{
    public DateTimeOffset? TriedAt { get; init; }
    public DateTimeOffset? OkAt { get; init; }
    /// <summary>最後に取れた件数</summary>
    public int Count { get; init; }
    /// <summary>いつもの件数 (ゆっくり追う平均)</summary>
    public double Usual { get; init; }
    /// <summary>続けて失敗した日数</summary>
    public int Failures { get; init; }
    /// <summary>403・429 が続いた日数</summary>
    public int Refused { get; init; }
    public string? Error { get; init; }

    /// <summary>まだ一度も取れていないときの、今の状態。取れたか失敗したなら null</summary>
    public string? FirstRun(DateTimeOffset now) =>
        OkAt is not null || Failures > 0 ? null : TriedAt is { } t && now - t > TimeSpan.FromHours(2) ? "途中で停止" : "取得中";

    /// <summary>403・429 が 3 日続いたら、人が再開するまで取らない</summary>
    [JsonIgnore] public bool Stopped => Refused >= 3;
}

[JsonSerializable(typeof(Listing))]
[JsonSerializable(typeof(SourceState))]
[JsonSerializable(typeof(string[]))]
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
internal sealed partial class StoreJson : JsonSerializerContext;
