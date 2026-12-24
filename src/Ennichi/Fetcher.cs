using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Ennichi;

/// <summary>
/// 掲載サイトの 1 回の取得。robots.txt を先に読み、ページの間は 10 秒か Crawl-delay の長いほうを空ける。
/// 情報源の Home の外と robots.txt の禁止には行かず、転送も追わない
/// </summary>
public sealed partial class Fetcher(HttpClient http, Source source, Func<TimeSpan, CancellationToken, Task> wait, CancellationToken ct)
{
    static readonly TimeSpan MinDelay = TimeSpan.FromSeconds(10);

    Robots? robots;

    public static HttpClient CreateClient(HttpMessageHandler? handler = null)
    {
        var http = new HttpClient(handler ?? new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All })
        {
            Timeout = TimeSpan.FromSeconds(30),
            MaxResponseContentBufferSize = 5_000_000,
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"ennichi/{typeof(Fetcher).Assembly.GetName().Version!.ToString(3)} (+https://github.com/danything/ennichi)");
        return http;
    }

    public async Task<string> GetAsync(string url)
    {
        if (!url.StartsWith(source.Home, StringComparison.Ordinal)) throw new InvalidOperationException($"情報源の外の URL です: {url}");
        robots ??= await ReadRobotsAsync();
        if (!robots.Allows(new Uri(url).PathAndQuery)) throw new InvalidOperationException($"robots.txt が禁じています: {url}");
        await wait(robots.Delay > MinDelay ? robots.Delay : MinDelay, ct);
        using var res = await http.GetAsync(url, ct);
        res.EnsureSuccessStatusCode();
        // 転送は追わないので、3xx もここで失敗にする
        return res.StatusCode == HttpStatusCode.OK ? await ReadAsync(res.Content) : throw new HttpRequestException($"{url} が {(int)res.StatusCode} を返しました", null, res.StatusCode);
    }

    /// <summary>応答に文字コードが無ければ、ページの meta に従う (Shift_JIS のページがある)。知らない名前なら UTF-8 とみなす</summary>
    async Task<string> ReadAsync(HttpContent content)
    {
        var bytes = await content.ReadAsByteArrayAsync(ct);
        var charset = content.Headers.ContentType?.CharSet?.Trim('"') ?? (Charset().Match(Encoding.Latin1.GetString(bytes, 0, Math.Min(bytes.Length, 1024))) is { Success: true } m ? m.Groups[1].Value : "utf-8");
        var encoding = CodePagesEncodingProvider.Instance.GetEncoding(charset) ?? Encoding.UTF8;
        // BOM があれば、それに従って取り除く
        using var reader = new StreamReader(new MemoryStream(bytes), encoding);
        return await reader.ReadToEndAsync(ct);
    }

    [GeneratedRegex("""<meta[^>]*charset=["']?([\w-]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex Charset();

    async Task<Robots> ReadRobotsAsync()
    {
        using var res = await http.GetAsync(new Uri(new Uri(source.Home), "/robots.txt"), ct);
        if (res.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return new("");
        res.EnsureSuccessStatusCode();
        return new(await res.Content.ReadAsStringAsync(ct));
    }
}

/// <summary>robots.txt のうち、ennichi の節 (無ければ * の節) の Allow・Disallow・Crawl-delay</summary>
public sealed class Robots
{
    readonly List<(string Path, bool Allow)> rules = [];

    public TimeSpan Delay { get; }

    public Robots(string text)
    {
        var groups = new List<(List<string> Agents, List<(string Name, string Value)> Lines)>();
        foreach (var line in text.Split('\n'))
        {
            if (line.Split('#')[0].Split(':', 2) is not [var name, var value]) continue;
            (name, value) = (name.Trim().ToLowerInvariant(), value.Trim());
            if (name == "user-agent")
            {
                // 続けて並んだ User-agent は 1 つの節
                if (groups is [] || groups[^1].Lines.Count > 0) groups.Add(([], []));
                groups[^1].Agents.Add(value.ToLowerInvariant());
            }
            else if (groups is not []) groups[^1].Lines.Add((name, value));
        }
        var mine = groups.Where(g => g.Agents.Contains("ennichi")).ToList();
        foreach (var (name, value) in (mine is [] ? groups.Where(g => g.Agents.Contains("*")) : mine).SelectMany(g => g.Lines))
        {
            if (name is "allow" or "disallow" && value != "") rules.Add((value, name == "allow"));
            else if (name == "crawl-delay" && double.TryParse(value, CultureInfo.InvariantCulture, out var s) && s is > 0 and < 3600) Delay = TimeSpan.FromSeconds(s);
        }
    }

    /// <summary>いちばん長く当てはまる規則に従い、同じ長さなら Allow を採る</summary>
    public bool Allows(string path) =>
        rules.Where(r => Matches(r.Path, path)).OrderByDescending(r => r.Path.Length).ThenByDescending(r => r.Allow).Select(r => r.Allow).DefaultIfEmpty(true).First();

    static bool Matches(string rule, string path)
    {
        var parts = rule.TrimEnd('$').Split('*');
        if (!path.StartsWith(parts[0], StringComparison.Ordinal)) return false;
        var at = parts[0].Length;
        foreach (var part in parts.Skip(1))
        {
            var i = path.IndexOf(part, at, StringComparison.Ordinal);
            if (i < 0) return false;
            at = i + part.Length;
        }
        return !rule.EndsWith('$') || at == path.Length || (parts.Length > 1 && path.EndsWith(parts[^1], StringComparison.Ordinal));
    }
}
