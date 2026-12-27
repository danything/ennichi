using System.Text.Json;
using System.Text.RegularExpressions;

namespace Ennichi;

/// <summary>1 回の取得で、情報源の読み取りに渡すもの</summary>
/// <param name="Get">ページを取る (間隔と robots.txt は <see cref="Fetcher"/> が守る)</param>
/// <param name="Known">DB にある、この情報源の催し</param>
/// <param name="Save">読めた催しを DB に入れる</param>
public sealed record Collecting(Func<string, Task<string>> Get, IReadOnlyDictionary<string, Listing> Known, DateOnly Today, Action<Listing> Save);

/// <summary>取る掲載サイト。規約を確かめて docs/sources.md に書いたものだけを <see cref="Sources.All"/> に足す</summary>
/// <param name="Home">取るページの先頭。これで始まらない URL は取らない</param>
/// <param name="Official">主催者の公式のページ</param>
/// <param name="Collect">催しを読んで Save に渡し、載っていたものの Key を全部返す。読めないページがあれば例外にせず Key だけ返す</param>
public sealed record Source(string Id, string Name, string Home, bool Official, Func<Collecting, Task<IReadOnlySet<string>>> Collect);

public static class Sources
{
    /// <summary>値が食い違うときに採る順</summary>
    public static readonly Source[] All =
    [
        new("exchangemart", "エクスチェンジマート", "https://exchangemart.xsrv.jp/", true, OnePage(ExchangeMart.Page, ExchangeMart.Read)),
        new("naps", "ナップス", Naps.Home, true, Naps.CollectAsync),
        new("dupcar", "ドレスアップカーイベント.com", "https://dupcar-event.com/", false, DupCar.CollectAsync),
        new("shouei", "SHOUEI NET SHOP", "https://www.shoueinetshop.com/", false, OnePage(Shouei.Page, Shouei.Read)),
        new("yoneoyaji", "よねおやじ旧車催事暦", "https://www.midoriga-oka.com/yog/", false, YoneOyaji.CollectAsync),
        new("showono", "showono.com", "https://showono.com/", false, Showono.CollectAsync),
        new("carlife", "カーレンダー", "https://event.carlife.dev/", false, CarLife.CollectAsync),
        new("careventnavi", "カーイベントナビ", "https://careventnavi.jp/", false, CarEventNavi.CollectAsync),
        // 出店するだけの催しも載っているので、公式とは扱わない
        new("mooneyes", "MOONEYES", "https://www.mooneyes.co.jp/", false, OnePage(Mooneyes.Page, Mooneyes.Read)),
    ];

    public static Source Get(string id) => All.First(s => s.Id == id);

    static Func<Collecting, Task<IReadOnlySet<string>>> OnePage(string url, Func<string, DateOnly, IEnumerable<Listing>> read) => async c =>
    {
        var listings = read(await c.Get(url), c.Today).ToList();
        listings.ForEach(c.Save);
        return listings.Select(l => l.Key).ToHashSet();
    };

    /// <summary>これだけ先の催しは、詳細を毎日取り直す</summary>
    const int RefreshDays = 14;

    /// <summary>一覧で見つけた催しの詳細を読む。遠くて日付の変わっていないものは飛ばす</summary>
    /// <param name="rows">Key と始まりの日</param>
    internal static async Task DetailsAsync(Collecting c, IReadOnlyDictionary<string, DateOnly> rows, Func<string, string> url, Func<string, string, Listing?> read)
    {
        foreach (var (key, start) in rows)
        {
            if (c.Known.TryGetValue(key, out var known) && !known.Gone && known.Start == start && known.GenreVersion == Genre.Version && start.DayNumber - c.Today.DayNumber > RefreshDays) continue;
            try
            {
                if (read(await c.Get(url(key)), key) is { } listing) c.Save(listing);
            }
            catch (HttpRequestException ex) when (ex.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Gone)
            {
                // 一覧に残っていて詳細が無いもの。ほかの催しは続けて読む
            }
        }
    }
}

/// <summary>ドレスアップカーイベント.com。一覧から詳細のページをたどり、JSON-LD と表を読む</summary>
public static partial class DupCar
{
    const string List = "https://dupcar-event.com/event/";

    public static async Task<IReadOnlySet<string>> CollectAsync(Collecting c)
    {
        var rows = new Dictionary<string, DateOnly>();
        for (var page = 1; page <= 10; page++)
        {
            var html = await c.Get(page == 1 ? List : $"{List}page/{page}/");
            foreach (var (key, start, end) in ReadList(html))
                if (end >= c.Today) rows.TryAdd(key, start);
            if (!html.Contains($"/event/page/{page + 1}/", StringComparison.Ordinal)) break;
        }
        await Sources.DetailsAsync(c, rows, key => $"{List}{key}/", ReadEvent);
        return rows.Keys.ToHashSet();
    }

    /// <summary>一覧の表の、詳細のページの番号と日付</summary>
    public static IEnumerable<(string Key, DateOnly Start, DateOnly End)> ReadList(string html) =>
        from m in Row().Matches(Text.WithoutComments(html))
        let dates = Text.Dates(Text.Plain(m.Groups[1].Value))
        where dates.Length > 0
        select (m.Groups[2].Value, dates[0], dates[^1]);

    /// <summary>詳細のページ。JSON-LD が無ければ null</summary>
    public static Listing? ReadEvent(string html, string key)
    {
        html = Text.WithoutComments(html);
        if (JsonLd.Event(html) is not { } e) return null;
        string? Cell(Regex rule) => rule.Match(html) is { Success: true } m ? Text.Plain(m.Groups[1].Value) : null;
        var hours = Cell(HoursCell());
        var note = Cell(NoteCell());
        var status = (Status)Math.Max((int)e.Status, Math.Max((int)Text.ReadStatus($"{e.Name}\n{hours}"), (int)Text.ReadStatus(note, (e.Start, e.End))));
        return e with
        {
            Source = "dupcar",
            Key = key,
            Url = $"{List}{key}/",
            Name = Text.Name(e.Name),
            Hours = Text.Line(hours),
            Fee = Text.Fee(Cell(FeeCell())),
            Reserve = Text.Reserve($"{hours}\n{note}", e.End),
            Link = Organizer().Match(html) is { Success: true } link ? link.Groups[1].Value : null,
            Status = status,
            Genres = Genre.Of($"{e.Name}\n{Cell(GenreItem())}", note),
        };
    }

    [GeneratedRegex("""<td class="date">(.*?)</td>\s*<td>\s*<a href="https://dupcar-event\.com/event/(\d+)/""", RegexOptions.Singleline)]
    private static partial Regex Row();
    [GeneratedRegex(@"<th>\s*時間\s*</th>\s*<td>(.*?)</td>", RegexOptions.Singleline)]
    private static partial Regex HoursCell();
    [GeneratedRegex(@"<th>[^<]*(?:料|費)[^<]*</th>\s*<td>(.*?)</td>", RegexOptions.Singleline)]
    private static partial Regex FeeCell();
    [GeneratedRegex(@"備考\s*</th>\s*</tr>\s*<tr>\s*<td[^>]*>(.*?)</td>", RegexOptions.Singleline)]
    private static partial Regex NoteCell();
    [GeneratedRegex("【ジャンル】(.*?)</li>", RegexOptions.Singleline)]
    private static partial Regex GenreItem();
    [GeneratedRegex("""【主催者URL】</strong>\s*<a href="(https?://[^"\s]+)""")]
    private static partial Regex Organizer();
}

/// <summary>JSON-LD (schema.org の Event) の読み取り</summary>
public static partial class JsonLd
{
    /// <summary>ページの最初の Event。日付と名前の無いものは飛ばす</summary>
    public static Listing? Event(string html)
    {
        foreach (Match m in Script().Matches(html))
        {
            try
            {
                using var doc = JsonDocument.Parse(m.Groups[1].Value);
                if (Nodes(doc.RootElement).Select(Read).FirstOrDefault(e => e is not null) is { } found) return found;
            }
            catch (JsonException)
            {
                // 壊れた JSON-LD は無いものとして扱う
            }
        }
        return null;
    }

    static IEnumerable<JsonElement> Nodes(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Array => e.EnumerateArray().SelectMany(Nodes),
        JsonValueKind.Object when Get(e, "@graph") is { } graph => Nodes(graph),
        JsonValueKind.Object => [e],
        _ => [],
    };

    static Listing? Read(JsonElement e)
    {
        if (Str(e, "@type")?.EndsWith("Event", StringComparison.Ordinal) != true || Str(e, "name") is not { } name || Day(e, "startDate") is not { } start) return null;
        var place = Get(e, "location");
        var address = Get(place, "address");
        var geo = Get(place, "geo");
        var status = Str(e, "eventStatus") ?? "";
        var street = address is { ValueKind: JsonValueKind.String } a ? a.GetString() : Str(address, "streetAddress");
        var end = Day(e, "endDate") ?? start;
        return new Listing
        {
            Name = System.Net.WebUtility.HtmlDecode(name),
            Start = start,
            End = end < start ? start : end,
            Before = Day(e, "previousStartDate"),
            Pref = Text.Pref(Str(address, "addressRegion")) ?? Text.Pref(street),
            Venue = Text.Line(Str(place, "name")),
            Address = Text.Line(street),
            Lat = Num(geo, "latitude"),
            Lng = Num(geo, "longitude"),
            Url = "",
            // EventRescheduled は日付が新しい日に直っているので、開催とみなす
            Status = status.EndsWith("Cancelled", StringComparison.Ordinal) ? Status.Cancelled : status.EndsWith("Postponed", StringComparison.Ordinal) ? Status.Postponed : Status.Scheduled,
        };
    }

    static JsonElement? Get(JsonElement? e, string name) => e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(name, out var v) ? v : null;

    static string? Str(JsonElement? e, string name) => Get(e, name) is { ValueKind: JsonValueKind.String } v && v.GetString() is { Length: > 0 } s ? s : null;

    static double? Num(JsonElement? e, string name) =>
        Get(e, name) is { } v && double.TryParse(v.ToString(), System.Globalization.CultureInfo.InvariantCulture, out var n) && double.IsFinite(n) && n != 0 ? n : null;

    static DateOnly? Day(JsonElement? e, string name) => Str(e, name) is { } s && Text.Dates(s) is [var d, ..] ? d : null;

    [GeneratedRegex("""<script[^>]*application/ld\+json[^>]*>(.*?)</script>""", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Script();
}

/// <summary>SHOUEI NET SHOP の「イベント」。1 ページに全部載っている</summary>
public static partial class Shouei
{
    public const string Page = "https://www.shoueinetshop.com/event/";

    public static IEnumerable<Listing> Read(string html, DateOnly today)
    {
        foreach (var item in Item().Split(Text.WithoutComments(html)).Skip(1))
        {
            string Field(string name) => Regex.Match(item, $"""<p class="{name}[^"]*">(.*?)</p>""", RegexOptions.Singleline) is { Success: true } m ? Text.Plain(m.Groups[1].Value) : "";
            var title = Field("e_title");
            var name = Text.Name(title);
            if (Text.Dates(Text.Plain(item[..Math.Max(0, item.IndexOf("</p>", StringComparison.Ordinal))])) is not [var start, ..] dates || name == "") continue;
            var end = dates[^1] < start ? start : dates[^1];
            if (end < today) continue;
            var (venue, address) = Text.Place(Field("e_place"));
            var hours = Field("e_time");
            var description = Description().Match(item) is { Success: true } d ? Text.Plain(d.Groups[1].Value) : "";
            var tags = string.Join('\n', Tag().Matches(item).Select(m => Text.Plain(m.Groups[1].Value)));
            yield return new Listing
            {
                Source = "shouei",
                // 番号が無いので、日付と名前で見分ける
                Key = $"{start:yyyy-MM-dd} {Similarity.Normalize(name)}",
                Name = name,
                Start = start,
                End = end,
                Reserve = Text.Reserve($"{hours}\n{description}", end),
                Pref = Text.Pref(Field("e_area")) ?? Text.Pref(address),
                Venue = venue,
                Address = address,
                Hours = Text.Line(hours),
                Fee = Text.Fee(Field("e_cost")),
                Url = Page,
                Link = Link().Match(item) is { Success: true } link ? System.Net.WebUtility.HtmlDecode(link.Groups[1].Value) : null,
                Status = (Status)Math.Max((int)Text.ReadStatus($"{title}\n{hours}"), (int)Text.ReadStatus(description, (start, end))),
                Genres = Genre.Of($"{title}\n{tags}", description),
            };
        }
    }

    [GeneratedRegex("""<p class="e_date">""")]
    private static partial Regex Item();
    [GeneratedRegex("""<p class="e_type[^"]*">(.*?)</p>""", RegexOptions.Singleline)]
    private static partial Regex Tag();
    [GeneratedRegex("""<p class="e_link">.*?<a href="(https?://[^"\s]+)""", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Link();
    [GeneratedRegex("""<p class="e_link">.*?</div>\s*<p>(.*?)</p>""", RegexOptions.Singleline)]
    private static partial Regex Description();
}

/// <summary>エクスチェンジマートの「今後の予定」。主催者が手で書いているページ</summary>
public static partial class ExchangeMart
{
    public const string Page = "https://exchangemart.xsrv.jp/sched.html";

    public static IEnumerable<Listing> Read(string html, DateOnly today)
    {
        var lines = Line().Split(Text.WithoutComments(html)).Select(Text.Plain).Where(t => t != "").ToList();
        var listings = new List<Listing>();
        foreach (var line in lines)
        {
            if (Text.Dates(line) is not [var start, ..] || start < today) continue;
            // 日付・時刻・天気の条件を除いて残る字に、会場か、相手の催しの名前がある
            var rest = Known().Replace(line, "").Trim();
            // 会場は 2 つあり、書いてないときは分からない。ほかの催しとの共催は、県も分からない
            var venue = line.Contains("大磯", StringComparison.Ordinal) ? "大磯ロングビーチ" : line.Contains("宮ヶ瀬", StringComparison.Ordinal) || line.Contains("宮ケ瀬", StringComparison.Ordinal) ? "宮ヶ瀬 南山グラウンド" : null;
            listings.Add(new Listing
            {
                Source = "exchangemart",
                Key = $"{start:yyyy-MM-dd}",
                Name = "エクスチェンジマート",
                Start = start,
                End = start,
                Reserve = Text.Reserve(line, start),
                Pref = venue is not null || rest == "" ? "神奈川県" : null,
                Venue = venue,
                Hours = Text.Line(string.Join(' ', Hours().Matches(line).Select(m => m.Value))),
                Url = Page,
                Status = Text.ReadStatus(line),
                Genres = Genre.Of($"スワップミート\n{line}"),
            });
        }
        listings.Sort((a, b) => a.Start.CompareTo(b.Start));
        // 予定の行とは別に書かれた中止の知らせ。日付が書いてあればその回、無ければ次の回
        foreach (var sentence in lines.Where(l => Text.Dates(l).Length == 0).SelectMany(l => l.Split('\n', '。')))
        {
            var status = Text.ReadStatus(sentence);
            var i = Text.MentionsAnyDay(sentence) ? listings.FindIndex(l => Text.Mentions(sentence, l.Start)) : 0;
            if (i >= 0 && i < listings.Count && status > listings[i].Status) listings[i] = listings[i] with { Status = status };
        }
        return listings;
    }

    [GeneratedRegex(@"<li\b[^>]*>|</?(?:ul|section|p|h\d)\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Line();
    [GeneratedRegex(@"朝?\d{1,2}時\s*(?:から|[~～〜-])\s*\d{1,2}時|(?:小雨|雨天|荒天)(?:決行|中止|延期|順延)")]
    private static partial Regex Hours();
    [GeneratedRegex(@"20\d\d年\d{1,2}月\d{1,2}日|[(（][^)）]*延期[^)）]*[)）]|←[^朝\d]*|朝?\d{1,2}時\s*(?:から|[~～〜-])\s*\d{1,2}時|(?:小雨|雨天|荒天)?(?:決行|中止|延期|順延)|[<>\s]")]
    private static partial Regex Known();
}
