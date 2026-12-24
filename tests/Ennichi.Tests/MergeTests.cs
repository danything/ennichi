using static Ennichi.Tests.TextTests;

namespace Ennichi.Tests;

[TestClass]
public sealed class MergeTests
{
    static Listing L(long id, string source, string name, string start = "2027-01-10", string? pref = "千葉県", string? venue = "港の広場", Status status = Status.Scheduled, bool gone = false, string? end = null) => new()
    {
        Id = id,
        Source = source,
        Key = $"{id}",
        Name = name,
        Start = D(start),
        End = D(end ?? start),
        Pref = pref,
        Venue = venue,
        Url = "",
        Status = status,
        Gone = gone,
    };

    static string Ids((List<CarEvent> Events, List<Doubt> Doubts) r) =>
        string.Join(' ', r.Events.OrderBy(e => e.Id).Select(e => string.Join('+', e.Listings.Select(l => l.Id).Order()))) + " | " + string.Join(' ', r.Doubts.Select(d => $"{d.A.Id}?{d.B.Id}"));

    [TestMethod]
    public void 日付と会場と名前が合えばまとめる()
    {
        var a = L(1, "shouei", "第3回 あおぞら部品交換会");
        Assert.AreEqual("1+2 | ", Ids(Merge.Run([a, L(2, "dupcar", "あおぞら部品交換会 2027年1月", venue: "港の広場 第二駐車場")], [])));
        // 日付が違う・県が違う・名前が違う
        Assert.AreEqual("1 2 3 4 | ", Ids(Merge.Run([a, L(2, "dupcar", "あおぞら部品交換会", "2027-02-10"), L(3, "dupcar", "あおぞら部品交換会", pref: "静岡県"), L(4, "dupcar", "痛車の祭典")], [])));
        // 会場が分からなくても、長い名前を含めばまとめ、似ているだけなら人に聞く
        Assert.AreEqual("1+2 | ", Ids(Merge.Run([a, L(2, "dupcar", "あおぞら部品交換会と朝市", venue: null)], [])));
        Assert.AreEqual("1 2 | 1?2", Ids(Merge.Run([a, L(2, "dupcar", "あおぞら交換会", venue: null)], [])));
        // 会場が同じなら、名前の一部が長く共通すればよい
        Assert.AreEqual("1+2 | ", Ids(Merge.Run([L(1, "shouei", "CROSS FIVE 2027 CHIBA"), L(2, "dupcar", "クロスファイブ千葉")], [])));
        Assert.AreEqual("1+2 | ", Ids(Merge.Run([L(1, "shouei", "港のうんめぇもんまつり"), L(2, "dupcar", "朝市 in うんめえもん祭り")], [])));
        Assert.AreEqual("1 2 | 1?2", Ids(Merge.Run([L(1, "shouei", "旧車と軽トラの集いミーティング"), L(2, "dupcar", "痛車ナイトミーティング")], [])));
    }

    [TestMethod]
    public void 県が書いてなくても決める()
    {
        var a = L(1, "carlife", "春のジャンボリー", pref: null, venue: "見本湖");
        Assert.AreEqual("静岡県", Merge.Run([a, L(2, "dupcar", "見本湖ツーリング", "2027-02-10", "静岡県")], []).Events[0].Pref);
        // 同じ地名が 2 つの県にあるか、どこにも無ければ決めない
        Assert.IsNull(Merge.Run([a, L(2, "dupcar", "見本湖ツーリング", "2027-02-10", "静岡県"), L(3, "dupcar", "朝の会", "2027-02-11", venue: "見本湖")], []).Events[0].Pref);
        // 片方に県があれば、名前が同じだけでまとめる
        Assert.AreEqual("1+2 | ", Ids(Merge.Run([a with { Venue = null }, L(2, "dupcar", "春のジャンボリー")], [])));
    }

    [TestMethod]
    public void 会場が分からなくても市が同じならまとめる()
    {
        var a = L(1, "shouei", "TOKYO AUTO SALON 2027") with { Address = "千葉県見本市1-2" };
        var b = L(2, "yoneoyaji", "東京オートサロン", venue: null) with { Address = "千葉県見本市" };
        Assert.AreEqual("1+2 | ", Ids(Merge.Run([a, b], [])));
        Assert.AreEqual("1 2 | 1?2", Ids(Merge.Run([a, b with { Name = "東京オートサマー", Address = "千葉県港市" }], [])));
        Assert.AreEqual("1 2 | ", Ids(Merge.Run([a, b with { Name = "痛車の祭典" }], [])));
        // 市が違っても、名前がまったく同じならまとめる
        Assert.AreEqual("1+2 | ", Ids(Merge.Run([a, b with { Name = "Tokyo Auto Salon", Address = null }], [])));
    }

    [TestMethod]
    public void 緯度経度があれば1キロで見る()
    {
        var a = L(1, "shouei", "あおぞら部品交換会") with { Lat = 35.5, Lng = 140.1 };
        var b = L(2, "dupcar", "あおぞら部品交換会", venue: "別の書き方");
        Assert.AreEqual("1+2 | ", Ids(Merge.Run([a, b with { Lat = 35.505, Lng = 140.1 }], [])));
        Assert.AreEqual("1 2 | ", Ids(Merge.Run([a, b with { Lat = 35.52, Lng = 140.1 }], [])));
    }

    [TestMethod]
    public void 期間と予備日と延期前の日も重なりに数える()
    {
        var a = L(1, "shouei", "二日市", "2027-01-16", end: "2027-01-17");
        Assert.AreEqual("1+2 | ", Ids(Merge.Run([a, L(2, "dupcar", "二日市", "2027-01-17")], [])));
        Assert.AreEqual("1+2 | ", Ids(Merge.Run([a, L(2, "dupcar", "二日市", "2027-01-24") with { Before = D("2027-01-16") }], [])));
        Assert.AreEqual("1+2 | ", Ids(Merge.Run([a with { Reserve = [D("2027-01-23")] }, L(2, "dupcar", "二日市", "2027-01-23")], [])));
    }

    [TestMethod]
    public void 同じサイトに別々に載っていればまとめない()
    {
        var a = L(1, "shouei", "日曜ガレージセール");
        var b = L(2, "shouei", "日曜ガレージセールと朝の集い");
        Assert.AreEqual("1 2 | ", Ids(Merge.Run([a, b], [])));
        // 両方に似たものは、名前がまったく同じほうとまとめる
        Assert.AreEqual("1+3 2 | ", Ids(Merge.Run([a, b, L(3, "dupcar", "日曜ガレージセール")], [])));
        Assert.AreEqual("1 2+3 | ", Ids(Merge.Run([a, b, L(3, "dupcar", "日曜ガレージセールと朝の集い")], [])));
        // 名前が変わって載り直したものは、消えたほうとまとめる
        Assert.AreEqual("1+2 | ", Ids(Merge.Run([a with { Gone = true }, b], [])));
    }

    [TestMethod]
    public void 人が決めた結果に従う()
    {
        Listing[] all = [L(1, "shouei", "あおぞら部品交換会"), L(2, "dupcar", "あおぞら部品交換会"), L(3, "dupcar", "痛車の祭典")];
        Assert.AreEqual("1 2 3 | ", Ids(Merge.Run(all, [new(1, 2, false)])));
        Assert.AreEqual("1+2+3 | ", Ids(Merge.Run(all, [new(2, 3, true)])));
    }

    [TestMethod]
    [DataRow("exchangemart", Status.Cancelled, "中止")]
    [DataRow("shouei", Status.Cancelled, "中止かも")]
    [DataRow("shouei", Status.Postponed, "延期かも")]
    [DataRow("shouei", Status.Scheduled, null)]
    public void 中止は公式に出たときだけ言い切る(string source, Status status, string? mark)
    {
        var e = Merge.Run([L(1, source, "あおぞら部品交換会", status: status), L(2, "dupcar", "あおぞら部品交換会")], []).Events.Single();
        Assert.AreEqual(mark, e.Mark);
    }

    [TestMethod]
    public void 値は公式から採りジャンルは合わせる()
    {
        var a = L(1, "shouei", "2輪のスワップミート エクスチェンジマート") with { Hours = "6時～11時", Fee = "1,000円", Genres = [Genre.Meeting] };
        var b = L(2, "exchangemart", "エクスチェンジマート") with { Hours = "朝6時から11時", Genres = [Genre.Swap] };
        var e = Merge.Run([a, b], []).Events.Single();
        Assert.AreEqual((1, "エクスチェンジマート", "朝6時から11時", "1,000円"), (e.Id, e.Name, e.Hours, e.Fee));
        Assert.AreSequenceEqual(new[] { Genre.Swap, Genre.Meeting }, e.Genres);
    }

    [TestMethod]
    public void 別の回のジャンルを引き継ぐ()
    {
        var events = Merge.Run([L(1, "yoneoyaji", "第3回 あおぞらサンデー") with { Genres = [Genre.Meeting] }, L(2, "yoneoyaji", "第4回 あおぞらサンデー", "2027-02-14"), L(3, "yoneoyaji", "第4回 あおぞらサンデー", "2027-03-14") with { Pref = "静岡県" }, L(4, "yoneoyaji", "第5回 あおぞらサンデー", "2027-04-11") with { Genres = [Genre.Show] }], []).Events;
        Assert.AreEqual("ミーティング ミーティング  展示・ショー", string.Join(' ', events.Select(e => string.Join(',', e.Genres))));
    }
}
