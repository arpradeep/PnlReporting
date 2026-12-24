using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pnl.Application;
using Pnl.Domain;
namespace Pnl.Api.Controllers;

[ApiController]
[Route("api/feed")]
[Authorize(Roles = "Admin,Operator")]
public sealed class FeedController(IFeedPublisher publisher) : ControllerBase
{
    [HttpPost("publish")] 
    public async Task<IActionResult> Publish([FromBody] FeedDto dto, CancellationToken ct) 
    { 
        var record = new ExcludedPnl 
        { 
            SourceSystem = dto.SourceSystem, AccountNumber = dto.AccountNumber, PnlAmount = dto.PnlAmount, FeedType = FeedType.Queue, 
            MessageId = string.IsNullOrWhiteSpace(dto.MessageId) ? Guid.NewGuid().ToString("N") : dto.MessageId,
            ReceivedDate = (dto.MessageDateTime ?? DateTime.UtcNow).ToUniversalTime(),
            BusinessDate = DateOnly.FromDateTime(dto.MessageDateTime ?? DateTime.UtcNow)
        }; 
        await publisher.PublishAsync(record, ct); 
        return Accepted(new { record.MessageId }); }
}
