using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pnl.Domain;
using Pnl.Infrastructure;

namespace Pnl.Api.Controllers;

[ApiController]
[Route("api/chat")]
[Authorize]
public sealed class ChatController(PnlDbContext db, UserManager<AppUser> users) : ControllerBase
{
    [HttpGet("users")]
    public async Task<IActionResult> Users(CancellationToken ct)
    {
        var me = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var unread = await db.ChatMessages.Where(x => x.RecipientUserId == me && x.ReadAtUtc == null)
            .GroupBy(x => x.SenderUserId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);
        var people = await users.Users.Where(x => x.Id != me && x.IsActive)
            .OrderBy(x => x.FullName)
            .Select(x => new { x.Id, x.FullName, x.Email })
            .ToListAsync(ct);
        return Ok(people.Select(x => new { x.Id, Name = string.IsNullOrWhiteSpace(x.FullName) ? x.Email : x.FullName, x.Email, Unread = unread.GetValueOrDefault(x.Id) }));
    }

    [HttpGet("history/{otherUserId}")]
    public async Task<IActionResult> History(string otherUserId, int page = 1, CancellationToken ct = default)
    {
        var me = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (await users.FindByIdAsync(otherUserId) is null) return NotFound();
        var messages = await db.ChatMessages
            .Where(x => (x.SenderUserId == me && x.RecipientUserId == otherUserId) || (x.SenderUserId == otherUserId && x.RecipientUserId == me))
            .OrderByDescending(x => x.SentAtUtc).Skip((Math.Max(1, page) - 1) * 50).Take(50).ToListAsync(ct);
        var unread = messages.Where(x => x.RecipientUserId == me && x.ReadAtUtc == null).ToList();
        if (unread.Count > 0)
        {
            var readAt = DateTime.UtcNow;
            foreach (var message in unread) message.ReadAtUtc = readAt;
            await db.SaveChangesAsync(ct);
        }
        return Ok(messages.OrderBy(x => x.SentAtUtc));
    }

    [HttpPost("send")]
    public async Task<IActionResult> Send([FromBody] SendMessageRequest request, CancellationToken ct)
    {
        var sender = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var text = request.Text?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(sender) || string.IsNullOrWhiteSpace(text) || text.Length > 4000)
            return BadRequest("Enter a message of 1 to 4000 characters.");
        if (string.IsNullOrWhiteSpace(request.RecipientUserId) || sender == request.RecipientUserId || await users.FindByIdAsync(request.RecipientUserId) is not { IsActive: true })
            return BadRequest("Recipient is unavailable.");
        var message = new ChatMessage { SenderUserId = sender, RecipientUserId = request.RecipientUserId, Text = text };
        db.ChatMessages.Add(message);
        await db.SaveChangesAsync(ct);
        return Ok(message);
    }
}

