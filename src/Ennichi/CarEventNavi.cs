using System.Net;
using System.Text.RegularExpressions;

namespace Ennichi;

/// <summary>カーイベントナビの一覧。1 ページに 30 件で 20 ページほど。記事は 600 本ほどあって相手の負担になるので開かない</summary>
public static partial class CarEventNavi
{
    const string List = "https://careventnavi.jp/event-list/";

    /// <summary>これより長いものは、催しではなく常設に近い展示とみなす</summary>
    const int MaxDays = 31;

    public static async Task<IReadOnlySet<string>> CollectAsync(Collecting c)
    {
        var seen = new HashSet<string>();
        for (var page = 1; page <= 40; page++)
        {
            var html = await c.Get(page == 1 ? List : $"{List}?cen_batch={page}");
            foreach (var l in Read(html, c.Today).Where(l => l.End >= c.Today))
            {
                c.Save(l);
                seen.Add(l.Key);
            }
            if (!html.Contains($"cen_batch={page + 1}#", StringComparison.Ordinal)) break;
        }
        return seen;
    }

    public static IEnumerable<Listing> Read(string html, DateOnly today)
    {
        foreach (Match m in Card().Matches(html))
        {
            string Field(string name) => Regex.Match(m.Groups[2].Value, $"{name}\">(.*?)</", RegexOptions.Singleline) is { Success: true } f ? Text.Plain(f.Groups[1].Value) : "";
            var key = m.Groups[1].Value;
            // 日付に年が無いものは、URL の末尾の日付から決める
            var near = SlugDate().Match(key) is { Success: true } s && Text.Dates($"{s.Groups[1].Value}/{s.Groups[2].Value}/{s.Groups[3].Value}") is [var d] ? d : today;
            // 「名前｜12月27日 会場などの説明」
            var title = Field("card-title");
            var name = Text.Name(title.Split('｜')[0]);
            if (Text.Range(Field("label--date"), near) is not var (start, end) || name == "" || end.DayNumber - start.DayNumber >= MaxDays || NotCars().IsMatch(title)) continue;
            // 「📍 大阪府・大阪市」
            var place = Field("card-location").Split(' ')[^1].Split('・');
            var pref = Text.Pref(place[0]) ?? Text.Pref(Field("label--pref"));
            // 県の無いものは、題名に「都内近郊」「全国」などとある
            var area = pref is null && Area().Match(title) is { Success: true } w ? w.Value : null;
            yield return new Listing
            {
                Source = "careventnavi",
                Key = key,
                Name = name,
                Start = start,
                End = end,
                Pref = pref ?? (area is not null && area != "全国" ? "東京都" : null),
                Venue = area,
                Address = place.Length > 1 ? Text.Line(string.Concat(place)) : null,
                Url = $"https://careventnavi.jp/{key}/",
                Status = Text.ReadStatus(title),
                Genres = Genre.Of(title),
            };
        }
    }

    [GeneratedRegex("""<a class="cen-event-card-link" href="https://careventnavi\.jp/([^"/]+)/">(.*?)</article>""", RegexOptions.Singleline)]
    private static partial Regex Card();
    [GeneratedRegex(@"-(20\d\d)(\d\d)(\d\d)$")]
    private static partial Regex SlugDate();
    [GeneratedRegex("(?:東京|都内)近郊|都内|全国")]
    private static partial Regex Area();
    // 消防と警察の催し。1 月は出初式が 200 件ほど載る
    [GeneratedRegex("消防|出初|警察|110番")]
    private static partial Regex NotCars();
}
