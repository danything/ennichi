using Ennichi;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(sp => new Store(Environment.GetEnvironmentVariable("DB_PATH") ?? "data/ennichi.db", sp.GetRequiredService<TimeProvider>()));
builder.Services.AddHostedService(sp => new Collector(sp.GetRequiredService<Store>(), Fetcher.CreateClient(), sp.GetRequiredService<TimeProvider>(), sp.GetRequiredService<ILogger<Collector>>()));
var app = builder.Build();
app.MapGet("/healthz", () => "ok");
app.Run();
