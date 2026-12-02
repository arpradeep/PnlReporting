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
        var factory = new ConnectionFactory { HostName = config["RabbitMQ:Host"] ?? "localhost" };
        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();
        var queue = config["RabbitMQ:Queue"] ?? "pnl.records"; channel.QueueDeclare(queue, true, false, false);
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(record));
        channel.BasicPublish("", queue, null, body); return Task.CompletedTask;
    }
}


