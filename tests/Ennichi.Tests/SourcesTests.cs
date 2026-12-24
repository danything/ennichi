using static Ennichi.Tests.TextTests;

namespace Ennichi.Tests;

/// <summary>見本はどれも、掲載サイトの作りに合わせて自分で書いたもの</summary>
[TestClass]
public sealed class SourcesTests
{
    static readonly DateOnly Today = D("2027-01-05");

    static string ShoueiItem(string date, string title, string time, string note = "", string place = "港の広場（千葉県見本市1-2）", string tag = "部品交換会") => $"""
        <li><div class="e_outline"><p class="e_date">
          {date} </p>
          <p class="e_area"><i class="fas"></i> 千葉県</p><p class="e_type buhin"> {tag}</p></div>
        <div class="e_detail"><p class="e_title">{title}</p>
          <div class="e_matter"><p class="e_place"><i class="fas"></i> {place}</p>
          <p class="e_time"><i class="far"></i> {time}</p>
          <p class="e_cost"><i class="fas"></i> 見学無料。詳しくはリンク先へ。</p>
          <p class="e_link"><i class="fas"></i> <A href="https://example.com/?a=1&amp;b=2" target="_blank">x</a></p></div>
          <p>{note}</p></div></li>
        """;

    [TestMethod]
    public void SHOUEIを読む()
    {
        var html = "<!-- " + ShoueiItem("2027/01/10(日)", "コメントの中の催し", "") + " -->"
            + ShoueiItem("2026/12/27(日)", "終わった催し", "")
            + ShoueiItem("2027/01/10(日)", """<FONT color="RED">≪中止となりました。≫</FONT><BR>あおぞら部品交換会""", "6時～11時（雨天中止）")
            + ShoueiItem("2027/01/16(土)<br><i></i><br>2027/01/17(日)", "二日市<BR>≪同時開催≫朝の集い", "両日とも9時から（雨天延期1/23，1/24）", "ガレージで使うもののフリーマーケット", tag: "ショッピング");
        var read = Shouei.Read(html, Today).ToList();
        Assert.HasCount(2, read);

        Assert.AreEqual("あおぞら部品交換会", read[0].Name);
        Assert.AreEqual(Status.Cancelled, read[0].Status);
        Assert.AreEqual("2027-01-10 あおぞら部品交換会", read[0].Key);
        Assert.AreEqual(("千葉県", "港の広場", "千葉県見本市1-2"), (read[0].Pref, read[0].Venue, read[0].Address));
        Assert.AreEqual("見学無料", read[0].Fee);
        Assert.AreEqual("https://example.com/?a=1&b=2", read[0].Link);

        Assert.AreEqual("二日市", read[1].Name);
        Assert.AreEqual((D("2027-01-16"), D("2027-01-17"), Status.Scheduled), (read[1].Start, read[1].End, read[1].Status));
        Assert.AreSequenceEqual(new[] { D("2027-01-23"), D("2027-01-24") }, read[1].Reserve);
        Assert.AreSequenceEqual(new[] { Genre.Flea, Genre.Meeting }, read[1].Genres);
    }

    [TestMethod]
    public void エクスチェンジマートを読む()
    {
        var read = ExchangeMart.Read("""
            <section><!--<ul><li>1月は中止になりました<li>2027年1月10日 古い予定</ul>--></section>
            <ul><li><b>2026年12月27日</font>大磯ロングビーチ</b></li>
            <li><b>2027年2月21日(<span>延期日なし</span>)←ご注意ください</font><朝6時から11時</b></li><br>
            <li><b>2027年1月17日(延期日1月24日)</font>朝6時から11時</b></li><br>
            <li><b>2027年3月21日</font>大磯ロングビーチ/昭和蚤の市<br>朝6時から11時　雨天決行</b></li>
            <li><b>2027年4月18日</font>春の祭りとコラボ</b></li></ul>
            """, Today).ToList();
        Assert.AreEqual("2027-01-17,2027-02-21,2027-03-21,2027-04-18", string.Join(',', read.Select(l => l.Key)));
        Assert.IsTrue(read.All(l => l.Status == Status.Scheduled));
        Assert.AreSequenceEqual(new[] { D("2027-01-24") }, read[0].Reserve);
        // 会場は 2 つあるので、書いてなければ県だけ。共催は県も分からない
        Assert.AreEqual(("神奈川県", null), (read[0].Pref, read[0].Venue));
        Assert.AreEqual(("神奈川県", null), (read[1].Pref, read[1].Venue));
        Assert.AreEqual(("神奈川県", "大磯ロングビーチ"), (read[2].Pref, read[2].Venue));
        Assert.IsNull(read[3].Pref);
        Assert.AreEqual("朝6時から11時 雨天決行", read[2].Hours);
        Assert.AreSequenceEqual(new[] { Genre.Swap, Genre.Flea }, read[2].Genres);
    }

    [TestMethod]
    [DataRow("<p>明日は雨天のため中止します</p>", "2027-01-17")]
    [DataRow("<p>2月21日は中止となりました</p>", "2027-02-21")]
    [DataRow("<p>雨天の場合は中止します</p>", "")]
    public void エクスチェンジマートの中止の知らせを読む(string notice, string cancelled)
    {
        var read = ExchangeMart.Read(notice + "<ul><li>2027年2月21日 朝6時から11時<li>2027年1月17日 朝6時から11時</ul>", Today);
        Assert.AreEqual(cancelled, string.Join(',', read.Where(l => l.Status == Status.Cancelled).Select(l => l.Key)));
    }

    static string DupCarPage(string status = "EventScheduled", string note = "", string dates = "\"startDate\":\"2027-01-16\",\"endDate\":\"2027-01-17\"") => $$"""
        <!-- <script type="application/ld+json">{"@type":"Event","name":"古い","startDate":"2020-01-01"}</script> -->
        <script type="application/ld+json">{"@type":"WebSite","name":"x"}</script>
        <script type="application/ld+json">{"@context":"https://schema.org","@type":"Event","name":"二日市 &amp; 朝市",{{dates}},
        "eventStatus":"https://schema.org/{{status}}","location":{"@type":"Place","name":"港の広場","address":{"addressRegion":"千葉県","streetAddress":"千葉県見本市1-2"},
        "geo":{"latitude":35.5,"longitude":"140.1"} } }</script>
        <li><strong>【ジャンル】</strong> カーショー</li><li><strong>【主催者URL】</strong> <a href="https://example.com/">x</a></li>
        <table><tr><th>時間</th><td>9:00〜15:00<br>雨天中止</td></tr><tr><th colspan="2" class="head">備考</th></tr><tr><td colspan="2"><p>{{note}}</p></td></tr></table>
        """;

    [TestMethod]
    public void ドレスアップカーイベントの詳細を読む()
    {
        var e = DupCar.ReadEvent(DupCarPage(note: "予備日は1/23。部品交換会もあります"), "12")!;
        Assert.AreEqual(("二日市 & 朝市", "https://dupcar-event.com/event/12/"), (e.Name, e.Url));
        Assert.AreEqual((D("2027-01-16"), D("2027-01-17"), Status.Scheduled), (e.Start, e.End, e.Status));
        Assert.AreEqual(("千葉県", "港の広場", 35.5, 140.1), (e.Pref, e.Venue, e.Lat, e.Lng));
        Assert.AreEqual(("9:00〜15:00 雨天中止", "https://example.com/"), (e.Hours, e.Link));
        Assert.AreSequenceEqual(new[] { D("2027-01-23") }, e.Reserve);
        Assert.AreSequenceEqual(new[] { Genre.Swap, Genre.Show }, e.Genres);
    }

    [TestMethod]
    public void 中止はJSON_LDからも本文からも読む()
    {
        Assert.AreEqual(Status.Cancelled, DupCar.ReadEvent(DupCarPage("EventCancelled"), "1")!.Status);
        Assert.AreEqual(Status.Postponed, DupCar.ReadEvent(DupCarPage("EventPostponed"), "1")!.Status);
        Assert.AreEqual(Status.Cancelled, DupCar.ReadEvent(DupCarPage(note: "会場の都合で中止になりました"), "1")!.Status);
        var moved = DupCar.ReadEvent(DupCarPage("EventRescheduled", dates: "\"startDate\":\"2027-02-01\",\"previousStartDate\":\"2027-01-16\""), "1")!;
        Assert.AreEqual((Status.Scheduled, D("2027-02-01"), D("2027-01-16")), (moved.Status, moved.End, moved.Before!.Value));
        Assert.IsNull(DupCar.ReadEvent("<script type=\"application/ld+json\">{壊れた</script>", "1"));
    }

    [TestMethod]
    public async Task ドレスアップカーイベントは新しいものと近いものだけ詳細を取る()
    {
        static string Row(int id, string date) => $"""<tr><td class="date">{date}<BR />会場</td><td><a href="https://dupcar-event.com/event/{id}/" title="x">x</a></td></tr>""";
        var got = new List<string>();
        var saved = new List<Listing>();
        var far = D("2027-06-01");
        var known = new Dictionary<string, Listing>
        {
            ["2"] = new() { Key = "2", Name = "近い", Start = D("2027-01-10"), End = D("2027-01-10"), Url = "" },
            ["3"] = new() { Key = "3", Name = "遠い", Start = far, End = far, Url = "" },
            ["4"] = new() { Key = "4", Name = "日付が変わった", Start = far, End = far, Url = "" },
        };
        var seen = await DupCar.CollectAsync(new(url =>
        {
            got.Add(url["https://dupcar-event.com/event/".Length..]);
            return url.EndsWith("/event/", StringComparison.Ordinal) ? Task.FromResult(Row(1, "2027年1月2日(土)<br />～<br />2027年1月5日(火)") + Row(2, "2027年1月10日(日)") + Row(9, "2027年1月4日(月)") + "<a href='https://dupcar-event.com/event/page/2/'>2</a>")
                : url.Contains("page/2", StringComparison.Ordinal) ? Task.FromResult(Row(3, "2027年6月1日(火)") + Row(4, "2027年6月2日(水)") + Row(5, "2027年7月1日(木)"))
                : url.Contains("/5/", StringComparison.Ordinal) ? throw new HttpRequestException(null, null, System.Net.HttpStatusCode.NotFound)
                : Task.FromResult(DupCarPage());
        }, known, Today, saved.Add));
        Assert.AreEqual(",page/2/,1/,2/,4/,5/", string.Join(',', got));
        Assert.AreEqual("1,2,3,4,5", string.Join(',', seen));
        Assert.AreEqual("1,2,4", string.Join(',', saved.Select(l => l.Key)));
    }
}
