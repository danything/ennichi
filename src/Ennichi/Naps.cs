using System.Text.RegularExpressions;

namespace Ennichi;

/// <summary>ナップス (バイク用品店) の店舗イベント。売り出しと特典が多いので、「ミーティングイベント」の分類だけを読む</summary>
public static partial class Naps
{
    public const string Home = "https://shops.naps-jp.com/";
    const string List = $"{Home}sale_cat/meeting/";

    public static async Task<IReadOnlySet<string>> CollectAsync(Collecting c)
    {
        var rows = new Dictionary<string, (DateOnly Start, DateOnly End)>();
        for (var page = 1; page <= 5; page++)
        {
            var html = await c.Get(page == 1 ? List : $"{List}page/{page}/");
            var coming = ReadList(html).Where(r => r.End >= c.Today).ToList();
            foreach (var (key, start, end) in coming) rows.TryAdd(key, (start, end));
            // 載せた日の新しい順に並び、終わったものも残る
            if (coming.Count == 0 || !html.Contains($"/sale_cat/meeting/page/{page + 1}/", StringComparison.Ordinal)) break;
        }
        await Sources.DetailsAsync(c, rows.ToDictionary(r => r.Key, r => r.Value.Start), Url, (html, key) => ReadEvent(html, key, rows[key].Start, rows[key].End));
        return rows.Keys.ToHashSet();
    }

    static string Url(string key) => $"{Home}events/{key}/";

    public static IEnumerable<(string Key, DateOnly Start, DateOnly End)> ReadList(string html) =>
        from item in Item().Split(Text.WithoutComments(html)).Skip(1)
        let link = Link().Match(item)
        let dates = Text.Dates(Days().Match(item).Groups[1].Value)
        where link.Success && dates.Length > 0
        select (link.Groups[1].Value, dates[0], dates[^1] < dates[0] ? dates[0] : dates[^1]);

    /// <summary>詳細のページ。本文の日付には年の無いものがあるので、一覧の日付を使う</summary>
    public static Listing? ReadEvent(string html, string key, DateOnly start, DateOnly end)
    {
        html = Text.WithoutComments(html);
        var title = Text.Plain(Title().Match(html).Groups[1].Value);
        var name = Text.Name(InShop().Replace(Notice().Replace(title, ""), ""));
        if (name == "") return null;
        var body = Text.Plain(Body().Match(html).Groups[1].Value);
        // 「【開催場所】」の次の行から、次の見出しまで
        string Section(string heading) => Regex.Match(body, $"【{heading}】([^【]*)") is { Success: true } m ? m.Groups[1].Value.Trim() : "";
        var place = Section("開催場所");
        var shops = Span().Matches(Shops().Match(html).Groups[1].Value).Select(m => Text.Plain(m.Groups[1].Value)).ToList();
        var (venue, address) = place != "" && !place.Contains("ナップス", StringComparison.Ordinal) ? Text.Place(place)
            : shops is [var shop] ? (shop, Address().Match(html) is { Success: true } a ? Text.Line(Text.Plain(a.Groups[1].Value)) : null)
            : (null, null);
        return new Listing
        {
            Source = "naps",
            Key = key,
            Name = name,
            Start = start,
            End = end,
            Reserve = Text.Reserve(body, end),
            Pref = Text.Pref(address),
            Venue = venue,
            Address = address,
            Hours = Hours().Match(Section("開催日時")) is { Success: true } hours ? hours.Value : null,
            Url = Url(key),
            Status = (Status)Math.Max((int)Text.ReadStatus(title), (int)Text.ReadStatus(body, (start, end))),
            Genres = Genre.Of($"{name}\nミーティングイベント", body),
        };
    }

    [GeneratedRegex("""<div class="salebox_top""")]
    private static partial Regex Item();
    [GeneratedRegex("""<div class="title"><a href="https://shops\.naps-jp\.com/events/(\d+)/">""")]
    private static partial Regex Link();
    [GeneratedRegex(@"開催日：</dt>\s*<dd>(.*?)</dd>", RegexOptions.Singleline)]
    private static partial Regex Days();
    [GeneratedRegex("""<h1 class="title"[^>]*>(.*?)</h1>""", RegexOptions.Singleline)]
    private static partial Regex Title();
    // 「【1/11(月・祝)開催決定！】」「【ナップス松山店】」
    [GeneratedRegex("【[^】]*(?:開催|終了|店)[^】]*】")]
    private static partial Regex Notice();
    [GeneratedRegex(@"\s*\bin\s*ナップス.*$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex InShop();
    // 本文の後ろには、店の案内とほかの催しが続く
    [GeneratedRegex("""<div class="post-content">(.*?)<div class="btn""", RegexOptions.Singleline)]
    private static partial Regex Body();
    [GeneratedRegex("""<div class="shop_sale">(.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex Shops();
    [GeneratedRegex("<span>(.*?)</span>", RegexOptions.Singleline)]
    private static partial Regex Span();
    [GeneratedRegex(@"住所：</strong>\s*(?:〒[\d-]+\s*)?(.*?)</li>", RegexOptions.Singleline)]
    private static partial Regex Address();
    [GeneratedRegex(@"\d{1,2}[:：]\d\d\s*[~～〜-]\s*\d{1,2}[:：]\d\d")]
    private static partial Regex Hours();
}
