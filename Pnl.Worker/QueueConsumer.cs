using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Pnl.Application;
using Pnl.Domain;
using Pnl.Infrastructure;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;
namespace Pnl.Worker;

public sealed class QueueConsumer(IServiceScopeFactory scopes, IConfiguration config, ILogger<QueueConsumer> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = config["RabbitMQ:Host"] ?? "localhost", Port = config.GetValue("RabbitMQ:Port", 5672), UserName = config["RabbitMQ:UserName"] ?? "guest", Password = config["RabbitMQ:Password"] ?? "guest", DispatchConsumersAsync = false };
        var connection = factory.CreateConnection();
        var channel = connection.CreateModel(); var queue = config["RabbitMQ:Queue"] ?? "pnl.records";
        channel.QueueDeclare(queue, true, false, false); channel.BasicQos(0, 10, false);
        logger.LogInformation("Connected to RabbitMQ at {Host}:{Port}; consuming queue {Queue}", factory.HostName, factory.Port, queue);
        var consumer = new EventingBasicConsumer(channel);
        consumer.Received += (sender, e) =>
        {
            try
            {
                var input = JsonSerializer.Deserialize<FeedMessage>(Encoding.UTF8.GetString(e.Body.ToArray())) ?? throw new InvalidDataException("Empty queue message");
                using var scope = scopes.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<IPnlProcessor>();
                processor.ProcessAsync(new ExcludedPnl { SourceSystem = input.SourceSystem, AccountNumber = input.AccountNumber, PnlAmount = input.PnlAmount, FeedType = input.FeedType, MessageId = input.MessageId, ReceivedDate = input.ReceivedAtUtc ?? DateTime.UtcNow, BusinessDate = input.BusinessDate ?? DateOnly.FromDateTime(DateTime.UtcNow) }, stoppingToken).GetAwaiter().GetResult();
                channel.BasicAck(e.DeliveryTag, false);
                logger.LogInformation("Processed and acknowledged queue message {MessageId}", input.MessageId);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "PnL queue message failed");
                channel.BasicNack(e.DeliveryTag, false, true);
            }
        }; channel.BasicConsume(queue, false, consumer);
        return Task.Delay(Timeout.Infinite, stoppingToken).ContinueWith(_ => { channel.Close(); connection.Close(); });
    }
}
