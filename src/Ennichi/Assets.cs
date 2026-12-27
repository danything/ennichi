using Microsoft.AspNetCore.StaticAssets;

namespace Ennichi;

/// <summary>静的ファイルの、中身のハッシュの入った URL。版が変わると URL も変わるので、ブラウザは長く持てて、開いたままの画面も新しい版に気づける (UseHtmx)</summary>
public static class Assets
{
    static Dictionary<string, string> urls = [];

    /// <summary>MapStaticAssets の後に呼ぶ</summary>
    public static void Load(IEndpointRouteBuilder app) =>
        urls = app.DataSources.SelectMany(s => s.Endpoints).Select(e => e.Metadata.GetMetadata<StaticAssetDescriptor>()).OfType<StaticAssetDescriptor>()
            .Select(d => (Name: d.Properties.FirstOrDefault(p => p.Name == "label")?.Value, d.Route)).Where(a => a.Name is not null)
            .DistinctBy(a => a.Name).ToDictionary(a => a.Name!, a => "/" + a.Route);

    /// <summary>Dockerfile が置くもの (blades.css・htmx.js) は、手元では null</summary>
    public static string? Url(string name) => urls.GetValueOrDefault(name);
}
