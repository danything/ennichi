using System.Net;
using System.Text.RegularExpressions;

namespace Ennichi;

/// <summary>HTML と日本語の文から事実を読む小さな関数</summary>
public static partial class Text
{
    /// <summary>コメントを除く。古い注意書きがコメントで残っているページがある</summary>
    public static string WithoutComments(string html) => Comment().Replace(html, "");

    /// <summary>HTML を字だけにする。改行は &lt;br&gt; の所だけに残す</summary>
    public static string Plain(string html)
    {
        var s = Space().Replace(Code().Replace(WithoutComments(html), " "), " ");
        s = WebUtility.HtmlDecode(Tag().Replace(Br().Replace(s, "\n"), ""));
        return string.Join('\n', s.Replace("\u200b", "", StringComparison.Ordinal)
            .Split('\n').Select(l => Space().Replace(l, " ").Trim()).Where(l => l != ""));
    }

    /// <summary>1 行にして、長すぎるものは切る。空なら null</summary>
    public static string? Line(string? s, int max = 200)
    {
        s = s is null ? "" : Space().Replace(s, " ").Trim();
        return s == "" ? null : s.Length <= max ? s : s[..max] + "…";
    }

    /// <summary>全角の英数字と記号を半角にする</summary>
    public static string Narrow(string s) => string.Create(s.Length, s, (to, from) =>
    {
        for (var i = 0; i < to.Length; i++)
            to[i] = from[i] switch { >= '！' and <= '～' => (char)(from[i] - 0xFEE0), '　' => ' ', var c => c };
    });

    /// <summary>「2026年12月27日」「2026/12/27」の日付を、出てくる順に返す</summary>
    public static DateOnly[] Dates(string s) =>
        [.. FullDate().Matches(Narrow(s)).Select(m => Date(Int(m, 1), Int(m, 2), Int(m, 3))).OfType<DateOnly>()];

    /// <summary>
    /// 先頭の日付か期間。「2027年1月15日(金)～17日(日)」「12月20日〜12月26日」「2026.12.31–2027.1.1」。
    /// 年が無ければ、終わりが <paramref name="near"/> 以降になるいちばん近い年にする
    /// </summary>
    public static (DateOnly Start, DateOnly End)? Range(string s, DateOnly near)
    {
        if (Period().Match(Narrow(s)) is not { Success: true } m) return null;
        int Or(int group, int other) => m.Groups[group].Success ? Int(m, group) : other;
        (DateOnly, DateOnly)? In(int year)
        {
            if (Date(year, Int(m, 2), Int(m, 3)) is not { } start) return null;
            if (!m.Groups[6].Success) return (start, start);
            var month = Or(5, start.Month);
            return Date(Or(4, month < start.Month ? year + 1 : year), month, Int(m, 6)) is { } end && end >= start ? (start, end) : (start, start);
        }
        return m.Groups[1].Success ? In(Int(m, 1)) : In(near.Year) is { } r && r.Item2 >= near ? r : In(near.Year + 1);
    }

    /// <summary>「雨天延期1/23，1/24」「延期日7月26日」「予備日 10/4」の日付。年は <paramref name="start"/> から決める</summary>
    public static DateOnly[] Reserve(string s, DateOnly start) =>
        [.. ReserveDates().Matches(Narrow(s)).SelectMany(m => MonthDay().Matches(m.Groups[1].Value))
            .Select(m => Date(start.Year, Int(m, 1), Int(m, 2)) is { } d && d < start ? Date(start.Year + 1, Int(m, 1), Int(m, 2)) : Date(start.Year, Int(m, 1), Int(m, 2)))
            // 遠い日付は、予備日ではなく別の話
            .OfType<DateOnly>().Where(d => d > start && d.DayNumber - start.DayNumber <= 90).Distinct()];

    /// <summary>文に「7月19日」「7/19」があるか</summary>
    public static bool Mentions(string s, DateOnly day) =>
        MonthDay().Matches(Narrow(s)).Any(m => Int(m, 1) == day.Month && Int(m, 2) == day.Day);

    public static bool MentionsAnyDay(string s) => MonthDay().IsMatch(Narrow(s));

    /// <summary>
    /// 中止・延期の文を読む。「雨天中止」のような開催の条件は数えない。
    /// 決まった言い方 (中止となりました) 以外も中止とみなす。長い説明文では、過去の話や注意書きが混ざるので、
    /// 催しの日 (<paramref name="days"/>) を渡して、決まった言い方だけを読み、ほかの日の回の話を除く
    /// </summary>
    public static Status ReadStatus(string? s, (DateOnly Start, DateOnly End)? days = null)
    {
        var found = Status.Scheduled;
        s = string.Join('。', (s ?? "").Split('。', '\n').Where(l => days is not { } on || !MentionsAnyDay(PutOff().Replace(Narrow(l), ""))
            || Enumerable.Range(0, on.End.DayNumber - on.Start.DayNumber + 1).Any(i => Mentions(l, on.Start.AddDays(i)))));
        foreach (var sentence in Sentence().Split(NotEvent().Replace(s, "")))
        {
            if (Stop().Match(sentence) is not { Success: true } stop) continue;
            if (Doubt().IsMatch(sentence)) continue;
            // 「雨天中止となります」は条件、「雨天のため中止します」は知らせ
            var actual = Decided().IsMatch(sentence)
                || ((days is null || Will().IsMatch(sentence)) && (Because().IsMatch(sentence) || !Weather().IsMatch(sentence)));
            if (!actual) continue;
            if (stop.Value == "中止") return Status.Cancelled;
            found = Status.Postponed;
        }
        return found;
    }

    /// <summary>催しの名前。中止の知らせと、同時開催の別の催しを除く</summary>
    public static string Name(string title)
    {
        title = StopNotice().Replace(title, "");
        var also = AlsoHeld().Match(title);
        return Line(also is { Success: true, Index: > 0 } ? title[..also.Index] : title) ?? "";
    }

    /// <summary>金額の書いてある文だけを残す</summary>
    public static string? Fee(string? s) =>
        Line(string.Join('、', FeeEnd().Split(s ?? "").Select(l => l.Trim()).Where(l => l.Contains('円') || l.Contains("無料", StringComparison.Ordinal))));

    public static readonly string[] Prefs = ("北海道 青森県 岩手県 宮城県 秋田県 山形県 福島県 茨城県 栃木県 群馬県 埼玉県 千葉県 東京都 神奈川県 新潟県 富山県 石川県 福井県 山梨県 長野県 " +
        "岐阜県 静岡県 愛知県 三重県 滋賀県 京都府 大阪府 兵庫県 奈良県 和歌山県 鳥取県 島根県 岡山県 広島県 山口県 徳島県 香川県 愛媛県 高知県 福岡県 佐賀県 長崎県 熊本県 大分県 宮崎県 鹿児島県 沖縄県").Split(' ');

    /// <summary>都道府県の並び (北から)。無いものは最後</summary>
    public static int PrefOrder(string? pref) => Array.IndexOf(Prefs, pref) is var i and >= 0 ? i : Prefs.Length;

    /// <summary>文の先頭の都道府県。政令指定都市と県庁の市は、県が書いてなくても分かる</summary>
    public static string? Pref(string? s) => s is null ? null
        : Prefs.FirstOrDefault(p => s.StartsWith(p, StringComparison.Ordinal))
        ?? Cities.FirstOrDefault(c => s.StartsWith(c.City, StringComparison.Ordinal)).Pref
        ?? Prefs.FirstOrDefault(p => s.StartsWith($"{p[..^1]}市", StringComparison.Ordinal));

    /// <summary>県と名前の違う政令指定都市</summary>
    static readonly (string City, string Pref)[] Cities =
    [
        ("札幌市", "北海道"), ("仙台市", "宮城県"), ("さいたま市", "埼玉県"), ("横浜市", "神奈川県"), ("川崎市", "神奈川県"), ("相模原市", "神奈川県"),
        ("浜松市", "静岡県"), ("名古屋市", "愛知県"), ("堺市", "大阪府"), ("神戸市", "兵庫県"), ("北九州市", "福岡県"),
    ];

    /// <summary>住所の市区町村 (郡があれば郡)。無ければ null</summary>
    public static string? City(string? address) => address is not null && CityName().Match(address) is { Success: true } m ? m.Groups[1].Value : null;

    /// <summary>「会場（埼玉県…）」を会場と住所に分ける</summary>
    public static (string? Venue, string? Address) Place(string s)
    {
        if (Pref(s) is not null) return (null, s);
        var m = InParens().Match(s);
        return m.Success && Pref(m.Groups[2].Value) is not null ? (Line(m.Groups[1].Value), m.Groups[2].Value) : (Line(s), null);
    }

    static int Int(Match m, int group) => int.Parse(m.Groups[group].ValueSpan, System.Globalization.CultureInfo.InvariantCulture);

    static DateOnly? Date(int y, int m, int d) => m is >= 1 and <= 12 && d >= 1 && d <= DateTime.DaysInMonth(y, m) ? new(y, m, d) : null;

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comment();
    [GeneratedRegex(@"<(script|style)\b.*?</\1>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Code();
    [GeneratedRegex(@"<br\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Br();
    // 「<朝6時」のような字の < はタグではない
    [GeneratedRegex("</?[a-zA-Z][^>]*>")]
    private static partial Regex Tag();
    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    [GeneratedRegex(@"(20\d\d)\s*[年/.-]\s*(\d{1,2})\s*[月/.-]\s*(\d{1,2})(?!\d)")]
    private static partial Regex FullDate();
    // 「3日～ 10時」の 10 は日ではない
    [GeneratedRegex(@"^\s*(?:(20\d\d)\s*[年/.]\s*)?(\d{1,2})\s*[月/.]\s*(\d{1,2})(?!\d)日?\s*(?:\([^)]*\))?(?:\s*[~〜–-]\s*(?:(20\d\d)\s*[年/.]\s*)?(?:(\d{1,2})\s*[月/.]\s*)?(\d{1,2})(?![\d:時]))?")]
    private static partial Regex Period();
    [GeneratedRegex("^(?:北海道|東京都|(?:京都|大阪)府|.{2,3}県)?・?(.+?[市区町村郡])")]
    private static partial Regex CityName();
    [GeneratedRegex(@"(?<!\d)(\d{1,2})(?:月|/)(\d{1,2})(?!\d)")]
    private static partial Regex MonthDay();
    [GeneratedRegex(@"(?:延期|順延|予備日)([^)。\n]{0,40})")]
    private static partial Regex ReserveDates();

    [GeneratedRegex(@"[。\n()（）≪≫《》【】\[\]!！]")]
    private static partial Regex Sentence();
    [GeneratedRegex("中止|延期(?!日)")]
    private static partial Regex Stop();
    // 催しそのものではないものの中止
    [GeneratedRegex("(出店|販売|受付|募集|入場|展示|走行)(を|は|の)?中止")]
    private static partial Regex NotEvent();
    [GeneratedRegex("(中止|延期)(が|と|に|を|いた)?(なりました|なっ|決ま|決定|しました|のお知らせ)")]
    private static partial Regex Decided();
    [GeneratedRegex("(中止|延期)(と|に)?(いた)?(します|なります)")]
    private static partial Regex Will();
    [GeneratedRegex("場合|時は|時に|際は|判断|有無|可能性|こと(が|も)|かどうか|なら|なし|ありません|せず|前回|昨年|去年|以前|(中止|延期)[にと]なった[0-9０-９前先]")]
    private static partial Regex Doubt();
    // 「2月7日(日)に延期」。延期した先は、催しの日と違ってよい
    [GeneratedRegex(@"\d+[月/]\d+日?(\(.\))?(?=[にへ]延期)")]
    private static partial Regex PutOff();
    [GeneratedRegex("雨|荒天|悪天|天候|台風|強風|雪|雷|気象|警報")]
    private static partial Regex Weather();
    [GeneratedRegex("(ため|により|につき).*(中止|延期)")]
    private static partial Regex Because();

    [GeneratedRegex(@"[≪《【\[(（][^≫》】\])）]*(中止|延期)[^≫》】\])）]*[≫》】\])）]")]
    private static partial Regex StopNotice();
    [GeneratedRegex("[≪《【]?同時開催")]
    private static partial Regex AlsoHeld();
    [GeneratedRegex(@"[。\n]")]
    private static partial Regex FeeEnd();
    [GeneratedRegex(@"^(.*?)\s*[（(]([^（(]*)[）)]$")]
    private static partial Regex InParens();
}
