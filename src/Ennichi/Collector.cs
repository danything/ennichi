using System.Net;

namespace Ennichi;

/// <summary>1 日 1 回、日本時間の 17 時を過ぎたら全部の情報源を取る。前日の昼に中止を決める催しがあるので、夕方にする</summary>
public sealed class Collector(Store store, HttpClient http, TimeProvider time, ILogger<Collector> log, Func<TimeSpan, CancellationToken, Task>? wait = null) : BackgroundService
{
    static readonly TimeSpan Japan = TimeSpan.FromHours(9);
    const int Hour = 17;

    readonly Func<TimeSpan, CancellationToken, Task> wait = wait ?? Task.Delay;

    public static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().ToOffset(Japan).DateTime);

    /// <summary>DB を読み書きできなければ、ここの例外でアプリごと終了する (画面も iCal も出せないので、再起動に任せる)</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5), time);
        do
        {
            // 間隔を空けるのは同じサイトの中だけなので、サイトどうしは並べて取る
            await Task.WhenAll(Sources.All.Where(s => IsDue(store.State(s.Id))).Select(s => RunAsync(s, stoppingToken)));
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    bool IsDue(SourceState state)
    {
        var now = time.GetUtcNow().ToOffset(Japan);
        var due = new DateTimeOffset(now.Date.AddHours(Hour), Japan);
        if (due > now) due = due.AddDays(-1);
        return !state.Stopped && (state.TriedAt is null || state.TriedAt < due);
    }

    public async Task RunAsync(Source source, CancellationToken ct)
    {
        // 途中で止まっても、次に取るのは翌日 (起動し直すたびに取りに行かない)
        var state = store.State(source.Id) with { TriedAt = time.GetUtcNow() };
        store.SetState(source.Id, state);
        var today = Today(time);
        try
        {
            var known = store.Listings(today).Where(l => l.Source == source.Id).ToDictionary(l => l.Key);
            var fetcher = new Fetcher(http, source, wait, ct);
            var saved = new HashSet<string>();
            var seen = await source.Collect(new(fetcher.GetAsync, known, today, l =>
            {
                store.Save(l);
                saved.Add(l.Key);
            }));
            if (seen.Count == 0) throw new InvalidOperationException("催しを 1 件も読めませんでした");
            var unread = seen.Count(k => !saved.Contains(k) && !known.ContainsKey(k));
            // 急に減ったときは読み取りが壊れたかもしれないので、消えた印を付けない。
            // いつもの件数は減ったほうへも少しずつ寄せ、本当に減ったのなら何日かで元の扱いに戻す
            var few = seen.Count < state.Usual / 2;
            if (!few) store.MarkGone(source.Id, seen, today);
            state = state with
            {
                OkAt = time.GetUtcNow(),
                Count = seen.Count,
                Usual = state.Usual == 0 ? seen.Count : (state.Usual * 6 + seen.Count) / 7,
                Failures = 0,
                Refused = 0,
                Error = few ? $"いつもの {state.Usual:0} 件の半分より少なくなりました" : unread > 0 ? $"{unread} 件の詳細を読めませんでした" : null,
            };
            log.LogInformation("{Source}: {Count} 件 {Error}", source.Id, seen.Count, state.Error);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            var refused = ex is HttpRequestException { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests };
            state = state with { Failures = state.Failures + 1, Refused = refused ? state.Refused + 1 : 0, Error = ex.Message };
            log.LogWarning(ex, "{Source} を取れませんでした ({Days} 日続き)", source.Id, state.Failures);
        }
        store.SetState(source.Id, state);
    }
}
