using System.Text.RegularExpressions;

namespace Ennichi;

/// <summary>MOONEYES の年間の予定。自社の催しと、出店するほかの催しが、日付・名前・場所・問い合わせ先の行の順に並ぶ</summary>
public static partial class Mooneyes
{
    public const string Page = "https://www.mooneyes.co.jp/events-reports/";

    public static IEnumerable<Listing> Read(string html, DateOnly today)
    {
        html = Official().Replace(Block().Replace(Text.WithoutComments(html), "<br>"), "$1");
        var lines = Text.Plain(html).Split('\n');
        var starts = Enumerable.Range(0, lines.Length).Where(i => Date().IsMatch(Text.Narrow(lines[i]))).ToList();
        foreach (var (from, to) in starts.Zip([.. starts.Skip(1), lines.Length]))
        {
            // 最後の催しの後ろには、ページの残りが続く
            var contact = Array.FindIndex(lines, from, to - from, l => l.StartsWith("お問", StringComparison.Ordinal));
            var item = lines[from..(contact < 0 ? to : contact)];
            // 国内の催しは、場所の行の終わりに (横浜) や (静岡) がある。それで県の決まらないものは国外とみなして除く
            var at = Array.FindIndex(item, Math.Min(2, item.Length), l => Pref(l) is not null || l.Contains("未定", StringComparison.Ordinal));
            if (at < 0) continue;
            // 名前は 2 行のこともある。中止の知らせの行は入れない
            var title = string.Join(' ', item[1..at].Where((l, i) => i == 0 || Text.ReadStatus(l) == Status.Scheduled));
            var name = Text.Name(Planned().Replace(title, ""));
            // 「3日(日) & 4日(月)」「20日(土)、21日(日)」は、最初の日から最後の日まで
            if (name == "" || NotEvent().IsMatch(title) || Text.Range(Days().Replace(Text.Narrow(item[0]), "$1~$2"), today) is not var (start, end) || end < today) continue;
            var pref = Pref(item[at]);
            yield return new Listing
            {
                Source = "mooneyes",
                // 番号が無いので、日付と名前で見分ける
                Key = $"{start:yyyy-MM-dd} {Similarity.Normalize(name)}",
                Name = name,
                Start = start,
                End = end,
                Pref = pref,
                Venue = pref is null ? null : Text.Line(Area().Replace(item[at], "")),
                Url = Page,
                Link = contact >= 0 && Url().Match(lines[contact]) is { Success: true } link ? link.Value : null,
                Status = Text.ReadStatus(string.Join('\n', item)),
                Genres = Genre.Of(name),
            };
        }
    }

    /// <summary>「本牧山頂公園 (横浜)」の県。かっこの中は県か大きな市の名前</summary>
    static string? Pref(string place) => Area().Match(place) is { Success: true } m ? Text.Pref($"{m.Groups[1].Value}市") : null;

    [GeneratedRegex(@"<(?:hr|/?div)\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex Block();
    [GeneratedRegex("""<a\s[^>]*href="(https?://[^"\s]+)"[^>]*>\s*Official Website""", RegexOptions.IgnoreCase)]
    private static partial Regex Official();
    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex Url();
    [GeneratedRegex(@"^20\d\d年\d{1,2}月\d{1,2}日")]
    private static partial Regex Date();
    [GeneratedRegex(@"^(\S+?日).*[&、,~〜-]\s*((?:(?:20\d\d年)?\d{1,2}月)?\d{1,2}日)")]
    private static partial Regex Days();
    [GeneratedRegex(@"\s*[(（]([^()（）]+)[)）]$")]
    private static partial Regex Area();
    [GeneratedRegex(@"\s*[(（]開催予定[)）]")]
    private static partial Regex Planned();
    // 店の休みと福袋
    [GeneratedRegex("休業|休み|福袋")]
    private static partial Regex NotEvent();
}
