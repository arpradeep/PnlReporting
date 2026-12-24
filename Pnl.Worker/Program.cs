using Pnl.Infrastructure;
using Pnl.Worker;
var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddPnlInfrastructure(builder.Configuration);
builder.Services.AddHostedService<QueueConsumer>();
builder.Services.AddHostedService<LocalCsvFolderWatcher>();
await builder.Build().RunAsync();
