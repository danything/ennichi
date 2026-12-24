using System.Text;
using static Ennichi.Tests.TextTests;

namespace Ennichi.Tests;

[TestClass]
public sealed class IcalTests
{
    [TestMethod]
    public void 終日の予定にして折り返しとエスケープをする()
    {
        var ical = Ical.Write("試し", [new(7, [new()
        {
            Source = "exchangemart",
            Name = "二日市, 春; " + new string('長', 40),
            Start = D("2027-01-16"),
            End = D("2027-01-17"),
            Reserve = [D("2027-01-23")],
            Status = Status.Cancelled,
            Pref = "千葉県",
            Address = "千葉県港町1",
            Venue = "港の広場",
            Url = "https://example.com/a,b",
            ChangedAt = new(2027, 1, 5, 12, 0, 0, TimeSpan.FromHours(9)),
        }])], "https://ennichi.example");
        var lines = ical.Split("\r\n");
        Assert.IsTrue(lines.All(l => Encoding.UTF8.GetByteCount(l) <= 75));
        Assert.DoesNotContain('\n', ical.Replace("\r\n", "", StringComparison.Ordinal));
        var joined = ical.Replace("\r\n ", "", StringComparison.Ordinal).Split("\r\n");
        foreach (var line in new[]
        {
            "UID:7@ennichi", "DTSTAMP:20270105T030000Z", "DTSTART;VALUE=DATE:20270116", "DTEND;VALUE=DATE:20270118",
            "SUMMARY:【中止】二日市\\, 春\\; " + new string('長', 40), "LOCATION:千葉県港町1 港の広場",
            "DESCRIPTION:予備日: 1/23(土)\\nhttps://example.com/a\\,b\\n出かける前に公式を見てください", "URL:https://ennichi.example/events/7",
        }) Assert.Contains(line, joined);
    }

    [TestMethod]
    // 2027-01-08 は金曜、10 は日曜
    [DataRow("2027-01-08", "weekend", "2027-01-09", "2027-01-10")]
    [DataRow("2027-01-10", "weekend", "2027-01-10", "2027-01-10")]
    [DataRow("2027-01-10", "next", "2027-01-16", "2027-01-17")]
    [DataRow("2027-01-11", "weekend", "2027-01-16", "2027-01-17")]
    [DataRow("2027-01-08", "month", "2027-01-08", "2027-02-08")]
    public void 期間で絞る(string today, string period, string first, string last)
    {
        bool In(DateOnly d) => Filter.From($"?period={period}").InPeriod(new(1, [new() { Name = "", Url = "", Start = d, End = d }]), D(today));
        Assert.AreEqual((false, true, true, false), (In(D(first).AddDays(-1)), In(D(first)), In(D(last)), In(D(last).AddDays(1))));
    }

    [TestMethod]
    public void 絞り込みはURLと行き来できる()
    {
        var f = Filter.From("?period=next&pref=千葉県&pref=県不明&pref=でたらめ&genre=フリマ");
        Assert.AreEqual("千葉県・県不明、フリマ", f.Label);
        Assert.AreEqual(f.Url, Filter.From(f.Url[1..]).Url);
        Assert.AreEqual("すべての催し", f.TogglePref("千葉県").TogglePref("県不明").ToggleGenre("フリマ").Label);
    }
}
