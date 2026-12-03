using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Pnl.Domain;

namespace Pnl.Web.Hubs;

[Authorize]
public sealed class ChatHub(IHttpClientFactory clients, OnlineUsers onlineUsers) : Hub
{
    public async Task SendPrivate(string recipientUserId, string text)
    {
        var sender = Context.UserIdentifier;
        if (string.IsNullOrWhiteSpace(sender) || string.IsNullOrWhiteSpace(recipientUserId) || string.IsNullOrWhiteSpace(text))
            throw new HubException("Enter a message and recipient.");

        var token = Context.User?.FindFirst("access_token")?.Value;
        if (string.IsNullOrWhiteSpace(token)) throw new HubException("Your session has expired. Please sign in again.");
        var request = new HttpRequestMessage(HttpMethod.Post, "api/chat/send")
        {
            Content = JsonContent.Create(new { RecipientUserId = recipientUserId, Text = text })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await clients.CreateClient("PnlApi").SendAsync(request, Context.ConnectionAborted);
        if (!response.IsSuccessStatusCode) throw new HubException("The API could not send this message.");
        var message = await response.Content.ReadFromJsonAsync<ChatMessage>(cancellationToken: Context.ConnectionAborted)
            ?? throw new HubException("The API returned an invalid message.");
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
