using System.Globalization;
using System.Text;

namespace Ennichi;

/// <summary>購読に出す iCalendar (RFC 5545)。時刻は掲載元の自由な文なので、終日の予定にして説明に書く</summary>
public static class Ical
{
    public static string Write(string name, IEnumerable<CarEvent> events, string origin)
    {
        var s = new StringBuilder();
        // 1 行は 75 バイトまで。続きの行は空白で始める
        void Line(string line)
        {
            var bytes = 0;
            foreach (var r in line.EnumerateRunes())
            {
                if (bytes + r.Utf8SequenceLength > 75)
                {
                    s.Append("\r\n ");
                    bytes = 1;
                }
                s.Append(r);
                bytes += r.Utf8SequenceLength;
            }
            s.Append("\r\n");
        }
        void Prop(string key, string value) => Line($"{key}:{value.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", "").Replace("\n", "\\n")}");
        static string Day(DateOnly d) => d.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

        Line("BEGIN:VCALENDAR");
        Line("VERSION:2.0");
        Line("PRODID:-//danything//ennichi//JA");
        Prop("X-WR-CALNAME", name);
        foreach (var e in events)
        {
            Line("BEGIN:VEVENT");
            Line($"UID:{e.Id}@ennichi");
            Line($"DTSTAMP:{e.ChangedAt.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture)}");
            Line($"DTSTART;VALUE=DATE:{Day(e.Start)}");
            Line($"DTEND;VALUE=DATE:{Day(e.End.AddDays(1))}");
            Prop("SUMMARY", (e.Mark is { } mark ? $"【{mark}】" : "") + e.Name);
            if (string.Join(' ', new[] { e.Venue, e.Address ?? e.Pref }.OfType<string>()) is { Length: > 0 } place) Prop("LOCATION", place);
            if (e.Geo is { } geo) Line(string.Create(CultureInfo.InvariantCulture, $"GEO:{geo.Lat};{geo.Lng}"));
            Prop("DESCRIPTION", string.Join('\n', ((string?[])
            [
                e.Hours,
                e.Fee,
                e.Reserve is [] ? null : $"予備日: {string.Join('・', e.Reserve.Select(d => Slices.Format.Day(d)))}",
                string.Join('・', e.Genres),
                e.Gone ? "掲載サイトから消えています" : null,
                .. e.Listings.Select(l => l.Link).Distinct(),
                .. e.Listings.Select(l => l.Url).Distinct(),
                "出かける前に公式を見てください",
            ]).Where(l => !string.IsNullOrEmpty(l))));
            // URL は値をエスケープしない型
            Line($"URL:{origin}/events/{e.Id}");
            // 購読した人の予定を「予定あり」にしない
            Line("TRANSP:TRANSPARENT");
            Line("END:VEVENT");
        }
        Line("END:VCALENDAR");
        return s.ToString();
    }
}
