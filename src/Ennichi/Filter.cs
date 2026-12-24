using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;

namespace Ennichi;

/// <summary>一覧と購読の絞り込み。URL のクエリ (period・pref・genre) と同じ中身を持つ</summary>
public sealed record Filter(string Period, string[] Prefs, string[] Genres)
{
    /// <summary>県の分からない催し</summary>
    public const string NoPref = "県不明";

    public static readonly (string Key, string Label)[] Periods = [("weekend", "今週末"), ("next", "来週末"), ("month", "1 か月"), ("all", "すべて")];

    public static Filter From(string? query)
    {
        var q = QueryHelpers.ParseQuery(query);
        string[] Values(string name, Func<string, bool> known) => [.. q.GetValueOrDefault(name).OfType<string>().Where(known).Distinct()];
        return new(Values("period", v => Periods.Any(p => p.Key == v)) is [var p, ..] ? p : "month",
            Values("pref", v => v == NoPref || Text.Prefs.Contains(v)), Values("genre", v => v == Genre.None || Genre.All.Contains(v)));
    }

    /// <summary>購読に使う、期間を除いたクエリ</summary>
    public string Query => QueryHelpers.AddQueryString("", Prefs.Select(p => KeyValuePair.Create("pref", (StringValues)p)).Concat(Genres.Select(g => KeyValuePair.Create("genre", (StringValues)g)))).TrimStart('?');

    public string Url => $"/?period={Period}{(Query == "" ? "" : $"&{Query}")}";

    public Filter TogglePref(string pref) => this with { Prefs = Toggle(Prefs, pref) };
    public Filter ToggleGenre(string genre) => this with { Genres = Toggle(Genres, genre) };

    static string[] Toggle(string[] all, string one) => all.Contains(one) ? [.. all.Where(v => v != one)] : [.. all, one];

    public string Label => string.Join('、', new[] { string.Join('・', Prefs), string.Join('・', Genres) }.Where(s => s != "")) is { Length: > 0 } s ? s : "すべての催し";

    /// <summary>県とジャンルに当てはまるか</summary>
    public bool Matches(CarEvent e) => (Prefs is [] || Prefs.Contains(e.Pref ?? NoPref)) && (Genres is [] || (e.Genres is [] ? Genres.Contains(Genre.None) : e.Genres.Any(Genres.Contains)));

    /// <summary>期間に掛かるか。今週末は、日曜までの土日</summary>
    public bool InPeriod(CarEvent e, DateOnly today)
    {
        var sunday = today.AddDays((7 - (int)today.DayOfWeek) % 7);
        var (from, to) = Period switch
        {
            "weekend" => (sunday.AddDays(-1), sunday),
            "next" => (sunday.AddDays(6), sunday.AddDays(7)),
            "month" => (today, today.AddMonths(1)),
            _ => (today, DateOnly.MaxValue),
        };
        return e.End >= today && e.End >= from && e.Start <= to;
    }
}
