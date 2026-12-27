using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using static Ennichi.Tests.TextTests;

namespace Ennichi.Tests;

/// <summary>ログイン・画面・購読を、偽の IdP を相手に HTTP で通す</summary>
[TestClass]
public sealed partial class AppTests
{
    public TestContext TestContext { get; set; } = null!;

    CancellationToken Ct => TestContext.CancellationToken;

    sealed class Clock : TimeProvider
    {
        // 2027-01-05 (火) の昼
        public override DateTimeOffset GetUtcNow() => new(2027, 1, 5, 3, 0, 0, TimeSpan.Zero);
    }

    /// <summary>ログを全部ためる</summary>
    sealed class Logs : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Lines { get; } = [];
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Lines.Enqueue(formatter(state, exception));
        public void Dispose() { }
    }

    sealed class Host : IAsyncDisposable
    {
        public required FakeIdp Idp { get; init; }
        public required WebApplication App { get; init; }
        public required HttpClient Http { get; init; }
        public required Logs Logs { get; init; }
        public Store Store => App.Services.GetRequiredService<Store>();

        public static async Task<Host> StartAsync(CancellationToken ct)
        {
            var idp = await FakeIdp.StartAsync(ct);
            return await FakeIdp.OnFreePortAsync(async port =>
            {
                var origin = $"http://127.0.0.1:{port}";
                var logs = new Logs();
                var app = Ennichi.App.Build(new(origin, new(origin), Path.Combine(Path.GetTempPath(), "ennichi-tests", $"{Guid.NewGuid():N}", "x.db"), new(idp.Issuer, idp.ClientId, "secret", "user")), b =>
                {
                    b.Logging.ClearProviders().AddProvider(logs);
                    b.Services.Replace(ServiceDescriptor.Singleton<TimeProvider>(new Clock()));
                });
                await FakeIdp.StartOrDisposeAsync(app, ct);
                return new Host
                {
                    Idp = idp,
                    App = app,
                    Logs = logs,
                    Http = new(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new(origin) },
                };
            });
        }

        /// <summary>転送を追って、最後の応答を返す (偽の IdP も通る)</summary>
        public async Task<HttpResponseMessage> FollowAsync(string path, CancellationToken ct)
        {
            var res = await Http.GetAsync(path, ct);
            for (var i = 0; i < 10 && res.StatusCode == HttpStatusCode.Found; i++) res = await Http.GetAsync(new Uri(Http.BaseAddress!, res.Headers.Location!), ct);
            return res;
        }

        public async Task PostAsync(string path, CancellationToken ct, params (string, string)[] form)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, path) { Content = new FormUrlEncodedContent(form.Select(f => KeyValuePair.Create(f.Item1, f.Item2))) };
            req.Headers.Add("Origin", Http.BaseAddress!.GetLeftPart(UriPartial.Authority));
            Assert.AreEqual(HttpStatusCode.Found, (await Http.SendAsync(req, ct)).StatusCode, path);
        }

        public async ValueTask DisposeAsync()
        {
            Http.Dispose();
            await App.DisposeAsync();
            await Idp.DisposeAsync();
        }
    }

    static Listing L(string source, string name, string start, string? pref = "千葉県", string? venue = "港の広場", params string[] genres) => new()
    {
        Source = source,
        Key = $"{start} {name}",
        Name = name,
        Start = D(start),
        End = D(start),
        Pref = pref,
        Venue = venue,
        Url = "https://example.com/list",
        Link = "https://example.com/organizer",
        Hours = "9時～15時（雨天中止）",
        Genres = genres,
    };

    /// <summary>ログインして、催しを入れておく</summary>
    async Task<Host> StartAsync()
    {
        var host = await Host.StartAsync(Ct);
        host.Store.Save(L("shouei", "<b>あおぞら</b>部品交換会", "2027-01-10", genres: Genre.Swap));
        host.Store.Save(L("dupcar", "あおぞら交換会", "2027-01-10", venue: null, genres: Genre.Swap) with { Status = Status.Cancelled });
        host.Store.Save(L("shouei", "静かな催し", "2027-03-20", "静岡県"));
        Assert.AreEqual(HttpStatusCode.OK, (await host.FollowAsync("/", Ct)).StatusCode);
        return host;
    }

    [TestMethod]
    public async Task ログインしていなければ画面もフォームも使えない()
    {
        await using var host = await Host.StartAsync(Ct);
        foreach (var path in new[] { "/healthz", "/app.css", "/logged-out" }) Assert.AreEqual(HttpStatusCode.OK, (await host.Http.GetAsync(path, Ct)).StatusCode, path);
        foreach (var path in new[] { "/", "/feeds", "/events/1", "/no-such-page" })
        {
            var res = await host.Http.GetAsync(path, Ct);
            Assert.AreEqual(HttpStatusCode.Found, res.StatusCode, path);
            Assert.StartsWith($"{host.Idp.Issuer}/authorize?", res.Headers.Location!.ToString());
        }
        Assert.AreEqual(HttpStatusCode.NotFound, (await host.Http.GetAsync("/ical/x.ics", Ct)).StatusCode);

        using var own = new HttpRequestMessage(HttpMethod.Post, "/feeds");
        own.Headers.Add("Origin", host.Http.BaseAddress!.GetLeftPart(UriPartial.Authority));
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await host.Http.SendAsync(own, Ct)).StatusCode);
    }

    [TestMethod]
    public async Task 起動したら誰も開かなくてもIdPの設定を取っておく()
    {
        await using var host = await Host.StartAsync(Ct);
        await host.Idp.Read.WaitAsync(TimeSpan.FromSeconds(30), Ct);
    }

    [TestMethod]
    public async Task htmxの入れ替えでは済まないときは開き直させる()
    {
        await using var host = await Host.StartAsync(Ct);
        async Task<string?> ReopenAsync(string path, string version)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, path);
            req.Headers.Add("HX-Request", "true");
            req.Headers.TryAddWithoutValidation("HX-Version", version);
            var res = await host.Http.SendAsync(req, Ct);
            Assert.AreEqual(HttpStatusCode.OK, res.StatusCode, path);
            return res.Headers.TryGetValues("HX-Redirect", out var to) ? to.Single() : null;
        }
        // IdP への転送は、戻ったときに使い回させない
        Assert.IsTrue((await host.Http.GetAsync("/", Ct)).Headers.CacheControl!.NoStore);
        // ログインが切れた (IdP への転送は返さない)
        Assert.AreEqual($"{host.Http.BaseAddress}?pref=x", await ReopenAsync("/?pref=x", Assets.Url("htmx.js") ?? ""));
        Assert.AreEqual(HttpStatusCode.OK, (await host.FollowAsync("/", Ct)).StatusCode);
        Assert.IsNull(await ReopenAsync("/?pref=x", Assets.Url("htmx.js") ?? ""));
        // 画面は 30 秒だけ持たせ、書き込みで Cookie が替わると使わせない
        Assert.IsTrue((await host.Http.GetAsync("/feeds", Ct)).Headers.CacheControl!.NoStore);
        var page = await host.Http.GetAsync("/", Ct);
        Assert.AreEqual(TimeSpan.FromSeconds(30), page.Headers.CacheControl!.MaxAge);
        Assert.Contains("Cookie", page.Headers.Vary);
        using var logout = new HttpRequestMessage(HttpMethod.Post, "/logout");
        logout.Headers.Add("Origin", host.Http.BaseAddress!.GetLeftPart(UriPartial.Authority));
        var bye = await host.Http.SendAsync(logout, Ct);
        Assert.Contains(c => c.StartsWith("changed=", StringComparison.Ordinal), bye.Headers.GetValues("Set-Cookie"));
        Assert.AreEqual("\"cache\"", bye.Headers.GetValues("Clear-Site-Data").Single());
        // 画面の htmx が古い
        Assert.AreEqual($"{host.Http.BaseAddress}feeds", await ReopenAsync("/feeds", "/htmx.old.js"));
    }

    [TestMethod]
    public async Task ロールの無い人と署名の無いトークンと他所からの送信は断る()
    {
        await using var host = await Host.StartAsync(Ct);
        host.Idp.Roles = ["other"];
        Assert.AreEqual(HttpStatusCode.Forbidden, (await host.FollowAsync("/", Ct)).StatusCode);
        host.Idp.Roles = ["user"];
        host.Idp.Unsigned = true;
        Assert.AreEqual(HttpStatusCode.Forbidden, (await host.FollowAsync("/", Ct)).StatusCode);
        host.Idp.Unsigned = false;
        Assert.AreEqual(HttpStatusCode.OK, (await host.FollowAsync("/", Ct)).StatusCode);
        foreach (var origin in new[] { "https://evil.example", "null" })
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/feeds");
            req.Headers.Add("Origin", origin);
            Assert.AreEqual(HttpStatusCode.Forbidden, (await host.Http.SendAsync(req, Ct)).StatusCode);
        }
        Assert.AreEqual(HttpStatusCode.Forbidden, (await host.Http.PostAsync("/feeds", null, Ct)).StatusCode);
        Assert.IsEmpty(host.Store.Feeds());
        await host.PostAsync("/logout", Ct);
        Assert.AreEqual(HttpStatusCode.Found, (await host.Http.GetAsync("/", Ct)).StatusCode);
    }

    [TestMethod]
    public async Task 一覧を期間と県とジャンルで絞る()
    {
        await using var host = await StartAsync();
        async Task<string> Get(string query) => await host.Http.GetStringAsync("/?" + query, Ct);
        var home = await Get("");
        Assert.Contains("&lt;b&gt;あおぞら&lt;/b&gt;部品交換会", home);
        Assert.Contains("1/10(日)", home);
        Assert.Contains("中止かも", home);
        Assert.DoesNotContain("静かな催し", home);
        Assert.Contains("あおぞら", await Get("period=weekend"));
        Assert.DoesNotContain("あおぞら", await Get("period=next"));
        Assert.Contains("静かな催し", await Get("period=all"));
        Assert.DoesNotContain("あおぞら", await Get("period=all&pref=静岡県"));
        Assert.DoesNotContain("静かな催し", await Get("period=all&genre=スワップミート"));
        Assert.DoesNotContain("あおぞら", await Get("period=all&genre=未分類"));
        Assert.Contains("当てはまるものはありません", await Get("period=all&genre=法人"));

        // 押すと開く詳細は、催しごとに 1 つだけ画面に入っている
        foreach (var page in new[] { home, await Get("view=calendar&day=2027-01-10") })
        {
            Assert.Contains("command=\"show-modal\" commandfor=\"e1\"", page);
            Assert.HasCount(2, page.Split("<dialog id=\"e1\""));
            Assert.Contains("<a href=\"/events/1\">", page);
        }

        using var req = new HttpRequestMessage(HttpMethod.Get, "/");
        req.Headers.Add("Accept-Encoding", "br");
        using var res = await host.Http.SendAsync(req, Ct);
        Assert.Contains("br", res.Content.Headers.ContentEncoding);

        // 選べるものは畳まずに全部並び、「全国」「全ジャンル」でまとめて外せる
        var picked = WebUtility.HtmlDecode(await Get("period=all&pref=静岡県&genre=未分類"));
        Assert.DoesNotContain("<details", picked);
        foreach (var name in Genre.All.Concat(["千葉", "静岡", "今週末"])) Assert.Contains($">{name}</a>", picked);
        Assert.Contains($"href=\"/?period=all&genre={Uri.EscapeDataString("未分類")}\">全国</a>", picked);
        Assert.Contains($"href=\"/?period=all&pref={Uri.EscapeDataString("静岡県")}\">全ジャンル</a>", picked);
    }

    [TestMethod]
    public async Task CSSのURLには中身のハッシュが入りログイン無しで読める()
    {
        await using var host = await StartAsync();
        var css = AppCss().Match(await host.Http.GetStringAsync("/", Ct)).Value;
        using var outside = new HttpClient { BaseAddress = host.Http.BaseAddress };
        Assert.AreEqual("text/css", (await outside.GetAsync(css, Ct)).EnsureSuccessStatusCode().Content.Headers.ContentType!.MediaType);
    }

    [TestMethod]
    public async Task 月のカレンダーで見る()
    {
        await using var host = await StartAsync();
        async Task<string> Get(string query) => await host.Http.GetStringAsync("/?view=calendar&" + query, Ct);
        var jan = await Get("");
        Assert.Contains("2027年1月", jan);
        Assert.Contains("&lt;b&gt;あおぞら&lt;/b&gt;部品交換会", jan);
        // 会場が分からない掲載は、まとめずに 2 件になる
        Assert.Contains("aria-label=\"1/10(日) 2 件、中止か延期の印 1 件\"", jan);
        Assert.Contains("<span class=\"count\">2 件<b>!</b></span>", jan);
        Assert.Contains("中止かも", jan);
        Assert.Contains("aria-current=\"date\"", jan);
        Assert.DoesNotContain("静かな催し", jan);
        Assert.DoesNotContain("来週末", jan);
        Assert.DoesNotContain("id=\"day\"", jan);

        var picked = await Get("day=2027-03-20");
        Assert.Contains("id=\"day\"", picked);
        Assert.Contains("静岡県 港の広場", picked);
        Assert.DoesNotContain("aria-current=\"date\"", picked);

        Assert.DoesNotContain("静かな催し", await Get("month=2027-03&pref=千葉県"));
        Assert.Contains("当てはまるものはありません", await Get("month=2027-03&genre=法人"));
    }

    [TestMethod]
    public async Task 先月の催しはカレンダーと催しのページで見られる()
    {
        await using var host = await StartAsync();
        host.Store.Save(L("shouei", "先月の催し", "2026-12-01"));
        var dec = await host.Http.GetStringAsync("/?view=calendar&month=2026-12", Ct);
        Assert.Contains("先月の催し", dec);
        Assert.Contains("<a class=\"chip\" aria-disabled=\"true\">前の月</a>", dec);
        Assert.Contains("先月の催し", await host.Http.GetStringAsync("/events/4", Ct));
        Assert.DoesNotContain("先月の催し", await host.Http.GetStringAsync("/?period=all", Ct));
    }

    [TestMethod]
    public async Task 確認待ちを片付ける()
    {
        await using var host = await StartAsync();
        var review = await host.Http.GetStringAsync("/review", Ct);
        Assert.Contains("同じ催しか", review);
        Assert.DoesNotContain("静かな催し", review);
        Assert.Contains("未分類", await host.Http.GetStringAsync("/events/3", Ct));

        await host.PostAsync("/decisions", Ct, ("a", "1"), ("b", "2"), ("same", "yes"));
        Assert.Contains("確認するものはありません", await host.Http.GetStringAsync("/review", Ct));

        Assert.Contains("別の催しに分ける", await host.Http.GetStringAsync("/events/1", Ct));
        await host.PostAsync("/events/1/split", Ct, ("listing", "2"));
        Assert.DoesNotContain("別の催しに分ける", await host.Http.GetStringAsync("/events/1", Ct));
        Assert.DoesNotContain("同じ催しか", await host.Http.GetStringAsync("/review", Ct));
    }

    [TestMethod]
    public async Task 購読URLはログイン無しで読めて作り直せてログに残らない()
    {
        await using var host = await StartAsync();
        await host.PostAsync("/feeds", Ct, ("query", "period=weekend&pref=千葉県&genre=スワップミート"));
        var token = host.Store.Feeds().Single().Token;
        Assert.MatchesRegex(Hex(), token);
        Assert.Contains($"/ical/{token}.ics", await host.Http.GetStringAsync("/feeds", Ct));

        using var outside = new HttpClient { BaseAddress = host.Http.BaseAddress };
        var res = await outside.GetAsync($"/ical/{token}.ics", Ct);
        Assert.AreEqual("text/calendar", res.Content.Headers.ContentType!.MediaType);
        var ical = (await res.Content.ReadAsStringAsync(Ct)).Replace("\r\n ", "", StringComparison.Ordinal);
        Assert.Contains("SUMMARY:【中止かも】あおぞら交換会", ical);
        Assert.DoesNotContain("静かな催し", ical);

        await host.PostAsync($"/feeds/{host.Store.Feeds().Single().Id}/renew", Ct);
        Assert.AreEqual(HttpStatusCode.NotFound, (await outside.GetAsync($"/ical/{token}.ics", Ct)).StatusCode);
        var renewed = host.Store.Feeds().Single();
        Assert.AreEqual(HttpStatusCode.OK, (await outside.GetAsync($"/ical/{renewed.Token}.ics", Ct)).StatusCode);
        await host.PostAsync($"/feeds/{renewed.Id}/delete", Ct);
        Assert.AreEqual(HttpStatusCode.NotFound, (await outside.GetAsync($"/ical/{renewed.Token}.ics", Ct)).StatusCode);
        Assert.DoesNotContain(l => l.Contains(token, StringComparison.Ordinal) || l.Contains(renewed.Token, StringComparison.Ordinal), host.Logs.Lines);
    }

    [TestMethod]
    public async Task まだ取れていない情報源があれば一覧に出す()
    {
        await using var host = await StartAsync();
        var now = new Clock().GetUtcNow();
        foreach (var s in Sources.All) host.Store.SetState(s.Id, new() { TriedAt = now, OkAt = now });
        Assert.DoesNotContain("集め終えていません", await host.Http.GetStringAsync("/", Ct));
        host.Store.SetState("shouei", new() { TriedAt = now });
        host.Store.SetState("dupcar", new() { TriedAt = now.AddHours(-3) });
        var home = await host.Http.GetStringAsync("/", Ct);
        Assert.Contains("取得中</span> SHOUEI", home);
        Assert.Contains("途中で停止</span> ドレスアップ", home);
        Assert.Contains("取得中", await host.Http.GetStringAsync("/sources", Ct));
    }

    [TestMethod]
    public async Task 情報源の結果を見て止まったものを再開する()
    {
        await using var host = await StartAsync();
        host.Store.SetState("shouei", new() { TriedAt = DateTimeOffset.UnixEpoch, Count = 39, Failures = 3, Refused = 3, Error = "403" });
        var page = await host.Http.GetStringAsync("/sources", Ct);
        Assert.Contains("39 件", page);
        Assert.Contains("3 日続けて失敗", page);
        await host.PostAsync("/sources/shouei/resume", Ct);
        Assert.IsFalse(host.Store.State("shouei").Stopped);
        Assert.IsNull(host.Store.State("shouei").TriedAt);
    }

    [GeneratedRegex("/app\\.[0-9a-z]+\\.css")]
    private static partial Regex AppCss();

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex Hex();
}
