using System.Collections.Concurrent;
namespace Pnl.Web.Hubs;

public sealed class OnlineUsers
{
    private readonly ConcurrentDictionary<string, int> connections = new();
    public bool Connect(string userId) => connections.AddOrUpdate(userId, 1, (_, count) => count + 1) == 1;
    public bool Disconnect(string userId)
    {
        while (connections.TryGetValue(userId, out var count))
        {
            if (count > 1)
            {
                if (connections.TryUpdate(userId, count - 1, count)) return false;
            }
            else if (connections.TryRemove(new KeyValuePair<string, int>(userId, count))) return true;
        }
        return false;
    }
    public bool IsOnline(string userId) => connections.ContainsKey(userId);
}
