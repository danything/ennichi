using System.Text.RegularExpressions;

namespace Ennichi;

/// <summary>掲載をまとめた催し 1 件</summary>
/// <param name="Id">中の掲載でいちばん小さい番号。掲載が増えても変わらない</param>
/// <param name="Listings">値を採る順</param>
public sealed record CarEvent(long Id, IReadOnlyList<Listing> Listings)
{
    T? First<T>(Func<Listing, T?> get) => Listings.Select(get).FirstOrDefault(v => v is not null);

    public string Name => Listings[0].Name;
    public DateOnly Start => Listings[0].Start;
    public DateOnly End => Listings[0].End;
    public DateOnly[] Reserve => [.. Listings.SelectMany(l => l.Reserve).Distinct().Order()];
    public string? Pref => First(l => l.Pref);
    public string? Venue => First(l => l.Venue);
    public string? Address => First(l => l.Address);
    /// <summary>会場。分からなければ市</summary>
    public string? Where => Venue ?? Text.City(Address);
    public string? Hours => First(l => l.Hours);
    public string? Fee => First(l => l.Fee);
    public DateTimeOffset ChangedAt => Listings.Max(l => l.ChangedAt);
    public string[] Genres => Own is [] ? Inherited : Own;
    string[] Own { get; } = [.. Genre.All.Where(g => Listings.Any(l => l.Genres.Contains(g)))];
    /// <summary>掲載から決まらないときに使う、別の回のジャンル</summary>
    public string[] Inherited { get; init; } = [];
    public bool Gone => Listings.All(l => l.Gone);

    /// <summary>中止・延期の印。公式の掲載に出たものだけを言い切る。どこにも出ていなければ null</summary>
    public string? Mark
    {
        get
        {
            var status = Listings.Max(l => l.Status);
            if (status == Status.Scheduled) return null;
            var sure = Listings.Any(l => l.Status == status && Sources.Get(l.Source).Official);
            return (status == Status.Cancelled ? "中止" : "延期") + (sure ? "" : "かも");
        }
    }
}

/// <summary>同じ催しかを人が決めた結果</summary>
public sealed record Decision(long A, long B, bool Same);

/// <summary>同じ催しかが規則で決まらない組</summary>
public sealed record Doubt(Listing A, Listing B);

public static class Merge
{
    enum Verdict { Different, Doubt, Same }

    /// <summary>掲載を催しにまとめる (docs/design.md の「まとめる」)。DB には持たず、見るたびに計算する</summary>
    public static (List<CarEvent> Events, List<Doubt> Doubts) Run(IReadOnlyCollection<Listing> listings, IReadOnlyCollection<Decision> decisions)
    {
        listings = [.. listings.Select(l => l.Pref is null ? l with { Pref = Guess(l, listings) } : l)];
        var group = listings.ToDictionary(l => l.Id, l => new List<Listing> { l });
        void Join(Listing a, Listing b)
        {
            var (to, from) = (group[a.Id], group[b.Id]);
            if (to == from) return;
            to.AddRange(from);
            foreach (var l in from) group[l.Id] = to;
        }
        var byId = listings.ToDictionary(l => l.Id);
        foreach (var d in decisions.Where(d => d.Same))
            if (byId.TryGetValue(d.A, out var a) && byId.TryGetValue(d.B, out var b)) Join(a, b);

        var apart = decisions.Where(d => !d.Same).SelectMany(d => new[] { (d.A, d.B), (d.B, d.A) }).ToHashSet();
        bool Apart(Listing a, Listing b) => group[a.Id].Any(x => group[b.Id].Any(y => apart.Contains((x.Id, y.Id))));
        // 同じ掲載サイトに今も別々に載っているものは、別の催し
        bool Conflict(Listing a, Listing b) => group[a.Id].Any(x => group[b.Id].Any(y => x.Source == y.Source && !x.Gone && !y.Gone));

        var pairs = (from p in Overlaps(listings)
                     let a = p.A
                     let b = p.B
                     let c = Compare(a, b)
                     where c.Verdict != Verdict.Different
                     orderby c.Score descending, a.Id, b.Id
                     select (A: a, B: b, c.Verdict)).ToList();
        foreach (var (a, b, verdict) in pairs)
            if (verdict == Verdict.Same && !Apart(a, b) && !Conflict(a, b)) Join(a, b);

        // 催しの組ごとに 1 つだけ聞く
        var asked = new HashSet<(long, long)>();
        var doubts = pairs.Where(p => group[p.A.Id] != group[p.B.Id] && !Apart(p.A, p.B) && !Conflict(p.A, p.B))
            .Where(p => asked.Add((group[p.A.Id].Min(l => l.Id), group[p.B.Id].Min(l => l.Id)))).Select(p => new Doubt(p.A, p.B)).ToList();
        var events = group.Values.Distinct()
            .Select(g => new CarEvent(g.Min(l => l.Id), [.. g.OrderBy(l => l.Gone).ThenBy(l => Array.IndexOf(Sources.All, Sources.Get(l.Source))).ThenByDescending(l => l.Id)]))
            .OrderBy(e => e.Start).ThenBy(e => Text.PrefOrder(e.Pref)).ThenBy(e => e.Id).ToList();
        var known = events.Where(e => e.Genres is not [] && Series(e).Name != "").ToLookup(Series);
        return ([.. events.Select(e => e.Genres is [] && known[Series(e)].FirstOrDefault() is { } other ? e with { Inherited = other.Genres } : e)], doubts);
    }

    /// <summary>県と、回数や年を除いた名前が同じなら、同じ催しの別の回</summary>
    static (string? Pref, string Name) Series(CarEvent e) => (e.Pref, Similarity.Normalize(e.Name));

    /// <summary>県の書いていない掲載の県。会場と同じ地名の出てくるほかの掲載が、みな同じ県ならその県</summary>
    static string? Guess(Listing l, IReadOnlyCollection<Listing> all) => l.Venue is { Length: >= 3 } v
        && all.Where(o => o.Pref is not null && $"{o.Name}\n{o.Venue}\n{o.Address}".Contains(v, StringComparison.Ordinal)).Select(o => o.Pref).Distinct().ToList() is [var pref] ? pref : null;

    /// <summary>日の重なりうる組 (番号の小さいほうが A)。全部の組を比べると、掲載が増えたときに遅い</summary>
    static IEnumerable<(Listing A, Listing B)> Overlaps(IEnumerable<Listing> listings)
    {
        var spans = listings.Select(l => (Listing: l, From: Days(l).Min(d => d.From), To: Days(l).Max(d => d.To))).OrderBy(s => s.From).ToList();
        for (var i = 0; i < spans.Count; i++)
            for (var j = i + 1; j < spans.Count && spans[j].From <= spans[i].To; j++)
            {
                var (a, b) = (spans[i].Listing, spans[j].Listing);
                yield return a.Id < b.Id ? (a, b) : (b, a);
            }
    }

    static (Verdict Verdict, double Score) Compare(Listing a, Listing b)
    {
        if (!Days(a).Any(x => Days(b).Any(y => x.From <= y.To && y.From <= x.To))) return default;
        var place = Near(a, b);
        if (place is false) return default;
        var name = Similarity.Of(a.Name, b.Name);
        // 会場が分からないか似ていなくても、市が同じで名前が似ているか、県と名前が同じなら同じ催し
        var near = place ?? (name >= 0.6 && SameCity(a, b) || SameName(a, b, name) ? true : null);
        var verdict = (near, name) switch
        {
            (true, >= 0.6) => Verdict.Same,
            (true, _) when Similarity.Common(a.Name, b.Name) >= 7 => Verdict.Same,
            (true, >= 0.3) or (null, >= 0.6) => Verdict.Doubt,
            _ => Verdict.Different,
        };
        return (verdict, name);
    }

    static IEnumerable<(DateOnly From, DateOnly To)> Days(Listing l) =>
        [(l.Start, l.End), .. l.Reserve.Select(d => (d, d)), .. l.Before is { } b ? [(b, b)] : Array.Empty<(DateOnly, DateOnly)>()];

    /// <summary>県が違わず、名前が同じか、県も同じで長い名前がほとんど同じ</summary>
    static bool SameName(Listing a, Listing b, double name)
    {
        var length = Math.Min(Similarity.Normalize(a.Name).Length, Similarity.Normalize(b.Name).Length);
        return a.Pref is null || b.Pref is null ? name == 1 && length >= 6 : a.Pref == b.Pref && (name == 1 && length >= 3 || name >= 0.8 && length >= 7);
    }

    static bool SameCity(Listing a, Listing b) => a.Pref is not null && a.Pref == b.Pref && a.Address is { } x && b.Address is { } y
        && (Text.City(x) is { } cx && y.Contains(cx, StringComparison.Ordinal) || Text.City(y) is { } cy && x.Contains(cy, StringComparison.Ordinal));

    /// <summary>会場が近いか。どちらかの会場が分からなければ null</summary>
    static bool? Near(Listing a, Listing b)
    {
        if (a is { Lat: { } lat1, Lng: { } lng1 } && b is { Lat: { } lat2, Lng: { } lng2 })
        {
            var (x, y) = ((lng2 - lng1) * Math.Cos((lat1 + lat2) / 2 * Math.PI / 180), lat2 - lat1);
            return Math.Sqrt(x * x + y * y) * 111.2 <= 1;
        }
        if (a.Pref is not null && b.Pref is not null && a.Pref != b.Pref) return false;
        if (a.Pref is null || b.Pref is null || (a.Venue ?? a.Address) is not { } va || (b.Venue ?? b.Address) is not { } vb) return null;
        // 会場の書き方は掲載元で違うので、似ていなければ「分からない」にする
        return Similarity.Of(va, vb) >= 0.5 ? true : null;
    }
}

/// <summary>名前の似かた</summary>
public static partial class Similarity
{
    /// <summary>年・月・回数・記号と、大文字と小文字の違いを除き、英語でも書かれる名前を日本語にそろえる。掲載の Key にも使うので、変えると載り直しになる</summary>
    public static string Normalize(string s) => Noise().Replace(Text.Narrow(s).ToLowerInvariant(), "")
        .Replace("tokyoautosalon", "東京オートサロン", StringComparison.Ordinal).Replace("crossfive", "クロスファイブ", StringComparison.Ordinal);

    /// <summary>比べるときだけ、かなの書き方もそろえる</summary>
    static string Fold(string s) => Normalize(s).Replace('ぇ', 'え').Replace("まつり", "祭り", StringComparison.Ordinal);

    /// <summary>0 (違う) から 1 (同じ) まで。片方がもう片方を含めば 0.99、ほかは 2 文字ずつの重なりで比べる</summary>
    public static double Of(string a, string b)
    {
        (a, b) = (Fold(a), Fold(b));
        if (a == "" || b == "") return 0;
        if (a == b) return 1;
        var (shorter, longer) = a.Length < b.Length ? (a, b) : (b, a);
        if (shorter.Length >= 4 && longer.Contains(shorter, StringComparison.Ordinal)) return 0.99;
        var (x, y) = (Pairs(a), Pairs(b));
        return x.Count + y.Count == 0 ? 0 : 2.0 * x.Intersect(y).Count() / (x.Count + y.Count);
    }

    /// <summary>続けて同じ文字の、いちばん長い数</summary>
    public static int Common(string a, string b)
    {
        (a, b) = (Fold(a), Fold(b));
        var best = 0;
        for (var i = 0; i < a.Length; i++)
            while (i + best < a.Length && b.Contains(a.Substring(i, best + 1), StringComparison.Ordinal)) best++;
        return best;
    }

    static HashSet<string> Pairs(string s) => [.. Enumerable.Range(0, Math.Max(0, s.Length - 1)).Select(i => s.Substring(i, 2))];

    [GeneratedRegex(@"20\d\d年?|\d{1,2}月|第\d+回|[\s\p{P}\p{S}]")]
    private static partial Regex Noise();
}
