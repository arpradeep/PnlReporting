using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Pnl.Infrastructure;
using Pnl.Web.Hubs;
namespace Pnl.Web.Controllers;

[Authorize]
[Route("[controller]/[action]")]
public sealed class ChatController(PnlDbContext db, UserManager<AppUser> users, IHubContext<ChatHub> hub, Pnl.Web.Hubs.OnlineUsers onlineUsers) : Controller
{
    [HttpGet]
    public IActionResult Index() => View();

    [HttpGet]
    public async Task<IActionResult> UsersList(CancellationToken ct)
    {
        var me = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var people = await users.Users.Where(x => x.Id != me && x.IsActive)
            .OrderBy(x => x.FullName).Select(x => new { x.Id, x.FullName, x.Email }).ToListAsync(ct);
        var unread = await db.ChatMessages.Where(x => x.RecipientUserId == me && x.ReadAtUtc == null)
            .GroupBy(x => x.SenderUserId).Select(g => new { UserId = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.UserId, x => x.Count, ct);
        return Json(people.Select(x => new { x.Id, Name = string.IsNullOrWhiteSpace(x.FullName) ? x.Email : x.FullName, x.Email, Unread = unread.GetValueOrDefault(x.Id), Online = onlineUsers.IsOnline(x.Id) }));
    }

    [HttpGet]
    public async Task<IActionResult> History(string userId, int page = 1, CancellationToken ct = default)
    {
        var me = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        if (string.IsNullOrWhiteSpace(userId) || await users.FindByIdAsync(userId) is null) return NotFound();
        var messages = await db.ChatMessages.Where(x => (x.SenderUserId == me && x.RecipientUserId == userId) || (x.SenderUserId == userId && x.RecipientUserId == me))
            .OrderByDescending(x => x.SentAtUtc).Skip((Math.Max(1, page) - 1) * 50).Take(50).ToListAsync(ct);
        var unread = messages.Where(x => x.RecipientUserId == me && x.ReadAtUtc == null).ToList();
        if (unread.Count > 0)
        {
            var readAt = DateTime.UtcNow;
            foreach (var message in unread) message.ReadAtUtc = readAt;
            await db.SaveChangesAsync(ct);
            await hub.Clients.User(userId).SendAsync("MessagesRead", me, readAt, ct);
        }
        return Json(messages.OrderBy(x => x.SentAtUtc).Select(x => new { x.Id, x.SenderUserId, x.RecipientUserId, x.Text, x.SentAtUtc, x.ReadAtUtc }));
    }
}


