namespace Ennichi.Slices;

public static class Format
{
    public static readonly string[] Days = ["日", "月", "火", "水", "木", "金", "土"];

    /// <summary>「12/27(日)」。<paramref name="today"/> と年が違えば年も出す</summary>
    public static string Day(DateOnly d, DateOnly? today = null) =>
        $"{(today is { } t && t.Year != d.Year ? $"{d.Year}/" : "")}{d.Month}/{d.Day}({Days[(int)d.DayOfWeek]})";

    public static string Month(DateOnly d) => $"{d.Year}年{d.Month}月";

    public static string Range(Listing l) => l.Start == l.End ? $"{l.Start.Year}/{Day(l.Start)}" : $"{l.Start.Year}/{Day(l.Start)}〜{Day(l.End)}";

    public static string Time(DateTimeOffset? t) => t?.ToOffset(TimeSpan.FromHours(9)) is { } j ? $"{Day(DateOnly.FromDateTime(j.DateTime))} {j:HH:mm}" : "まだ";

    /// <summary>絞り込みに並べる短い名前 (「千葉」「東京」)</summary>
    public static string Pref(string pref) => pref is "北海道" or Filter.NoPref ? pref : pref[..^1];

    public static string Place(string? pref, string? venue) => string.Join(' ', new[] { pref, venue }.OfType<string>()) is { Length: > 0 } s ? s : "会場は未定か不明";
}
