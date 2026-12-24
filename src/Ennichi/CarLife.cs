using System.Net;
using System.Text.RegularExpressions;

namespace Ennichi;

/// <summary>カーレンダー (event.carlife.dev)。一覧から詳細のページをたどる</summary>
public static partial class CarLife
{
    const string Home = "https://event.carlife.dev/";

    public static async Task<IReadOnlySet<string>> CollectAsync(Collecting c)
    {
        var rows = new Dictionary<string, DateOnly>();
        for (var page = 1; page <= 30; page++)
        {
            var html = await c.Get(page == 1 ? Home : $"{Home}?page={page}");
            foreach (var (key, start) in ReadList(html, c.Today)) rows.TryAdd(key, start);
            if (!html.Contains($"href=\"/?page={page + 1}\"", StringComparison.Ordinal)) break;
        }
        await Sources.DetailsAsync(c, rows, Url, ReadEvent);
        return rows.Keys.ToHashSet();
    }

    static string Url(string key) => $"{Home}events/{key}";

    public static IEnumerable<(string Key, DateOnly Start)> ReadList(string html, DateOnly today) =>
        from m in Card().Matches(html)
        let days = Text.Range(Days(m.Groups[2].Value), today)
        where days is not null && days.Value.End >= today
        select (m.Groups[1].Value, days.Value.Start);

    /// <summary>「2027.1.1–1.3」。曜日は捨てる</summary>
    static string Days(string html) => string.Join('–', Date().Matches(html).Select(m => m.Groups[1].Value));

    public static Listing? ReadEvent(string html, string key)
    {
        string? Find(Regex rule) => rule.Match(html) is { Success: true } m ? m.Groups[1].Value : null;
        string? Cell(string name) => Regex.Match(html, $"<tr><th>{name}</th><td[^>]*>(.*?)(?:<a |</td>)", RegexOptions.Singleline) is { Success: true } m ? Text.Line(Text.Plain(m.Groups[1].Value)) : null;
        var title = Text.Plain(Find(Title()) ?? "");
        var when = Find(When()) ?? "";
        // 詳細の日付には年がある
        if (title == "" || Text.Range(Days(when), default) is not var (start, end)) return null;
        var labels = Text.Plain((Find(Labels()) ?? "").Replace("</", "\n</", StringComparison.Ordinal)).Split('\n', ' ');
        var note = $"{Text.Plain(when)}\n{Cell("時間")}";
        var about = Text.Plain($"{Find(Lead())}<br>{Find(Content())}");
        var address = Cell("住所");
        return new Listing
        {
            Source = "carlife",
            Key = key,
            Name = Text.Name(title),
            Start = start,
            End = end,
            Reserve = Text.Reserve(note, end),
            Pref = labels.FirstOrDefault(Text.Prefs.Contains) ?? Text.Pref(address),
            Venue = Cell("会場"),
            Address = address is null ? null : PostCode().Replace(address, ""),
            Hours = Cell("時間"),
            Fee = Text.Fee(Text.Plain((Find(Fees()) ?? "").Replace("</th>", " ", StringComparison.Ordinal).Replace("</tr>", "<br>", StringComparison.Ordinal))),
            Url = Url(key),
            Link = Find(Official()) is { } link ? WebUtility.HtmlDecode(link) : null,
            // 「延期」の札は、日付が新しい日に直っているので数えない
            Status = labels.Contains("中止") ? Status.Cancelled : (Status)Math.Max((int)Text.ReadStatus($"{title}\n{note}"), (int)Text.ReadStatus(about, (start, end))),
            Genres = Genre.Of($"{title}\n{string.Join('\n', labels)}", about),
        };
    }

    [GeneratedRegex("""<a class="card v2"[^>]* href="/events/(\d+)">.*?<div class="c2-date">(.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex Card();
    [GeneratedRegex("""<span class="dn">([\d.]+)</span>""")]
    private static partial Regex Date();
    [GeneratedRegex("<h1>(.*?)</h1>", RegexOptions.Singleline)]
    private static partial Regex Title();
    [GeneratedRegex("""<section class="datetime d-dates">(.*?)</section>""", RegexOptions.Singleline)]
    private static partial Regex When();
    [GeneratedRegex("""<div class="labels">(.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex Labels();
    [GeneratedRegex("""<div class="lead">(.*?)</div>""", RegexOptions.Singleline)]
    private static partial Regex Lead();
    [GeneratedRegex("""<section id="content">(.*?)</section>""", RegexOptions.Singleline)]
    private static partial Regex Content();
    [GeneratedRegex("""<table class="fees">(.*?)</table>""", RegexOptions.Singleline)]
    private static partial Regex Fees();
    [GeneratedRegex("""<span class="ok">公式サイト</span><a href="(https?://[^"\s]+)""")]
    private static partial Regex Official();
    [GeneratedRegex(@"^〒[\d-]+\s*")]
    private static partial Regex PostCode();
}
