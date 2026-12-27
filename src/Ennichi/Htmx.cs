using System.Diagnostics;

namespace Ennichi;

/// <summary>htmx の要求 (画面の入れ替え) では済まないときに、ブラウザで開き直させる</summary>
public static class Htmx
{
    public static bool Is(HttpRequest req) => req.Headers["HX-Request"] == "true";

    /// <summary>画面を入れ替えるたびに作り直す要素の id。中のリンクが先読みを取り直すので、書き込みの前に読んだ画面が出ない</summary>
    public static string Fresh(string name) => $"{name}-{Stopwatch.GetTimestamp()}";

    public static void Reopen(HttpContext http, Config config)
    {
        // no-store: 空の応答を、戻ったときにブラウザが画面として使わないように
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers["HX-Redirect"] = config.Origin + http.Request.Path.ToUriComponent() + http.Request.QueryString.ToUriComponent();
    }

    /// <summary>
    /// 開いたままの画面の htmx が古ければ、開き直させる。
    /// 画面は戻るとき用に 30 秒だけブラウザに持たせる (持たせたくない画面は、自分で no-store を付ける)。Cookie が替わると使われないので、書き込みのたびに替える (ログアウトでも替わる)
    /// </summary>
    public static void UseHtmx(this WebApplication app, Config config) =>
        app.Use((http, next) =>
        {
            var res = http.Response;
            if (!HttpMethods.IsGet(http.Request.Method))
            {
                res.Cookies.Append("changed", $"{Stopwatch.GetTimestamp()}", new() { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = config.PublicUrl.Scheme == "https" });
                return next(http);
            }
            if (Is(http.Request) && http.Request.Headers["HX-Version"] != (Assets.Url("htmx.js") ?? ""))
            {
                Reopen(http, config);
                return Task.CompletedTask;
            }
            res.OnStarting(() =>
            {
                if (res.Headers.CacheControl.Count > 0 || res.StatusCode == StatusCodes.Status304NotModified) return Task.CompletedTask;
                if (res.StatusCode == StatusCodes.Status200OK && res.ContentType?.StartsWith("text/html", StringComparison.Ordinal) == true)
                {
                    res.Headers.CacheControl = "private, max-age=30";
                    res.Headers.AppendCommaSeparatedValues("Vary", "Cookie");
                }
                // 転送も持たせない。戻るときは古い控えも使われ、ログインし直した後にもう一度 IdP へ送られて失敗する
                else res.Headers.CacheControl = "no-store";
                return Task.CompletedTask;
            });
            return next(http);
        });
}
