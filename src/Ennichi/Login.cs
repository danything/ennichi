using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Ennichi;

/// <summary>
/// ログイン (danything/koukan の Login.cs と同じ考え方)。プロトコルは Microsoft の OpenIdConnect に任せ、
/// ここでは誰を通すか (アプリのロール) だけを決める。/healthz、静的ファイル、iCal の購読 URL のほかは、全部ログインが要る
/// </summary>
public static class Login
{
    const string Oidc = "oidc";
    public const string CallbackPath = "/login/callback";

    public static void AddLogin(this IServiceCollection services, Config config)
    {
        // 前段 (Gateway) が https を受けるので、要求が http でも PUBLIC_URL に合わせる
        var secure = config.PublicUrl.Scheme == "https" ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        services.AddAuthentication(o =>
            {
                o.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                o.DefaultChallengeScheme = Oidc;
            })
            .AddCookie(o =>
            {
                o.Cookie.Name = "ennichi";
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.SecurePolicy = secure;
                o.ExpireTimeSpan = TimeSpan.FromDays(30);
            })
            .AddOpenIdConnect(Oidc, o =>
            {
                o.Authority = config.Oidc.Issuer;
                o.ClientId = config.Oidc.ClientId;
                o.ClientSecret = config.Oidc.ClientSecret;
                o.ResponseType = OpenIdConnectResponseType.Code;
                // 戻りはクエリで受ける (form_post は他所からの POST になり、SameSite=Lax のクッキーが付かない)
                o.ResponseMode = OpenIdConnectResponseMode.Query;
                o.CallbackPath = CallbackPath;
                // IdP からのログアウトは受けない (GET だけでログアウトさせられる)
                o.RemoteSignOutPath = default;
                // http の IdP は、手元とテストの偽物 (loopback) だけ
                o.RequireHttpsMetadata = !(Uri.TryCreate(config.Oidc.Issuer, UriKind.Absolute, out var issuer) && issuer.IsLoopback);
                o.MapInboundClaims = false;
                o.DisableTelemetry = true;
                o.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
                o.CorrelationCookie.SameSite = o.NonceCookie.SameSite = SameSiteMode.Lax;
                o.CorrelationCookie.SecurePolicy = o.NonceCookie.SecurePolicy = secure;
                o.Events = new OpenIdConnectEvents
                {
                    OnRedirectToIdentityProvider = async ctx =>
                    {
                        // フォームの送信は、ログインの後に続きができないので IdP へ送らない
                        if (!HttpMethods.IsGet(ctx.Request.Method))
                        {
                            ctx.HandleResponse();
                            await RefuseAsync(ctx.Response, StatusCodes.Status401Unauthorized, "ログインが切れました。画面を開き直してください");
                            return;
                        }
                        // htmx は IdP への転送を追えないので、ブラウザで開き直させる
                        if (Htmx.Is(ctx.Request))
                        {
                            ctx.HandleResponse();
                            Htmx.Reopen(ctx.HttpContext, config);
                            return;
                        }
                        // 戻り先は PUBLIC_URL から組む (Host ヘッダに頼らない)
                        ctx.ProtocolMessage.RedirectUri = config.Origin + CallbackPath;
                    },
                    OnTokenValidated = ctx =>
                    {
                        // ハンドラはコードの引き換えで受けた署名の無い ID トークンも通すので、ここで必ず求める
                        if (string.IsNullOrEmpty(ctx.SecurityToken.RawSignature) || ctx.SecurityToken.Header.Alg != SecurityAlgorithms.RsaSha256)
                            ctx.Fail("署名の無い ID トークンは受けません");
                        else if (!ctx.Principal!.FindAll("roles").Any(c => c.Value == config.Oidc.Role))
                            ctx.Fail($"アプリのロール {config.Oidc.Role} がありません");
                        // クッキーに名前などは持たない
                        else ctx.Principal = new(new ClaimsIdentity([new("sub", ctx.Principal!.FindFirstValue("sub") ?? "")], Oidc));
                        return Task.CompletedTask;
                    },
                    // 理由はログにだけ出す
                    OnRemoteFailure = async ctx =>
                    {
                        ctx.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(Login))
                            .LogWarning("ログインを断りました: {Reason}", LogText.Safe(ctx.Failure?.Message));
                        ctx.HandleResponse();
                        await RefuseAsync(ctx.Response, StatusCodes.Status403Forbidden, "ログインできませんでした (理由はサーバーのログにあります)");
                    },
                };
            });
        services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }

    static Task RefuseAsync(HttpResponse res, int status, string text)
    {
        res.StatusCode = status;
        res.ContentType = "text/plain; charset=utf-8";
        return res.WriteAsync(text);
    }

    /// <summary>IdP の設定と鍵を、起動した後に裏で取っておく (最初に開いた人を待たせない)。取れなければ、ログインへ送るときにまた取る</summary>
    public static void PrefetchLogin(this WebApplication app) => app.Lifetime.ApplicationStarted.Register(() => _ = Task.Run(async () =>
    {
        var stop = app.Lifetime.ApplicationStopping;
        try
        {
            await app.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(Oidc).ConfigurationManager!.GetConfigurationAsync(stop);
        }
        catch (Exception ex) when (!stop.IsCancellationRequested)
        {
            app.Logger.LogWarning("IdP の設定を先に取れませんでした: {Reason}", LogText.Safe(ex.Message));
        }
        catch (Exception)
        {
            // 止めるところ
        }
    }));

    /// <summary>状態を変える要求は、PUBLIC_URL の origin からだけ受ける。Origin が無ければ Sec-Fetch-Site で見る</summary>
    public static void UseSameOrigin(this WebApplication app, Config config) =>
        app.Use((http, next) =>
        {
            var req = http.Request;
            if (HttpMethods.IsGet(req.Method) || HttpMethods.IsHead(req.Method)
                || (req.Headers.Origin.Count > 0 ? req.Headers.Origin == config.Origin : req.Headers["Sec-Fetch-Site"] == "same-origin")) return next(http);
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        });
}
