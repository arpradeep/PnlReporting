using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pnl.Application;
using Pnl.Domain;
namespace Pnl.Api.Controllers;

[ApiController]
[Route("api/pnl")]
[Authorize(Roles = "Admin,Operator,Viewer")]
public sealed class PnlController(IPnlRepository records, IPnlProcessor processor) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var query = records.Query();
        var validated = await query.CountAsync(x => x.Status == PnlStatus.Validated, ct);
        var excluded = await query.CountAsync(x => x.Status != PnlStatus.Validated && x.PnlAmount >= 0, ct);
        var negative = await query.CountAsync(x => x.PnlAmount < 0, ct);
        return Ok(new { Validated = validated, Excluded = excluded, Negative = negative });
    }

    [HttpGet("validated")] 
    public async Task<IActionResult> Validated(string? source, int? account, DateOnly? from, DateOnly? to, int page = 1) 
    { 
        var q = records.Query().Where(x => x.Status == PnlStatus.Validated); 
        if (!string.IsNullOrWhiteSpace(source)) q = q.Where(x => x.SourceSystem.Contains(source)); 
        if (account.HasValue) q = q.Where(x => x.AccountNumber == account); 
        if (from.HasValue) q = q.Where(x => x.BusinessDate >= from); 
        if (to.HasValue) q = q.Where(x => x.BusinessDate <= to); 
        return Ok(await q.OrderByDescending(x => x.ProcessedDate).Skip((Math.Max(1, page) - 1) * 20).Take(20).ToListAsync()); 
    }
    [HttpGet("excluded")] public async Task<IActionResult> Excluded(string? kind, string? source, int page = 1) 
    { 
        var q = records.Query().Where(x => x.Status != PnlStatus.Validated && x.PnlAmount >= 0);
        if (kind == "zero") q = q.Where(x => x.PnlAmount == 0);
        if (!string.IsNullOrWhiteSpace(source)) q = q.Where(x => x.SourceSystem.Contains(source)); 
        return Ok(await q.OrderByDescending(x => x.ProcessedDate).Skip((Math.Max(1, page) - 1) * 20).Take(20).ToListAsync()); 
    }

    [HttpGet("negative")]
    public async Task<IActionResult> Negative(string? source, int page = 1, CancellationToken ct = default)
    {
        var q = records.Query().Where(x => x.PnlAmount < 0);
        if (!string.IsNullOrWhiteSpace(source)) q = q.Where(x => x.SourceSystem.Contains(source));
        return Ok(await q.OrderByDescending(x => x.ProcessedDate).Skip((Math.Max(1, page) - 1) * 20).Take(20).ToListAsync(ct));
    }

    [HttpPost("manual")]
    [Authorize(Roles = "Admin,Operator,Viewer")]
    public async Task<IActionResult> Manual([FromBody] ManualFeedRequest request, CancellationToken ct)
    {
        var saved = await processor.ProcessAsync(new ExcludedPnl
        {
            SourceSystem = request.SourceSystem?.Trim() ?? "",
            AccountNumber = request.AccountNumber,
            PnlAmount = request.PnlAmount,
            FeedType = request.FeedType,
            BusinessDate = request.BusinessDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
            ReceivedDate = request.MessageDateTime?.ToUniversalTime() ?? DateTime.UtcNow
        }, ct);
        return Ok(saved);
    }
}

