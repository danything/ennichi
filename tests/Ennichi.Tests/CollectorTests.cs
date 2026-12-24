using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using static Ennichi.Tests.TextTests;

namespace Ennichi.Tests;

[TestClass]
public sealed class CollectorTests
{
    public TestContext TestContext { get; set; } = null!;

    /// <summary>URL から応答を返す偽のサイトと、進められる時計</summary>
    sealed class World : HttpMessageHandler
    {
        public Dictionary<string, (HttpStatusCode Status, string Body)> Pages { get; } = [];
        public List<string> Requests { get; } = [];
        public List<TimeSpan> Waits { get; } = [];
        public Clock Time { get; } = new();
        public Store Store { get; }
        public Collector Collector { get; }

        public World()
        {
            Store = new(Path.Combine(Path.GetTempPath(), "ennichi-tests", $"{Guid.NewGuid():N}.db"), Time);
            Collector = new(Store, Fetcher.CreateClient(this), Time, NullLogger<Collector>.Instance, (t, _) =>
            {
                Waits.Add(t);
                return Task.CompletedTask;
            });
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.AreEqual("ennichi/0.1.0 (+https://github.com/danything/ennichi)", request.Headers.UserAgent.ToString());
            Requests.Add(request.RequestUri!.ToString());
            var (status, body) = Pages.GetValueOrDefault(request.RequestUri.ToString(), (HttpStatusCode.NotFound, ""));
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2027, 1, 5, 17, 0, 0, TimeSpan.FromHours(9));
        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }

    static readonly Source Mart = Sources.Get("exchangemart");

    static string Days(params int[] days) => string.Concat(days.Select(d => $"<li>2027年1月{d}日 朝6時から11時</li>"));

    Task RunAsync(World w) => w.Collector.RunAsync(Mart, TestContext.CancellationToken);

    [TestMethod]
    public async Task 取って入れて消えたものに印を付ける()
    {
        using var w = new World();
        w.Pages[ExchangeMart.Page] = (HttpStatusCode.OK, Days(10, 17));
        await RunAsync(w);
        Assert.AreEqual("https://exchangemart.xsrv.jp/robots.txt " + ExchangeMart.Page, string.Join(' ', w.Requests));
        Assert.AreEqual(TimeSpan.FromSeconds(10), w.Waits.Single());
        Assert.AreEqual((2, 0, null), (w.Store.State(Mart.Id).Count, w.Store.State(Mart.Id).Failures, w.Store.State(Mart.Id).Error));
        var changed = w.Store.Listings(D("2027-01-05"))[0].ChangedAt;

        w.Time.Now += TimeSpan.FromDays(1);
        w.Pages[ExchangeMart.Page] = (HttpStatusCode.OK, Days(10));
        await RunAsync(w);
        var listings = w.Store.Listings(D("2027-01-05"));
        Assert.IsFalse(listings[0].Gone);
        Assert.AreEqual(changed, listings[0].ChangedAt);
        Assert.IsTrue(listings[1].Gone);
    }

    [TestMethod]
    public async Task 急に減ったら知らせて消えた印は付けない()
    {
        using var w = new World();
        w.Pages[ExchangeMart.Page] = (HttpStatusCode.OK, Days(10, 17, 24));
        await RunAsync(w);
        w.Pages[ExchangeMart.Page] = (HttpStatusCode.OK, Days(10));
        await RunAsync(w);
        Assert.IsNotNull(w.Store.State(Mart.Id).Error);
        Assert.DoesNotContain(l => l.Gone, w.Store.Listings(D("2027-01-05")));
        // 0 件は失敗
        w.Pages[ExchangeMart.Page] = (HttpStatusCode.OK, "工事中");
        await RunAsync(w);
        Assert.AreEqual(1, w.Store.State(Mart.Id).Failures);
    }

    [TestMethod]
    public async Task 断られた日が3日続いたら止める()
    {
        using var w = new World();
        w.Pages[ExchangeMart.Page] = (HttpStatusCode.Forbidden, "");
        for (var i = 0; i < 2; i++) await RunAsync(w);
        Assert.IsFalse(w.Store.State(Mart.Id).Stopped);
        await RunAsync(w);
        Assert.IsTrue(w.Store.State(Mart.Id).Stopped);
    }

    [TestMethod]
    public async Task 起動し直しても1日に1回だけ取る()
    {
        using var w = new World();
        w.Pages[ExchangeMart.Page] = (HttpStatusCode.OK, Days(10));
        async Task StartAsync()
        {
            w.Requests.Clear();
            using var c = new Collector(w.Store, Fetcher.CreateClient(w), w.Time, NullLogger<Collector>.Instance, (_, _) => Task.CompletedTask);
            await c.StartAsync(TestContext.CancellationToken);
            // 偽のサイトはすぐ答えるので、最初の 1 周は StartAsync の後すぐ終わる
            for (var i = 0; i < 100 && Sources.All.Any(s => w.Store.State(s.Id) is { Failures: 0, OkAt: null }); i++) await Task.Delay(20, TestContext.CancellationToken);
            await c.StopAsync(TestContext.CancellationToken);
        }
        await StartAsync();
        Assert.Contains(ExchangeMart.Page, w.Requests);
        w.Time.Now += TimeSpan.FromHours(23);
        await StartAsync();
        Assert.IsEmpty(w.Requests);
        w.Time.Now += TimeSpan.FromHours(2);
        await StartAsync();
        await Task.Delay(100, TestContext.CancellationToken);
        Assert.IsNotEmpty(w.Requests);
    }

    [TestMethod]
    public async Task 新しい情報源だけを起動後すぐ取る()
    {
        using var w = new World();
        foreach (var s in Sources.All.Where(s => s != Mart)) w.Store.SetState(s.Id, new() { TriedAt = w.Time.Now, OkAt = w.Time.Now });
        w.Pages[ExchangeMart.Page] = (HttpStatusCode.OK, Days(10));
        // 次の 17 時より前
        w.Time.Now += TimeSpan.FromHours(3);
        Assert.AreEqual("取得中", w.Store.State(Mart.Id).FirstRun(w.Time.Now));
        await w.Collector.StartAsync(TestContext.CancellationToken);
        for (var i = 0; i < 100 && w.Store.State(Mart.Id).OkAt is null; i++) await Task.Delay(20, TestContext.CancellationToken);
        await w.Collector.StopAsync(TestContext.CancellationToken);
        Assert.AreEqual("https://exchangemart.xsrv.jp/robots.txt " + ExchangeMart.Page, string.Join(' ', w.Requests));
        Assert.IsNull(w.Store.State(Mart.Id).FirstRun(w.Time.Now));
    }

    [TestMethod]
    public async Task metaの文字コードで読む()
    {
        using var http = Fetcher.CreateClient(new ShiftJis());
        Assert.Contains("旧車", await new Fetcher(http, Mart, (_, _) => Task.CompletedTask, TestContext.CancellationToken).GetAsync(ExchangeMart.Page));
    }

    sealed class ShiftJis : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // 「旧車」の Shift_JIS
            var content = new ByteArrayContent([.. "<META content=\"text/html; charset=Shift_JIS\">"u8, 0x8B, 0x8C, 0x8E, 0xD4]);
            content.Headers.ContentType = new("text/html");
            return Task.FromResult(new HttpResponseMessage(request.RequestUri!.AbsolutePath == "/robots.txt" ? HttpStatusCode.NotFound : HttpStatusCode.OK) { Content = content });
        }
    }

    [TestMethod]
    public async Task 情報源の外とrobotsの禁止には行かず転送も追わない()
    {
        using var w = new World();
        w.Pages["https://exchangemart.xsrv.jp/robots.txt"] = (HttpStatusCode.OK, "User-agent: *\nDisallow: /private/\nCrawl-delay: 30");
        w.Pages["https://exchangemart.xsrv.jp/moved"] = (HttpStatusCode.Found, "");
        using var http = Fetcher.CreateClient(w);
        var f = new Fetcher(http, Mart, (t, _) =>
        {
            w.Waits.Add(t);
            return Task.CompletedTask;
        }, TestContext.CancellationToken);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => f.GetAsync("https://example.com/"));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => f.GetAsync("https://exchangemart.xsrv.jp/private/a"));
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => f.GetAsync("https://exchangemart.xsrv.jp/moved"));
        Assert.HasCount(2, w.Requests);
        Assert.AreEqual(TimeSpan.FromSeconds(30), w.Waits.Single());
    }

    [TestMethod]
    [DataRow("User-agent: *\nDisallow: /", "/a", false)]
    [DataRow("User-agent: OtherBot\nDisallow: /", "/a", true)]
    [DataRow("User-agent: *\nDisallow: /\n\nUser-agent: other\nUser-agent: Ennichi\nDisallow: /b", "/a", true)]
    [DataRow("User-agent: *\nDisallow: /wp-admin/\nAllow: /wp-admin/x", "/wp-admin/x", true)]
    [DataRow("User-agent: *\nDisallow: /*.php$", "/a.php", false)]
    [DataRow("User-agent: *\nDisallow: /*.php$", "/a.php?x", true)]
    [DataRow("User-agent: *\nDisallow:", "/a", true)]
    public void robotsを読む(string text, string path, bool allowed) => Assert.AreEqual(allowed, new Robots(text).Allows(path));
}
