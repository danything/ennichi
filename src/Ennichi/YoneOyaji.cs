using System.Net;
using System.Text.RegularExpressions;

namespace Ennichi;

/// <summary>よねおやじ旧車催事暦。月ごとのページの表を、今月から読む</summary>
public static partial class YoneOyaji
{
    public static async Task<IReadOnlySet<string>> CollectAsync(Collecting c)
    {
        var seen = new HashSet<string>();
        for (var i = 0; i < 12; i++)
        {
            var month = new DateOnly(c.Today.Year, c.Today.Month, 1).AddMonths(i);
            var url = $"https://www.midoriga-oka.com/yog/ivc{month:yyMM}.htm";
            string html;
            try
            {
                html = await c.Get(url);
            }
            catch (HttpRequestException ex) when (i > 0 && ex.StatusCode == HttpStatusCode.NotFound)
            {
                // まだ作られていない月
                break;
            }
            var rows = Read(html, url, month).ToList();
            // 去年の表が残っている月がある。催しはほとんど土日なので、曜日が合わなければ飛ばす
            if (rows.Count >= 6 && rows.Count(l => l.Start.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) * 2 < rows.Count) continue;
            foreach (var l in rows.Where(l => l.End >= c.Today))
            {
                c.Save(l);
                seen.Add(l.Key);
            }
        }
        return seen;
    }

    public static IEnumerable<Listing> Read(string html, string url, DateOnly month)
    {
        foreach (Match row in Row().Matches(Text.WithoutComments(html)))
        {
            // 日付・時間・名前・市・会場。日の決まっていないものは飛ばす
            if (Cell().Matches(row.Value).Select(m => m.Groups[1].Value).ToArray() is not [var day, var hours, var title, var city, var venue]) continue;
            if (Text.Range(Text.Plain(day), month) is not var (start, end) || start >= month.AddMonths(1) || Text.Plain(title).Split('\n') is not [{ Length: > 0 } first, .. var notes]) continue;
            var name = Text.Name(Text.Narrow(first));
            var place = Text.Plain(venue);
            yield return new Listing
            {
                Source = "yoneoyaji",
                Key = $"{start:yyyy-MM-dd} {Similarity.Normalize(name)}",
                Name = name,
                Start = start,
                End = end,
                Pref = Text.Pref(Text.Plain(city)),
                Venue = Text.Line(place),
                Address = Text.Line(Text.Plain(city)),
                Hours = Text.Line(Text.Plain(hours)),
                Url = url,
                Link = Link().Match(venue) is { Success: true } link ? WebUtility.HtmlDecode(link.Groups[1].Value) : null,
                Status = Text.ReadStatus($"{first}\n{string.Join('\n', notes)}\n{place}"),
                Genres = Genre.Of(name),
            };
        }
    }

    [GeneratedRegex(@"<tr\b.*?</tr>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Row();
    [GeneratedRegex(@"<td\b[^>]*>(.*?)</td>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Cell();
    [GeneratedRegex("""href="(https?://[^"\s]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex Link();
}
