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
    /// <summary>店の売り出しと試乗、乗り物の体験、講習</summary>
    public const string Try = "試乗・体験・販売";

    public static readonly string[] All = [Swap, Flea, Show, Meeting, Track, Trade, Try];

    /// <summary>未分類の絞り込みに使う名前</summary>
    public const string None = "未分類";

    /// <summary>規則を変えたら 1 つ上げる。詳細のページを毎日は取らない情報源も、次の回に全部読み直す</summary>
    public const int Version = 1;

    /// <param name="title">名前と、掲載元の分類</param>
    /// <param name="description">説明文。会場の一角のスワップミートとフリマ、「カーミーティングです」のような言い切りだけを読む</param>
    public static string[] Of(string title, string? description = null)
    {
        title = Exclude().Replace(Text.Narrow(title), "");
        description = Exclude().Replace(Text.Narrow(description ?? ""), "");
        var all = $"{title}\n{description}";
        var found = new HashSet<string>();
        if (SwapRule().IsMatch(all)) found.Add(Swap);
        if (FleaRule().IsMatch(all)) found.Add(Flea);
        // 「新型車の展示会」「中古車フェスタ」は店の売り出しで、ショーではない
        if (ShowRule().IsMatch(Dealer().Replace(title, ""))) found.Add(Show);
        if (MeetingRule().IsMatch(title) || IsMeeting().IsMatch(description)) found.Add(Meeting);
        if (TrackRule().IsMatch(title)) found.Add(Track);
        if (TradeRule().IsMatch(title)) found.Add(Trade);
        if (TryRule().IsMatch(title)) found.Add(Try);
        // 車の種類や「大集合」「フェア」だけでは弱いので、ほかに手がかりの無いときだけ見る
        if (found.Count == 0 && OldCarRule().IsMatch(title)) found.Add(Show);
        if (found.Count == 0 && FairRule().IsMatch(title)) found.Add(Try);
        return [.. All.Where(found.Contains)];
    }

    [GeneratedRegex(@"鉄道(部品|用品|模型)|(スタンプ|フォト)ラリー|ギャラリー|(ボート|オート|ト)レース|(ラリー|レース|レーシング)(サポート)?(カー|車)")]
    private static partial Regex Exclude();
    [GeneratedRegex(@"スワップ\s*ミート|swap\s*meet|(部品|パーツ)交換|部品市|ガレージ\s*セール|garage\s*sale|パーツ(フリマ|マーケット)", RegexOptions.IgnoreCase)]
    private static partial Regex SwapRule();
    [GeneratedRegex(@"フリーマーケット|フリマ|ガレージ\s*マーケット|garage\s*market|蚤の市|のみの市|flea\s*market", RegexOptions.IgnoreCase)]
    private static partial Regex FleaRule();
    [GeneratedRegex(@"(中古車|新型|先行|無人)[^\s|｜]*|実車展示(?=[|｜])")]
    private static partial Regex Dealer();
    [GeneratedRegex(@"(カー|モーター|サイクル|バイク|オート|車)\s*シ(ョー|ョウ)|(car|motor|motorcycle)\s*show|オートサロン|オートメッセ|オートリミックス|auto\s*showcase|博覧[会會]|展示|フェスティバル|フェスタ|コンクール|festival|car\s*fes|キャンピングカー.{0,10}(ショー|フェア)|(?<!中古)(車|くるま|クルマ)の?(祭|まつり)|(車|くるま|クルマ)博|走行披露|custom\s*show|street\s*car\s*nationals|truck\s*masters", RegexOptions.IgnoreCase)]
    private static partial Regex ShowRule();
    [GeneratedRegex(@"ミーティング|オフ会|(?<!シーズン)オフ(?=[\s\d&!(]|in|$)|(?<!kick[\s-]?|[a-z%])off(?![a-z-])|ツーリング|集い|集う|集ま(る|り|ろう|っちゃえ)|交流会|(?<!体験|商談|試乗|練習)の会(?![場員])|チャリティ撮影会|(ダム|舞子)サンデー|クルージング|(?<!サーキット[・\s]*)クルーズ(?!船)|cars?\s*&\s*coffee|\bcrui?s(e|ing)\b|meeting|touring|gathering|(?<!swap\s*)\bmeet(?![a-z])", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex MeetingRule();
    [GeneratedRegex("(カー|車の|旧車)ミーティング(です|を(開催|開く))")]
    private static partial Regex IsMeeting();
    [GeneratedRegex(@"走行(会|練習)|フリー走行|(走行|ドリフト|スライド|基礎)練習会?|ダートラ|サーキット(走行|[・\s]*クルーズ|\s*day)|レース|耐久|スプリント|タイムアタック|ドリフト|ジムカーナ|ラリー|初走り|広場レッスン|driving\s*school|super\s*lap|\battack\b|\brace\b|\bdrift\b", RegexOptions.IgnoreCase)]
    private static partial Regex TrackRule();
    [GeneratedRegex(@"業界向け|ビジネスデイ|見本市|トレードショー|物流展|(部品|ビジネス)商談会|\bB\s*to\s*B\b", RegexOptions.IgnoreCase)]
    private static partial Regex TradeRule();
    [GeneratedRegex(@"試乗|乗り比べ|乗りくらべ|(乗車|運転|登坂|キット|装着|整備士|走行)体験|体験(会|イベント)|講習|初売り|(中古車|ジャンボ)(まつり|フェア|市)|(中古車|新型|先行|無人)[^\s|｜]*(展示|フェア|フェスタ|即決|バザール)|実車展示[|｜]|商談会|内覧会|(?i:sidewalk\s*sale)")]
    private static partial Regex TryRule();
    [GeneratedRegex("旧車|(クラシック|オールド|レトロ|ヒストリック|ビンテージ|ヴィンテージ|カスタム)カー|旧型車|名車|大集合|祭典|デコトラ|アートトラック|痛車|ドレスアップ|ショーイベント")]
    private static partial Regex OldCarRule();
    [GeneratedRegex("フェア(?!レディ|ウェイ)")]
    private static partial Regex FairRule();
}
