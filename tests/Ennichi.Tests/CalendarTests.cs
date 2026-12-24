using static Ennichi.Tests.TextTests;

namespace Ennichi.Tests;

[TestClass]
public sealed class CalendarTests
{
    static readonly DateOnly Today = D("2027-01-05");

    static CarEvent E(long id, string start, string? end = null) =>
        new(id, [new() { Id = id, Source = "shouei", Name = $"催し{id}", Start = D(start), End = D(end ?? start), Url = "https://example.com/" }]);

    static Calendar Of(string query, params CarEvent[] events) => Calendar.Of(Filter.From($"view=calendar&{query}"), Today, events);

    static long[] Ids(IEnumerable<CarEvent> events) => [.. events.Select(e => e.Id)];

    [TestMethod]
    [DataRow("2027-02", 1, 28, 5)] // 日曜に終わる
    [DataRow("2027-05", 6, 31, 6)] // 土曜に始まる
    [DataRow("2027-08", 0, 31, 5)] // 日曜に始まる
    [DataRow("2028-02", 2, 29, 5)] // うるう年
    public void 日曜始まりの週に分ける(string month, int before, int days, int weeks)
    {
        var got = Of($"month={month}").Weeks.ToList();
        Assert.HasCount(weeks, got);
        Assert.IsTrue(got.All(w => w.Length == 7));
        var cells = got.SelectMany(w => w).ToList();
        Assert.IsTrue(cells.Take(before).All(d => d is null));
        Assert.AreSequenceEqual([.. Enumerable.Range(1, days)], cells.Skip(before).Take(days).Select(d => d!.Date.Day).ToArray());
        Assert.IsTrue(cells.Skip(before + days).All(d => d is null));
    }

    [TestMethod]
    public void 複数日の催しは月をまたいでも毎日出て件数は1件()
    {
        var events = new[] { E(1, "2027-01-30", "2027-02-02"), E(2, "2027-02-02"), E(3, "2027-03-01") };
        var jan = Of("", events);
        Assert.AreEqual(1, jan.Count);
        Assert.AreSequenceEqual([30, 31], jan.Days.Where(d => d.Events.Count > 0).Select(d => d.Date.Day).ToArray());
        var feb = Of("month=2027-02", events);
        Assert.AreEqual(2, feb.Count);
        Assert.AreSequenceEqual([1L], Ids(feb.Days[0].Events));
        // 短いものが上
        Assert.AreSequenceEqual([2L, 1L], Ids(feb.Days[1].Events));
    }

    [TestMethod]
    [DataRow(4, 4, 0)]
    [DataRow(5, 3, 2)]
    public void 多すぎる日はほかN件にする(int count, int shown, int rest)
    {
        var day = Of("", [.. Enumerable.Range(1, count).Select(i => E(i, "2027-01-10"))]).Days[9];
        Assert.HasCount(shown, day.Shown);
        Assert.AreEqual(rest, day.Rest);
    }

    [TestMethod]
    [DataRow("", "2027-01-01")]
    [DataRow("month=2027-01", "2027-01-01")]
    [DataRow("month=2027-13", "2027-01-01")]
    [DataRow("day=2027-02-31", "2027-01-01")]
    [DataRow("month=2027-03", "2027-03-01")]
    [DataRow("day=2027-03-20&month=2027-02", "2027-03-01")]
    [DataRow("month=0001-01", "2026-12-01")]
    [DataRow("month=9999-12", "2029-01-01")]
    public void 見られる範囲の月にする(string query, string month) => Assert.AreEqual(D(month), Of(query).Month);

    [TestMethod]
    public void 前と次の月と選んだ日をURLで表す()
    {
        var c = Of("day=2027-02-11&pref=千葉県");
        var pref = $"&pref={Uri.EscapeDataString("千葉県")}";
        Assert.AreEqual(D("2027-02-11"), c.Picked!.Date);
        Assert.AreEqual($"/?view=calendar&day=2027-02-11{pref}", c.Filter.Url);
        Assert.AreEqual($"/?view=calendar&month=2027-01{pref}", c.Prev!.Url);
        Assert.AreEqual($"/?view=calendar&month=2027-03{pref}", c.Next!.Url);
        Assert.AreEqual($"/?view=calendar{pref}", c.Current.Url);
        Assert.AreEqual($"/?period=month{pref}", c.Filter.ToList.Url);
        Assert.IsNull(Of("month=2026-12").Prev);
        Assert.IsNull(Of("month=2029-01").Next);
        // 範囲の外の日は選ばない
        Assert.IsNull(Of("day=9999-12-31").Picked);
    }

    [TestMethod]
    public void 期間はカレンダーに持ち越さず一覧の中では残る()
    {
        var weekend = Filter.From("period=weekend&genre=フリマ");
        Assert.AreEqual(weekend.Url, weekend.ToList.Url);
        Assert.AreEqual("month", weekend.ToCalendar.ToList.Period);
        Assert.AreSequenceEqual(weekend.Genres, weekend.ToCalendar.Genres);
    }
}
