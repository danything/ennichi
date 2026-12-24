namespace Ennichi.Slices;

/// <param name="Path">ナビのいまいる場所。ログインの外の画面は null でナビを出さない</param>
public sealed record LayoutModel(string Title, string? Path);

/// <param name="Events">一覧に出す催し</param>
/// <param name="Waiting">まだ一度も取れていない掲載サイトの名前。状態 (<see cref="SourceState.FirstRun"/>) ごと</param>
/// <param name="Calendar">カレンダーを見ているときだけ。一覧なら null</param>
public sealed record HomeModel(Filter Filter, DateOnly Today, IReadOnlyList<CarEvent> Events, IReadOnlyList<string> Prefs, ILookup<string, string> Waiting, Calendar? Calendar)
{
    /// <summary>画面に出ていて、押すと詳細がモーダルで開く催し</summary>
    public IEnumerable<CarEvent> Pressable => Calendar is null ? Events : Calendar.Days.SelectMany(d => d.Shown).Concat(Calendar.Picked?.Events ?? []).DistinctBy(e => e.Id);
}

public sealed record SourcesModel(IReadOnlyList<(Source Source, SourceState State)> Sources, DateTimeOffset Now);

public sealed record ReviewModel(IReadOnlyList<Doubt> Doubts);

public sealed record FeedsModel(string Origin, IReadOnlyList<Feed> Feeds);

/// <summary>ナビの行き先</summary>
/// <param name="Icon">24 × 24 の線の SVG の中身 (自分で描いたもの)</param>
public sealed record NavLink(string Href, string Label, string Icon)
{
    public static readonly NavLink[] All =
    [
        new("/", "催し", """<path d="M4 10h16l-2-5H6zM5 10v9h14v-9M10 19v-5h4v5"/>"""),
        new("/review", "確認待ち", """<circle cx="12" cy="12" r="9"/><path d="M8 12l3 3 5-6"/>"""),
        new("/feeds", "購読", """<rect x="4" y="5" width="16" height="15" rx="2"/><path d="M4 10h16M8 3v4M16 3v4"/>"""),
        new("/sources", "情報源", """<path d="M4 7h16M4 12h16M4 17h10"/>"""),
    ];
}
