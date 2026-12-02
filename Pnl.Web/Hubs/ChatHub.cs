using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Pnl.Infrastructure;
namespace Pnl.Web.Hubs;

[Authorize]
public sealed class ChatHub(PnlDbContext db, UserManager<AppUser> users, OnlineUsers onlineUsers) : Hub
{
    public async Task SendPrivate(string recipientUserId, string text)
    {
        var sender = Context.UserIdentifier;
        text = text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(sender) || string.IsNullOrWhiteSpace(text) || text.Length > 4000)
            throw new HubException("Enter a message of 1 to 4000 characters.");
        if (string.IsNullOrWhiteSpace(recipientUserId) || sender == recipientUserId || await users.FindByIdAsync(recipientUserId) is not { IsActive: true })
            throw new HubException("Recipient is unavailable.");
        var message = new ChatMessage { SenderUserId = sender, RecipientUserId = recipientUserId, Text = text };
        db.ChatMessages.Add(message);
        await db.SaveChangesAsync();
        await Clients.User(recipientUserId).SendAsync("ReceivePrivate", new { message.Id, SenderUserId = sender, message.Text, message.SentAtUtc });
        await Clients.Caller.SendAsync("MessageSent", new { message.Id, RecipientUserId = recipientUserId, message.Text, message.SentAtUtc });
    }

    public async Task SetTyping(string recipientUserId, bool isTyping)
    {
        if (Context.UserIdentifier is { } sender && recipientUserId != sender)
            await Clients.User(recipientUserId).SendAsync("TypingChanged", sender, isTyping);
    }

    public override async Task OnConnectedAsync()
    {
        if (Context.UserIdentifier is { } userId && onlineUsers.Connect(userId))
            await Clients.All.SendAsync("PresenceChanged", userId, true);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.UserIdentifier is { } userId && onlineUsers.Disconnect(userId))
            await Clients.All.SendAsync("PresenceChanged", userId, false);
        await base.OnDisconnectedAsync(exception);
    }
}



