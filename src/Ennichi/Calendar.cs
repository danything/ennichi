namespace Ennichi;

/// <summary>催しの月のカレンダー (週の始まりは日曜)</summary>
/// <param name="Filter">見ている月と日を、見られる範囲に収めたもの</param>
/// <param name="Month">見ている月の 1 日</param>
/// <param name="Days">見ている月の日と、その日にある催し</param>
/// <param name="Count">見ている月にある催しの数</param>
public sealed record Calendar(Filter Filter, DateOnly Today, DateOnly Month, IReadOnlyList<Calendar.Day> Days, int Count)
{
    /// <summary>1 マスに並べる行の数。あふれたら、最後の行を「ほか N 件」にする</summary>
    const int Lines = 4;

    public sealed record Day(DateOnly Date, IReadOnlyList<CarEvent> Events)
    {
        public int Marked => Events.Count(e => e.Mark is not null);
        public IEnumerable<CarEvent> Shown => Events.Take(Events.Count > Lines ? Lines - 1 : Lines);
        public int Rest => Events.Count - Shown.Count();
    }

    static DateOnly First(DateOnly d) => new(d.Year, d.Month, 1);

    /// <summary>さかのぼれるのは先月の初めまで</summary>
    public static DateOnly Oldest(DateOnly today) => First(today).AddMonths(-1);

    /// <summary>先は 2 年後の同じ月まで</summary>
    static DateOnly Newest(DateOnly today) => First(today).AddMonths(24);

    public static Calendar Of(Filter filter, DateOnly today, IEnumerable<CarEvent> events)
    {
        var wanted = First(filter.Day ?? filter.Month ?? today);
        var month = wanted < Oldest(today) ? Oldest(today) : wanted > Newest(today) ? Newest(today) : wanted;
        var last = month.AddMonths(1).AddDays(-1);
        var found = events.Where(e => e.Start <= last && e.End >= month && filter.Matches(e))
            // 長い催しが毎日上に並ばないように、短いものから
            .OrderBy(e => e.End.DayNumber - e.Start.DayNumber).ToList();
        return new(filter with { Month = month == First(today) ? null : month, Day = month == wanted ? filter.Day : null }, today, month,
            [.. Enumerable.Range(0, last.Day).Select(month.AddDays).Select(d => new Day(d, [.. found.Where(e => e.Start <= d && d <= e.End)]))], found.Count);
    }

    /// <summary>選んだ日</summary>
    public Day? Picked => Days.FirstOrDefault(d => d.Date == Filter.Day);

    /// <summary>日曜から土曜までの 7 マスずつ。ほかの月のマスは null</summary>
    public IEnumerable<Day?[]> Weeks => Enumerable.Repeat<Day?>(null, (int)Month.DayOfWeek).Concat(Days)
        .Concat(Enumerable.Repeat<Day?>(null, 6 - (int)Days[^1].Date.DayOfWeek)).Chunk(7);

    /// <summary>前と次の月。見られる範囲の外なら null</summary>
    public Filter? Prev => Month > Oldest(Today) ? Move(-1) : null;
    public Filter? Next => Month < Newest(Today) ? Move(1) : null;
    public Filter Current => Filter with { Month = null, Day = null };
    public bool IsCurrent => Month == First(Today);

    Filter Move(int months) => Filter with { Month = Month.AddMonths(months), Day = null };

    public string DayUrl(Day day) => $"{(Filter with { Day = day.Date }).Url}#day";
}
