using Pnl.Infrastructure;
using Pnl.Worker;
var builder = Host.CreateApplicationBuilder(args);
var logFolder = builder.Configuration["Logging:File:Folder"];
if (string.IsNullOrWhiteSpace(logFolder))
    logFolder = Path.Combine(AppContext.BaseDirectory, "logs");
Directory.CreateDirectory(logFolder);
builder.Logging.AddProvider(new DailyFileLoggerProvider(logFolder));
builder.Services.AddPnlInfrastructure(builder.Configuration);
builder.Services.AddHostedService<QueueConsumer>();
builder.Services.AddHostedService<LocalCsvFolderWatcher>();
var app = builder.Build();
var startupLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
startupLogger.LogInformation("PnL Worker starting. Log file folder: {LogFolder}", logFolder);
await app.RunAsync();
