namespace Ennichi;

/// <summary>htmx の要求 (画面の入れ替え) では済まないときに、ブラウザで開き直させる</summary>
public static class Htmx
{
    public static bool Is(HttpRequest req) => req.Headers["HX-Request"] == "true";

    public static void Reopen(HttpContext http, Config config)
    {
        // no-store: 空の応答を、戻ったときにブラウザが画面として使わないように
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers["HX-Redirect"] = config.Origin + http.Request.Path.ToUriComponent() + http.Request.QueryString.ToUriComponent();
    }

    /// <summary>開いたままの画面の htmx が古ければ、開き直させる</summary>
    public static void UseHtmx(this WebApplication app, Config config) =>
        app.Use((http, next) =>
        {
            if (!HttpMethods.IsGet(http.Request.Method) || !Is(http.Request) || http.Request.Headers["HX-Version"] == (Assets.Url("htmx.js") ?? "")) return next(http);
            Reopen(http, config);
            return Task.CompletedTask;
        });
}
