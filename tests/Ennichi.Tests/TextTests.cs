namespace Ennichi.Tests;

[TestClass]
public sealed class TextTests
{
    [TestMethod]
    // 開催の条件
    [DataRow("6時～11時（雨天中止）", Status.Scheduled)]
    [DataRow("小雨決行、荒天中止", Status.Scheduled)]
    [DataRow("雨天中止となります", Status.Scheduled)]
    [DataRow("9時～14時（雨天中止、開催の判断は前日正午頃）", Status.Scheduled)]
    [DataRow("台風の場合は中止となります", Status.Scheduled)]
    [DataRow("天候により中止することがあります", Status.Scheduled)]
    [DataRow("悪天候による延期はありません", Status.Scheduled)]
    [DataRow("7月19日(延期日7月26日)", Status.Scheduled)]
    [DataRow("前回は中止となりました", Status.Scheduled)]
    [DataRow("会場内での販売中止", Status.Scheduled)]
    // 本当の中止と延期
    [DataRow("≪中止となりました。≫部品交換会", Status.Cancelled)]
    [DataRow("【開催中止】春の集い", Status.Cancelled)]
    [DataRow("雨天のため中止します", Status.Cancelled)]
    [DataRow("部品交換会（雨天中止）は中止になりました", Status.Cancelled)]
    [DataRow("10/4に延期となりました", Status.Postponed)]
    public void 中止と雨天中止を見分ける(string text, Status expected) => Assert.AreEqual(expected, Text.ReadStatus(text));

    [TestMethod]
    [DataRow("騒音が続くと開催中止に追い込まれるかもしれない", Status.Scheduled)]
    [DataRow("今回は中止いたします。", Status.Cancelled)]
    [DataRow("会場の都合で中止になりました。", Status.Cancelled)]
    // 催しは 1 月 2〜4 日。ほかの日の回の話は数えない
    [DataRow("延期になった10月25日開催分の振替として、2027年1月3日に開かれます。", Status.Scheduled)]
    [DataRow("12月6日（日）の回は、雨予報のため中止になりました。", Status.Scheduled)]
    [DataRow("中止になった12月の回と同じ会場。", Status.Scheduled)]
    [DataRow("1月3日（日）の回は、雨予報のため中止になりました。", Status.Cancelled)]
    [DataRow("12月6日の回は1月10日に延期しました。", Status.Scheduled)]
    [DataRow("雨予報のため2月7日（日）に延期しました。", Status.Postponed)]
    [DataRow("1月3日の回は2月7日に延期しました。", Status.Postponed)]
    public void 長い説明文では決まった言い方だけを読む(string text, Status expected) => Assert.AreEqual(expected, Text.ReadStatus(text, (D("2027-01-02"), D("2027-01-04"))));

    [TestMethod]
    [DataRow("両日とも9時～15時（雨天延期1/23，1/24）", "2027-01-17", "2027-01-23,2027-01-24")]
    [DataRow("延期日7月26日", "2026-07-19", "2026-07-26")]
    [DataRow("予備日は１月３日です", "2026-12-27", "2027-01-03")]
    [DataRow("雨天延期、9時から", "2027-01-17", "")]
    [DataRow("前回10/4のリベンジ", "2027-01-17", "")]
    public void 予備日を読む(string text, string start, string expected) =>
        Assert.AreEqual(expected, string.Join(',', Text.Reserve(text, D(start)).Select(d => $"{d:yyyy-MM-dd}")));

    [TestMethod]
    [DataRow("2027年1月15日(金)～17日(日)", "2027-01-15", "2027-01-17")]
    [DataRow("2027年1月3日(日)～ 10時", "2027-01-03", "2027-01-03")]
    [DataRow("2026/12/24〜2027/1/14（期間中3日間開催）", "2026-12-24", "2027-01-14")]
    [DataRow("2026.12.31–2027.1.1", "2026-12-31", "2027-01-01")]
    [DataRow("12月30日〜1月6日", "2026-12-30", "2027-01-06")]
    [DataRow("１月　５日", "2027-01-05", "2027-01-05")]
    [DataRow("1月4日", "2028-01-04", "2028-01-04")]
    [DataRow("2月30日", null, null)]
    [DataRow("５月　　日～　日", null, null)]
    public void 期間を読む(string text, string? start, string? end) =>
        Assert.AreEqual(start is null ? null : (D(start), D(end!)), Text.Range(text, D(text.StartsWith("12月", StringComparison.Ordinal) ? "2026-12-31" : "2027-01-05")));

    [TestMethod]
    [DataRow("群馬県みどり市東町", "群馬県", "みどり市")]
    [DataRow("横浜市西区", "神奈川県", "横浜市")]
    [DataRow("千葉市美浜区", "千葉県", "千葉市")]
    [DataRow("見本市1-2", null, "見本市")]
    [DataRow("どこか", null, null)]
    public void 住所から県と市を読む(string address, string? pref, string? city) => Assert.AreEqual((pref, city), (Text.Pref(address), Text.City(address)));

    [TestMethod]
    public void HTMLを字にする() =>
        Assert.AreEqual("朝6時<から\n11時 & 昼", Text.Plain("<b>朝6時<から<br />11時 <!-- 古い\n注意書き --> &amp;\n昼</b><script>x</script>"));

    [TestMethod]
    [DataRow("≪中止となりました。≫\nあおぞら部品交換会", "あおぞら部品交換会")]
    [DataRow("SUNDAY MARKET\n日曜市\n≪同時開催≫朝の集い", "SUNDAY MARKET 日曜市")]
    public void 名前から知らせと同時開催を除く(string title, string expected) => Assert.AreEqual(expected, Text.Name(title));

    [TestMethod]
    [DataRow("港の広場（千葉県見本市1-2）", "港の広場", "千葉県見本市1-2")]
    [DataRow("千葉県見本市1-2", null, "千葉県見本市1-2")]
    [DataRow("市役所の駐車場（2会場）", "市役所の駐車場（2会場）", null)]
    public void 会場と住所を分ける(string text, string? venue, string? address) => Assert.AreEqual((venue, address), Text.Place(text));

    [TestMethod]
    public void 料金は金額のある文だけ() =>
        Assert.AreEqual("入場料1,000円、駐車場無料", Text.Fee("入場料1,000円。\n詳細はリンク先をご確認下さい。\n駐車場無料"));

    [TestMethod]
    [DataRow("第3回 あおぞら部品交換会", "スワップミート")]
    [DataRow("SWAP MEET 2027", "スワップミート")]
    [DataRow("鉄道部品交換会", "")]
    [DataRow("春の旧車ミーティング＆フリーマーケット", "フリマ,ミーティング")]
    [DataRow("モーターショー\nビジネスデイ", "展示・ショー,法人")]
    [DataRow("サーキット走行会", "走行会")]
    [DataRow("ギャラリーとスタンプラリー", "")]
    [DataRow("年末カウントダウン", "")]
    [DataRow("あおぞら新春オフ2027 in 港", "ミーティング")]
    [DataRow("KICK OFF 走行会", "走行会")]
    [DataRow("シーズンオフの30%OFF", "")]
    [DataRow("新型車の特別展示｜港店で試乗", "試乗・体験・販売")]
    [DataRow("あおぞら中古車フェア", "試乗・体験・販売")]
    [DataRow("春のキャンピングカーフェア", "展示・ショー")]
    [DataRow("ラリーカー展示", "展示・ショー")]
    [DataRow("フェアレディZの集い", "ミーティング")]
    [DataRow("昭和レトロカー", "展示・ショー")]
    [DataRow("旧車ミーティング", "ミーティング")]
    [DataRow("あおぞら\nショーイベント", "展示・ショー")]
    [DataRow("朝のオフ会\nショーイベント", "ミーティング")]
    public void ジャンルを決める(string title, string expected) => Assert.AreEqual(expected, string.Join(',', Genre.Of(title)));

    [TestMethod]
    public void 説明文からはスワップミートとフリマと言い切りだけを読む()
    {
        Assert.AreEqual("フリマ,展示・ショー", string.Join(',', Genre.Of("春のカーショー", "フリーマーケットもあります。ツーリングの途中にどうぞ")));
        Assert.AreEqual("ミーティング", string.Join(',', Genre.Of("あおぞらサンデー", "毎月開くカーミーティングです")));
    }

    public static DateOnly D(string s) => DateOnly.ParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
