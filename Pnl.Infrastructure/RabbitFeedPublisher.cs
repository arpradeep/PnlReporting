using Microsoft.Extensions.Configuration;
using System.Text;
using System.Text.Json;
using Pnl.Application;
using Pnl.Domain;
using RabbitMQ.Client;
namespace Pnl.Infrastructure;

public sealed class RabbitFeedPublisher(IConfiguration config) : IFeedPublisher
{
    public Task PublishAsync(PnlRecord record, CancellationToken ct = default)
    {
        var factory = new ConnectionFactory { HostName = config["RabbitMQ:Host"] ?? "localhost", Port = config.GetValue("RabbitMQ:Port", 5672), UserName = config["RabbitMQ:UserName"] ?? "guest", Password = config["RabbitMQ:Password"] ?? "guest" };
        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();
        var queue = config["RabbitMQ:Queue"] ?? "pnl.records"; channel.QueueDeclare(queue, true, false, false);
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new FeedMessage(record.SourceSystem, record.AccountNumber, record.PnlAmount, record.MessageId, record.ReceivedDate, record.BusinessDate, record.FeedType)));
        channel.BasicPublish("", queue, null, body); return Task.CompletedTask;
    }
}


