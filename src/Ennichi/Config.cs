namespace Ennichi;

/// <param name="Role">通すアプリのロール。ID トークンの roles にこの値がある人だけ入れる</param>
public sealed record OidcConfig(string Issuer, string ClientId, string ClientSecret, string Role);

/// <summary>環境変数から読む設定 (README の「環境変数」)。足りなければ起動しない</summary>
/// <param name="PublicUrl">外から見た origin。OIDC の戻り先、クッキーの Secure、購読 URL、Origin の確認に使う</param>
public sealed record Config(string Urls, Uri PublicUrl, string DbPath, OidcConfig Oidc)
{
    public string Origin => PublicUrl.GetLeftPart(UriPartial.Authority);

    public static Config From(Func<string, string?> env)
    {
        string? Get(string name) => env(name) is { Length: > 0 } v ? v : null;
        var missing = new[] { "PUBLIC_URL", "OIDC_ISSUER", "OIDC_CLIENT_ID", "OIDC_CLIENT_SECRET" }.Where(n => Get(n) is null).ToList();
        if (missing.Count > 0) throw new InvalidOperationException($"環境変数が足りません: {string.Join(", ", missing)}");
        if (!Uri.TryCreate(Get("PUBLIC_URL"), UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https") || url.PathAndQuery != "/")
            throw new InvalidOperationException($"PUBLIC_URL が http(s) の origin (パスなし) ではありません: {Get("PUBLIC_URL")}");
        return new($"http://*:{Get("PORT") ?? "8080"}", url, Get("DB_PATH") ?? "data/ennichi.db",
            new(Get("OIDC_ISSUER")!.TrimEnd('/'), Get("OIDC_CLIENT_ID")!, Get("OIDC_CLIENT_SECRET")!, Get("OIDC_ROLE") ?? "user"));
    }
}
