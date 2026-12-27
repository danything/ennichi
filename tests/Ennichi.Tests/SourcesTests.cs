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
    public void MOONEYESを読む()
    {
        const string Contact = "<br>\n お問い合わせ: <a href=\"https://example.com/\" target=\"_blank\">Official Website</a><br>\n <br>\n";
        var read = Mooneyes.Read($"""
            <meta name="description" content="2027年1月10日(日) 説明の中の催し 港の広場 (横浜)" />
            <div><strong>2027年 EVENT スケジュール</strong><br><strong>(ブルーは海外イベントです)</strong><hr><div>
            2026年12月31日(木)<br>2027年1月1日(金)、2日(土)<br> <br><span><strong>本店 年末始休業</strong></span><br><br>
            <img src="x.jpg"> 2027年1月3日(日) &amp; 4日(月)<br>福袋販売<br>本店 (横浜){Contact}
            2027年1月4日(月)<br>終わった催し<br>港の広場 (横浜){Contact}
            <img src="x.jpg"> 2027年1月10日(日)<br>Sidewalk Sale<br> 本店 (横浜){Contact}
            2027年2月20日(土)、21日(日)、22日(月)<br>27th 冬の
             (開催予定)<br>Custom Show<br> 港の 広場(宮崎){Contact}
            </div><div><img src="x.jpg">2027年4月30日(金)、5月1日(土)<br>春の集い<br>中止となりました<br>港の広場(愛知){Contact}
            <span style="color:#0000ff">2027年5月9日(日)<br>Overseas Show<br>Harbor Park (USA)</span>{Contact}
            2027年6月<br>日の決まらない催し<br>港の広場(東京){Contact}
            2027年11月7日(日)<br>秋の集い (開催予定)<br>場所未定{Contact}
            </div></div><footer>2027年12月5日(日)<br>記事の題<br>記事の文</footer>
            """, Today).ToList();
        Assert.AreEqual("2027-01-10 sidewalksale,2027-02-20 27th冬のcustomshow,2027-04-30 春の集い,2027-11-07 秋の集い", string.Join(',', read.Select(l => l.Key)));
        Assert.AreEqual((D("2027-01-10"), "神奈川県", "本店", "https://example.com/"), (read[0].End, read[0].Pref, read[0].Venue, read[0].Link));
        Assert.AreSequenceEqual(new[] { Genre.Try }, read[0].Genres);
        Assert.AreEqual(("27th 冬の Custom Show", D("2027-02-22"), "宮崎県", "港の 広場"), (read[1].Name, read[1].End, read[1].Pref, read[1].Venue));
        Assert.AreSequenceEqual(new[] { Genre.Show }, read[1].Genres);
        Assert.AreEqual((D("2027-05-01"), "愛知県", Status.Cancelled), (read[2].End, read[2].Pref, read[2].Status));
        // 場所が未定なら、県も会場も空のまま載せる
        Assert.AreEqual(("秋の集い", D("2027-11-07"), null, null, Status.Scheduled), (read[3].Name, read[3].Start, read[3].Pref, read[3].Venue, read[3].Status));
    }

    [TestMethod]
    public async Task ナップスのミーティングを読む()
    {
        static string Row(string id, string start, string? end = null) => $"""
            <div class="salebox_top clearfix"><div class="img"><a href="https://shops.naps-jp.com/events/{id}/"><img alt="x"></a></div>
            <div class="title"><a href="https://shops.naps-jp.com/events/{id}/">題</a></div>
            <dl><dt>開催日：</dt>
            <dd> {start}（日） ～<br> {end ?? start}（日）</dd></dl></div>
            """;
        static string Page(string title, string place, string note = "", string shops = "<span>ナップス見本店</span>") => $"""
            <h1 class="title" style="margin: 0;">{title}</h1><div class="post-content"><div class="shop_sale">
            {shops}</div><div class="cat_sale"><span>ミーティングイベント</span></div>
            <p>交流の場です。{note}</p><p>【開催日時】<br />
            1月10日(日)　10:00～14:00</p><p>【開催場所】<br />{place}</p>
            <p>【イベント注意事項】<br />※イベントは予告なく変更・中止する場合がございます。<!-- 1月10日は中止になりました --></p></div>
            <div class="btn btn-pink"><a href="/">ナップス見本店</a></div>
            <h2>開催店舗：ナップス見本店</h2><ul><li><strong>住所：</strong>〒000-0000 千葉県見本市1-2</li><li><strong>TEL：</strong>000</li></ul>
            <ul><li><a href="/">1月10日の別の催しは中止になりました</a></li></ul>
            """;
        const string Shop = """<a href="/">ナップス 見本店</a> (駐車場)""";
        var saved = new List<Listing>();
        var got = new List<string>();
        var keys = await Naps.CollectAsync(new(url =>
        {
            got.Add(url["https://shops.naps-jp.com/".Length..]);
            return Task.FromResult(got[^1] switch
            {
                "sale_cat/meeting/" => Row("1", "2027/01/10") + Row("2", "2027/01/16", "2027/01/17") + Row("9", "2026/12/27") + """<a href="https://shops.naps-jp.com/sale_cat/meeting/page/2/">2</a>""",
                "sale_cat/meeting/page/2/" => Row("3", "2027/01/24") + Row("4", "2027/01/31") + """<a href="https://shops.naps-jp.com/sale_cat/meeting/page/3/">3</a>""",
                "sale_cat/meeting/page/3/" => Row("8", "2026/11/01") + """<a href="https://shops.naps-jp.com/sale_cat/meeting/page/4/">4</a>""",
                "events/1/" => Page("【1/10(日)開催決定！】見本ミーティング inナップス 見本店", Shop),
                "events/2/" => Page("【ナップス見本店】何台来る？選手権", Shop, "1月16日は雨のため中止となりました。"),
                "events/3/" => Page("【赤い車】の朝会", "港の広場（埼玉県見本市3）"),
                _ => Page("全店の集い", "", shops: "<span>ナップス見本店</span><span>ナップス港店</span>"),
            });
        }, new Dictionary<string, Listing>(), Today, saved.Add));
        // 終わったものだけのページで止まる
        Assert.AreEqual("sale_cat/meeting/,sale_cat/meeting/page/2/,sale_cat/meeting/page/3/,events/1/,events/2/,events/3/,events/4/", string.Join(',', got));
        Assert.AreEqual("1,2,3,4", string.Join(',', keys.Order()));
        Assert.AreEqual(("見本ミーティング", "ナップス見本店", "千葉県", "千葉県見本市1-2", "10:00～14:00", Status.Scheduled),
            (saved[0].Name, saved[0].Venue, saved[0].Pref, saved[0].Address, saved[0].Hours, saved[0].Status));
        Assert.AreEqual((D("2027-01-10"), "https://shops.naps-jp.com/events/1/"), (saved[0].Start, saved[0].Url));
        Assert.AreEqual(("何台来る？選手権", D("2027-01-16"), D("2027-01-17"), Status.Cancelled), (saved[1].Name, saved[1].Start, saved[1].End, saved[1].Status));
        // 店の外で開くものは、店の住所にしない。店が 2 つ以上なら、場所は分からない
        Assert.AreEqual(("【赤い車】の朝会", "港の広場", "埼玉県"), (saved[2].Name, saved[2].Venue, saved[2].Pref));
        Assert.AreEqual((null, null), (saved[3].Venue, saved[3].Pref));
        Assert.IsTrue(saved.All(l => l.Genres.SequenceEqual([Genre.Meeting])));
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

    [TestMethod]
    public void よねおやじ旧車催事暦を読む()
    {
        static string Row(params string[] cells) => $"<TR>{string.Concat(cells.Select(c => $"""<TD width="1"><FONT color="#000000">{c}</FONT></TD>"""))}</TR>";
        var read = YoneOyaji.Read("<TABLE>"
            + Row("１月　３日", "09:00～10:00", "ＡＢ朝の会", "千葉市見本区", """<A href="https://example.com/">港の広場</A>""")
            + Row("１月１５日～１７日", "", "旧車展示", "千葉県見本市", "")
            + Row("１月１７日", "06:00～11:00", "あおぞら部品交換会</FONT><BR><FONT>諸事情により中止", "千葉県見本市", "広場")
            + Row("１月　　日～　日", "", "日の決まらない催し", "千葉県見本市", "広場")
            + Row("", "", "日の無い催し", "千葉県見本市", "広場") + "</TABLE>", "https://example.com/ivc2701.htm", D("2027-01-01")).ToList();
        Assert.HasCount(3, read);
        Assert.AreEqual(("AB朝の会", D("2027-01-03"), "千葉県", "港の広場", "09:00～10:00", "https://example.com/"), (read[0].Name, read[0].End, read[0].Pref, read[0].Venue, read[0].Hours, read[0].Link));
        Assert.AreEqual((D("2027-01-15"), D("2027-01-17"), null), (read[1].Start, read[1].End, read[1].Venue));
        Assert.AreEqual(("あおぞら部品交換会", Status.Cancelled), (read[2].Name, read[2].Status));
    }

    [TestMethod]
    public async Task よねおやじ旧車催事暦は月ごとのページを無くなるまで読む()
    {
        var got = new List<string>();
        var seen = await YoneOyaji.CollectAsync(new(url =>
        {
            got.Add(url[^8..^4]);
            return url.EndsWith("2703.htm", StringComparison.Ordinal) ? throw new HttpRequestException(null, null, System.Net.HttpStatusCode.NotFound)
                : Task.FromResult("<tr><td>４日</td></tr><tr><td>１月４日</td><td></td><td>終わった会</td><td></td><td></td></tr><tr><td>２月７日</td><td></td><td>朝の会</td><td></td><td></td></tr>");
        }, new Dictionary<string, Listing>(), Today, _ => { }));
        Assert.AreEqual("2701,2702,2703", string.Join(',', got));
        Assert.AreEqual("2027-02-07 朝の会", string.Join(',', seen));
    }

    [TestMethod]
    [DataRow(7, 6)]
    [DataRow(1, 0)]
    public async Task よねおやじ旧車催事暦は去年の表が残っている月を飛ばす(int day, int expected)
    {
        var rows = string.Concat(Enumerable.Range(1, 6).Select(i => $"<tr><td>2月{day}日</td><td></td><td>朝の会{(char)('A' + i)}</td><td></td><td></td></tr>"));
        var seen = await YoneOyaji.CollectAsync(new(url => url.EndsWith("2703.htm", StringComparison.Ordinal) ? throw new HttpRequestException(null, null, System.Net.HttpStatusCode.NotFound)
            : Task.FromResult(url.EndsWith("2702.htm", StringComparison.Ordinal) ? rows : ""), new Dictionary<string, Listing>(), Today, _ => { }));
        Assert.HasCount(expected, seen);
    }

    [TestMethod]
    public void showonoの記事を読む()
    {
        var read = Showono.Read("""
            <li><a href="#toc1">二日市(2027年1月16日(土)～17日(日))</a></li>
            <h2 class="x"><span>カーレースイベント</span></h2><h3>関東地方での開催イベント</h3><p>2027年1月開催予定なし</p>
            <h4><span>耐久3時間(2027年1月31日(日))</span></h4><p><strong>開催日時</strong>：2027年1月31日(日)</p><p><strong>開催場所</strong>：見本サーキット(千葉県見本市1)</p>
            <h2>旧車イベント</h2><h4>二日市(2027年1月16日(土)～17日(日))</h4><p>部品交換会もあります。</p>
            <p><strong>開催日時</strong>：2026年1月16日(土)～17日(日)　9時～15時　雨天中止</p>
            <p><strong>開催場所</strong>：港の広場(千葉県見本市1-2)</p><p>第二会場(千葉県見本市3)</p><p><strong>入場料</strong>：500円</p>
            <p><strong>オフィシャルHP(エントリーも)</strong>：<a href="https://example.com/?a=1&amp;b=2">x</a></p><h2>さいごに</h2>
            """, "https://showono.com/carevent2027-1/").ToList();
        Assert.HasCount(2, read);
        Assert.AreEqual(("耐久3時間", D("2027-01-31"), "見本サーキット", null), (read[0].Name, read[0].Start, read[0].Venue, read[0].Hours));
        Assert.AreSequenceEqual(new[] { Genre.Track }, read[0].Genres);
        Assert.AreEqual(("二日市", D("2027-01-16"), D("2027-01-17"), Status.Scheduled), (read[1].Name, read[1].Start, read[1].End, read[1].Status));
        Assert.AreEqual(("千葉県", "港の広場", "千葉県見本市1-2", "9時～15時 雨天中止", "500円", "https://example.com/?a=1&b=2"), (read[1].Pref, read[1].Venue, read[1].Address, read[1].Hours, read[1].Fee, read[1].Link));
        Assert.AreSequenceEqual(new[] { Genre.Swap }, read[1].Genres);
        Assert.AreEqual("https://showono.com/carevent2027-1/,https://showono.com/carevent2027-2/",
            string.Join(',', Showono.Articles(string.Concat(new[] { "2027-1", "2027-1", "2027-2", "2026-12" }.Select(m => $"""<a href="https://showono.com/carevent{m}/">x</a>""")), Today)));
    }

    [TestMethod]
    public void showonoの前の催しから写ったままの説明文はジャンルに使わない()
    {
        static string Event(string name, string intro, string fee = "") => $"<h4>{name}(2027年1月31日(日))</h4><p>{intro}</p><p><strong>開催日時</strong>：2027年1月31日(日)</p>{fee}";
        const string Intro = "約40店舗のフリーマーケットも同時開催されます。";
        var read = Showono.Read(Event("港のカーショー", Intro) + Event("山のモーターショー", Intro) + Event("川のモーターショー", Intro, "<p><strong>出店料</strong>：スワップミート 500円</p>")
            + Event("港のカーショー", Intro) + Event("丘のカーショー", "") + Event("森のカーショー", ""), "https://showono.com/carevent2027-1/");
        Assert.AreEqual("フリマ,展示・ショー|展示・ショー|スワップミート,展示・ショー|フリマ,展示・ショー|展示・ショー|展示・ショー", string.Join('|', read.Select(l => string.Join(',', l.Genres))));
    }

    [TestMethod]
    public async Task カーイベントナビの一覧を読む()
    {
        static string Card(string slug, string date, string title, string place = "千葉県・見本市") => $"""
            <article class="cen-event-card-new"><a class="cen-event-card-link" href="https://careventnavi.jp/{slug}/"><div><img alt="x"></div>
            <span class="cen-card-label cen-card-label--date">{date}</span><span class="cen-card-label cen-card-label--pref">千葉県</span>
            <h2 class="cen-event-card-title">{title}</h2><div class="cen-event-card-location">📍 {place}</div></a></article>
            """;
        var saved = new List<Listing>();
        var got = new List<string>();
        await CarEventNavi.CollectAsync(new(url =>
        {
            got.Add(url["https://careventnavi.jp/event-list/".Length..]);
            return Task.FromResult(url.EndsWith("=2", StringComparison.Ordinal) ? Card("asa-20280104", "1月4日", "来年の朝の会｜1月4日 港") + "<a href='x?cen_batch=1#y'>"
                : Card("futsuka-20270116", "1月16日〜1月17日", "二日市 2027｜1月16・17日 港の広場で部品交換会")
                    + Card("dezome-20270110", "1月10日", "見本市消防出初式｜消防車の展示") + Card("long-2026", "2026/10/1〜2027/3/31（期間中99日間開催）", "長い展示｜3月まで")
                    + Card("stop-20270110", "1月10日", "朝の集い【中止】｜1月10日", "千葉県") + Card("yoru-20270111", "1月11日", "夜の集い｜1月11日 都内近郊で開催", "").Replace("千葉県", "", StringComparison.Ordinal) + """<a rel="next" href="https://careventnavi.jp/event-list/?cen_batch=2#cen-sort">次へ</a>""");
        }, new Dictionary<string, Listing>(), Today, saved.Add));
        Assert.AreEqual(",?cen_batch=2", string.Join(',', got));
        Assert.AreEqual("futsuka-20270116,stop-20270110,yoru-20270111,asa-20280104", string.Join(',', saved.Select(l => l.Key)));
        Assert.AreEqual(("二日市 2027", D("2027-01-16"), D("2027-01-17"), "千葉県", "千葉県見本市", "https://careventnavi.jp/futsuka-20270116/"),
            (saved[0].Name, saved[0].Start, saved[0].End, saved[0].Pref, saved[0].Address, saved[0].Url));
        Assert.AreSequenceEqual(new[] { Genre.Swap }, saved[0].Genres);
        Assert.AreEqual(("朝の集い", Status.Cancelled, null), (saved[1].Name, saved[1].Status, saved[1].Address));
        Assert.AreEqual(("東京都", "都内近郊"), (saved[2].Pref, saved[2].Venue));
        Assert.AreEqual(D("2028-01-04"), saved[3].Start);
    }

    static string CarLifePage(string label = "", string date = """<span class="dn">2027.1.16</span><span class="dw sat">SAT</span><span class="dsep">–</span><span class="dn">1.17</span><span class="daynote">雨天中止</span>""") => $"""
        <div class="labels"><a class="catlabel" href="/">ショーイベント</a><a class="preflabel" href="/">千葉県</a>{label}</div><h1>二日市 &amp; 朝市</h1>
        <section class="datetime d-dates"><p>{date}</p></section>
        <table class="info">
        <tr><th>時間</th><td class="tm">09:00〜15:00</td></tr><tr><th>会場</th><td>港の広場 <a class="maplink" href="/">地図で見る</a></td></tr>
        <tr><th>住所</th><td>〒000-0000 千葉県見本市1-2 <a class="maplink" href="/">地図で見る</a></td></tr></table>
        <div class="lead"><p>部品交換会もあります。</p></div>
        <p><span class="ok">公式サイト</span><a href="https://example.com/?a=1&amp;b=2">x</a></p>
        <table class="fees"><tr><th>入場</th><td>500円</td></tr><tr><th>駐車場</th><td>無料</td></tr><tr><th>受付</th><td>7時から</td></tr></table>
        """;

    [TestMethod]
    public void カーレンダーを読む()
    {
        static string Card(int id, string date) => $"""<a class="card v2" id="event-{id}" data-event-id="{id}" href="/events/{id}"><img><div class="b"><div class="c2-date">{date}</div></div></a>""";
        Assert.AreEqual("7 2027-01-05,8 2028-01-01", string.Join(',', CarLife.ReadList(
            Card(6, """<span class="dn">2026.12.27</span>""") + Card(7, """<span class="dn">1.5</span><span class="dw">TUE</span>""") + Card(8, """<span class="dn">2028.1.1</span><span class="dsep">–</span><span class="dn">1.3</span>"""), Today)
            .Select(r => $"{r.Key} {r.Start:yyyy-MM-dd}")));

        var e = CarLife.ReadEvent(CarLifePage(), "9")!;
        Assert.AreEqual(("二日市 & 朝市", D("2027-01-16"), D("2027-01-17"), Status.Scheduled, "https://event.carlife.dev/events/9"), (e.Name, e.Start, e.End, e.Status, e.Url));
        Assert.AreEqual(("千葉県", "港の広場", "千葉県見本市1-2", "09:00〜15:00", "入場 500円、駐車場 無料", "https://example.com/?a=1&b=2"), (e.Pref, e.Venue, e.Address, e.Hours, e.Fee, e.Link));
        Assert.AreSequenceEqual(new[] { Genre.Swap }, e.Genres);
        Assert.AreEqual(Status.Cancelled, CarLife.ReadEvent(CarLifePage("""<span class="st">中止</span>"""), "9")!.Status);
        Assert.IsNull(CarLife.ReadEvent("<h1>日付の無いページ</h1>", "9"));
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
            ["3"] = new() { Key = "3", Name = "遠い", Start = far, End = far, Url = "", GenreVersion = Genre.Version },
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
