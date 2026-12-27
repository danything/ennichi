using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Ennichi.Slices.Pages;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;

namespace Ennichi;

/// <summary>アプリを組む。Program.cs とテストが同じものを使う (取得は Program.cs だけが動かす)</summary>
public static class App
{
    public static WebApplication Build(Config config, Action<WebApplicationBuilder>? configure = null)
    {
        // テストから組んでも、静的ファイルの目録をこのアプリの名前で引く
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName = typeof(App).Assembly.GetName().Name });
        builder.WebHost.UseStaticWebAssets().UseUrls(config.Urls);
        // リクエストの記録は出さない (購読 URL をログに残さない)
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        // ログインの鍵は DB と同じボリュームに暗号化せずに置く。毎回出るその警告は消す
        builder.Logging.AddFilter("Microsoft.AspNetCore.DataProtection", LogLevel.Error);
        builder.Services.AddSingleton(config).AddSingleton(TimeProvider.System)
            .AddSingleton(sp => new Store(config.DbPath, sp.GetRequiredService<TimeProvider>()))
            // 既定では日本語が &#x..; になる
            .AddSingleton(HtmlEncoder.Create(UnicodeRanges.All))
            // 一覧は全部の催しの詳細を持つので大きい。購読 URL の載る画面は要求の中身を写さないので、圧縮しても長さから漏れない (BREACH)
            .AddResponseCompression(o => o.EnableForHttps = true)
            .AddLogin(config);
        builder.Services.AddDataProtection().SetApplicationName("ennichi")
            .PersistKeysToFileSystem(new(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(config.DbPath))!, "keys")));
        configure?.Invoke(builder);

        var app = builder.Build();
        app.Use((http, next) =>
        {
            var h = http.Response.Headers;
            h.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";
            h.XContentTypeOptions = "nosniff";
            h["Referrer-Policy"] = "same-origin";
            return next(http);
        });
        app.UseResponseCompression();
        // 本文の無い応答は、htmx が白い画面にする
        app.UseStatusCodePages("text/plain; charset=utf-8", "開けませんでした ({0})");
        app.UseSameOrigin(config);
        app.PrefetchLogin();
        app.UseHtmx(config);
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapStaticAssets().AllowAnonymous();
        Assets.Load(app);
        app.MapGet("/healthz", () => "ok").AllowAnonymous();
        app.MapPages();
        app.MapFeeds(config);
        app.MapPost("/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync();
            // ブラウザに持たせた画面も消す
            http.Response.Headers["Clear-Site-Data"] = "\"cache\"";
            return Results.Redirect("/logged-out");
        });
        app.MapGet("/logged-out", IResult () => LoggedOut.Create()).AllowAnonymous();
        return app;
    }

    /// <summary>先月の初めより後に終わる掲載をまとめた催し (カレンダーで見られる範囲)。日付だけで絞るので、まとまり方は日が変わっても同じ</summary>
    static (List<CarEvent> Events, List<Doubt> Doubts) Load(Store store, DateOnly today) => Merge.Run(store.Listings(Calendar.Oldest(today)), store.Decisions());

    static void MapPages(this WebApplication app)
    {
        app.MapGet("/", IResult (HttpRequest req, Store store, TimeProvider time) =>
        {
            var today = Collector.Today(time);
            var filter = Filter.From(req.QueryString.Value);
            var all = Load(store, today).Events;
            var calendar = filter.Calendar ? Calendar.Of(filter, today, all) : null;
            var upcoming = all.Where(e => e.End >= today).ToList();
            return Home.Create(new(calendar?.Filter ?? filter, today,
                calendar is not null ? [] : [.. upcoming.Where(e => filter.InPeriod(e, today) && filter.Matches(e))],
                // 選べる県。催しが無くなっても、選んでいるものは外せるように残す
                [.. (calendar is null ? upcoming : all).Select(e => e.Pref ?? Filter.NoPref).Concat(filter.Prefs).Distinct().OrderBy(Text.PrefOrder)],
                Ennichi.Sources.All.Select(s => (s.Name, State: store.State(s.Id).FirstRun(time.GetUtcNow()))).Where(s => s.State is not null).ToLookup(s => s.State!, s => s.Name), calendar));
        });
        app.MapGet("/events/{id:long}", IResult (long id, Store store, TimeProvider time) =>
            Load(store, Collector.Today(time)).Events.Find(e => e.Id == id) is { } e ? Event.Create(e) : Results.NotFound());
        // まとまった催しから、掲載を 1 つ分ける
        app.MapPost("/events/{id:long}/split", async Task<IResult> (long id, HttpRequest req, Store store, TimeProvider time) =>
        {
            var form = await req.ReadFormAsync();
            var e = Load(store, Collector.Today(time)).Events.Find(e => e.Id == id);
            if (e?.Listings.FirstOrDefault(l => $"{l.Id}" == form["listing"]) is not { } apart) return Results.NotFound();
            foreach (var l in e.Listings.Where(l => l != apart)) store.Decide(apart.Id, l.Id, false);
            return Results.Redirect($"/events/{id}");
        });
        app.MapGet("/review", IResult (Store store, TimeProvider time) =>
        {
            var today = Collector.Today(time);
            return Review.Create(new([.. Load(store, today).Doubts.Where(d => d.A.End >= today || d.B.End >= today)]));
        });
        app.MapPost("/decisions", async Task<IResult> (HttpRequest req, Store store, TimeProvider time) =>
        {
            var form = await req.ReadFormAsync();
            var doubt = Load(store, Collector.Today(time)).Doubts.Find(d => $"{d.A.Id}" == form["a"] && $"{d.B.Id}" == form["b"]);
            if (doubt is null || form["same"] != "yes" && form["same"] != "no") return Results.Redirect("/review");
            store.Decide(doubt.A.Id, doubt.B.Id, form["same"] == "yes");
            return Results.Redirect("/review");
        });
        app.MapGet("/sources", IResult (Store store, TimeProvider time) => Slices.Pages.Sources.Create(new([.. Ennichi.Sources.All.Select(s => (s, store.State(s.Id)))], time.GetUtcNow())));
        app.MapPost("/sources/{id}/resume", (string id, Store store) =>
        {
            if (Ennichi.Sources.All.All(s => s.Id != id)) return Results.NotFound();
            store.SetState(id, store.State(id) with { Refused = 0, TriedAt = null });
            return Results.Redirect("/sources");
        });
    }

    static void MapFeeds(this WebApplication app, Config config)
    {
        static string Token() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

        app.MapGet("/feeds", IResult (HttpResponse res, Store store) =>
        {
            // トークンの入った URL が出るので、ブラウザに持たせない
            res.Headers.CacheControl = "no-store";
            return Feeds.Create(new(config.Origin, store.Feeds()));
        });
        app.MapPost("/feeds", async (HttpRequest req, Store store) =>
        {
            store.AddFeed(Token(), Filter.From((await req.ReadFormAsync())["query"]).Query);
            return Results.Redirect("/feeds");
        });
        app.MapPost("/feeds/{id:long}/renew", (long id, Store store) =>
        {
            store.RenewFeed(id, Token());
            return Results.Redirect("/feeds");
        });
        app.MapPost("/feeds/{id:long}/delete", (long id, Store store) =>
        {
            store.DeleteFeed(id);
            return Results.Redirect("/feeds");
        });
        app.MapGet("/ical/{token}.ics", (string token, HttpResponse res, Store store, TimeProvider time) =>
        {
            if (store.Feeds().Find(f => CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(f.Token), System.Text.Encoding.UTF8.GetBytes(token))) is not { } feed) return Results.NotFound();
            var filter = Filter.From(feed.Query);
            res.Headers.CacheControl = "no-cache, private";
            return Results.Text(Ical.Write($"車のイベント ({filter.Label})", Load(store, Collector.Today(time)).Events.Where(filter.Matches), config.Origin), "text/calendar; charset=utf-8");
        }).AllowAnonymous();
    }
}
