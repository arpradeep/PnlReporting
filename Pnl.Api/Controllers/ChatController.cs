using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pnl.Infrastructure;
namespace Pnl.Api.Controllers;

[ApiController]
[Route("api/chat")]
[Authorize]
public sealed class ChatController(PnlDbContext db, UserManager<AppUser> users) : ControllerBase
{
    [HttpGet("users")] 
    public async Task<IActionResult> Users() 
    { 
        var me = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        return Ok(await users.Users.Where(x => x.Id != me && x.IsActive).Select(x => new { x.Id, x.UserName, x.FullName }).ToListAsync());
    }
    [HttpGet("history/{otherUserId}")]
    public async Task<IActionResult> History(string otherUserId, int page = 1) 
    { 
        var me = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (await users.FindByIdAsync(otherUserId) is null)
            return NotFound(); 
        var msgs = await db.ChatMessages.Where(x => (x.SenderUserId == me && x.RecipientUserId == otherUserId) || (x.SenderUserId == otherUserId && x.RecipientUserId == me)).OrderByDescending(x => x.SentAtUtc).Skip((Math.Max(1, page) - 1) * 50).Take(50).OrderBy(x => x.SentAtUtc).ToListAsync();
        var unread = msgs.Where(x => x.RecipientUserId == me && x.ReadAtUtc == null).ToList(); foreach (var m in unread) m.ReadAtUtc = DateTime.UtcNow; if (unread.Count > 0)
            await db.SaveChangesAsync(); 
        return Ok(msgs); }
}
