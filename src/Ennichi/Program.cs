using Ennichi;

App.Build(Config.From(Environment.GetEnvironmentVariable), b => b.Services.AddSingleton(Fetcher.CreateClient()).AddHostedService<Collector>()).Run();
