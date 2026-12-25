using System.Net;
using System.Text.RegularExpressions;

namespace Ennichi;

/// <summary>showono.com の「〇年〇月のカーイベント開催情報」。月に 1 本の記事を、「カーイベント」のタグの一覧から見つける</summary>
public static partial class Showono
{
    public const string Tag = "https://showono.com/tag/%e3%82%ab%e3%83%bc%e3%82%a4%e3%83%99%e3%83%b3%e3%83%88/";

    public static async Task<IReadOnlySet<string>> CollectAsync(Collecting c)
    {
        var seen = new HashSet<string>();
        foreach (var url in Articles(await c.Get(Tag), c.Today))
            foreach (var l in Read(await c.Get(url), url).Where(l => l.End >= c.Today))
            {
                c.Save(l);
                seen.Add(l.Key);
            }
        return seen;
    }

    /// <summary>今月から後の記事</summary>
    public static string[] Articles(string html, DateOnly today) =>
        [.. Article().Matches(html).Where(m => string.CompareOrdinal($"{m.Groups[1].Value}-{m.Groups[2].Value.PadLeft(2, '0')}", $"{today:yyyy-MM}") >= 0).Select(m => m.Value).Distinct()];

    public static IEnumerable<Listing> Read(string html, string url)
    {
        var category = "";
        // 説明文と、それが最初に出た催し
        var intros = new Dictionary<string, string>();
        foreach (Match m in Block().Matches(Text.WithoutComments(html)))
        {
            var heading = Text.Plain(m.Groups[2].Value);
            // 1 つの欄が何段落かに分かれていることがある
            var lines = m.Groups[3].Value.Replace("</p>", "<br>", StringComparison.OrdinalIgnoreCase);
            if (m.Groups[1].Value == "2") category = heading;
            // 本文の日付は年が古いままのことがあるので、見出しの日付を採る
            if (Heading().Match(heading) is not { Success: true } h || Text.Range(h.Groups[2].Value, default) is not var (start, end)) continue;
            string? Field(string label) => Regex.Match(lines, $"<strong>[^<]*{label}[^<]*</strong>[：:]?(.*?)(?=<strong>|$)", RegexOptions.Singleline) is { Success: true } f ? f.Groups[1].Value : null;
            var name = Text.Name(h.Groups[1].Value);
            var hours = Day().Replace(Text.Plain(Field("開催日時") ?? ""), "");
            var (venue, address) = Text.Place(Text.Plain(Field("開催場所") ?? "").Split('\n')[0]);
            var text = Text.Plain(lines);
            // 前の催しの説明文が、書き換えられずに残っていることがある。ジャンルには使わない
            var intro = text.Split("開催日時")[0];
            var copied = intro.Trim() != "" && !intros.TryAdd(intro, name) && intros[intro] != name;
            yield return new Listing
            {
                Source = "showono",
                Key = $"{start:yyyy-MM-dd} {Similarity.Normalize(name)}",
                Name = name,
                Start = start,
                End = end,
                Reserve = Text.Reserve(hours, end),
                Pref = Text.Pref(address),
                Venue = venue,
                Address = address,
                Hours = Text.Line(hours),
                Fee = Text.Fee(Text.Plain(Field("(?:料|費)") ?? "")),
                Url = url,
                Link = Link().Match(Field("オフィシャル") ?? "") is { Success: true } link ? WebUtility.HtmlDecode(link.Groups[1].Value) : null,
                Status = (Status)Math.Max((int)Text.ReadStatus($"{heading}\n{hours}"), (int)Text.ReadStatus(text, (start, end))),
                Genres = Genre.Of($"{name}\n{category}", copied ? text[intro.Length..] : text),
            };
        }
    }

    [GeneratedRegex(@"https://showono\.com/carevent(20\d\d)-(\d{1,2})/")]
    private static partial Regex Article();
    [GeneratedRegex(@"<h([2-4])\b[^>]*>(.*?)</h\1>(.*?)(?=<h[2-4]\b|<div id='jp-relatedposts'|$)", RegexOptions.Singleline)]
    private static partial Regex Block();
    [GeneratedRegex(@"^(.+?)\s*[（(](20\d\d年.*)$")]
    private static partial Regex Heading();
    // 時間だけを残す
    [GeneratedRegex(@"(?:20\d\d年)?\d{1,2}月\d{1,2}日(?:[（(].[)）])?\s*[～〜]?\s*|(?<=[～〜]\s*)\d{1,2}日(?:[（(].[)）])?\s*")]
    private static partial Regex Day();
    [GeneratedRegex("""href="(https?://[^"\s]+)""")]
    private static partial Regex Link();
}
