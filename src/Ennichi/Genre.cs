using System.Text.RegularExpressions;

namespace Ennichi;

/// <summary>ジャンルの規則 (docs/design.md の「ジャンル付け」)</summary>
public static partial class Genre
{
    public const string Swap = "スワップミート";
    public const string Flea = "フリマ";
    public const string Show = "展示・ショー";
    public const string Meeting = "ミーティング";
    public const string Track = "走行会";
    public const string Trade = "法人";
    /// <summary>どれでもないもの。手でだけ付ける</summary>
    public const string Other = "その他";

    public static readonly string[] All = [Swap, Flea, Show, Meeting, Track, Trade, Other];

    /// <summary>未分類の絞り込みに使う名前</summary>
    public const string None = "未分類";

    /// <param name="title">名前と、掲載元の分類</param>
    /// <param name="description">説明文。会場の一角のスワップミートとフリマを見つけるためだけに読む</param>
    public static string[] Of(string title, string? description = null)
    {
        title = Exclude().Replace(Text.Narrow(title), "");
        var all = $"{title}\n{Exclude().Replace(Text.Narrow(description ?? ""), "")}";
        return [.. Rules().Where(r => r.Rule.IsMatch(r.Genre is Swap or Flea ? all : title)).Select(r => r.Genre)];
    }

    static IEnumerable<(string Genre, Regex Rule)> Rules() =>
        [(Swap, SwapRule()), (Flea, FleaRule()), (Show, ShowRule()), (Meeting, MeetingRule()), (Track, TrackRule()), (Trade, TradeRule())];

    [GeneratedRegex("鉄道(部品|用品|模型)|スタンプラリー|ギャラリー")]
    private static partial Regex Exclude();
    [GeneratedRegex(@"スワップ\s*ミート|swap\s*meet|(部品|パーツ)交換|ガレージ\s*セール|garage\s*sale|パーツ(フリマ|マーケット)", RegexOptions.IgnoreCase)]
    private static partial Regex SwapRule();
    [GeneratedRegex(@"フリーマーケット|フリマ|ガレージ\s*マーケット|garage\s*market|蚤の市|のみの市|flea\s*market", RegexOptions.IgnoreCase)]
    private static partial Regex FleaRule();
    [GeneratedRegex(@"(カー|モーター|サイクル|バイク|オート)\s*ショー|(car|motor|motorcycle)\s*show|オートサロン|博覧会|展示|フェスティバル|フェスタ|コンクール|festival", RegexOptions.IgnoreCase)]
    private static partial Regex ShowRule();
    [GeneratedRegex(@"ミーティング|オフ会|ツーリング|集い|meeting|touring|(?<!swap\s*)\bmeet\b", RegexOptions.IgnoreCase)]
    private static partial Regex MeetingRule();
    [GeneratedRegex(@"走行会|サーキット|(?<!ト)レース|ドリフト|ジムカーナ|ラリー|\brace\b|\bdrift\b", RegexOptions.IgnoreCase)]
    private static partial Regex TrackRule();
    [GeneratedRegex(@"商談会|業界向け|ビジネスデイ|見本市|トレードショー|\bB\s*to\s*B\b", RegexOptions.IgnoreCase)]
    private static partial Regex TradeRule();
}
