using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pnl.Application;
using Pnl.Domain;
namespace Pnl.Web.Controllers;

[Authorize]
[Route("[controller]/[action]")]
public sealed class ReportsController(IPnlRepository repository) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Validated(string? source, int? account, DateOnly? from, DateOnly? to, int page = 1)
    {
        var query = repository.Query().Where(x => x.Status == PnlStatus.Validated);
        if (!string.IsNullOrWhiteSpace(source)) query = query.Where(x => x.SourceSystem.Contains(source));
        if (account.HasValue) query = query.Where(x => x.AccountNumber == account.Value);
        if (from.HasValue) query = query.Where(x => x.BusinessDate >= from.Value);
        if (to.HasValue) query = query.Where(x => x.BusinessDate <= to.Value);
        return View(await query.OrderByDescending(x => x.ProcessedDate).Skip((Math.Max(1, page) - 1) * 20).Take(20).ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Excluded(string? kind, string? source, int page = 1)
    {
        var query = repository.Query().Where(x => x.Status != PnlStatus.Validated);
        if (kind == "negative") query = query.Where(x => x.PnlAmount < 0);
        if (kind == "zero") query = query.Where(x => x.PnlAmount == 0);
        if (!string.IsNullOrWhiteSpace(source)) query = query.Where(x => x.SourceSystem.Contains(source));
        return View(await query.OrderByDescending(x => x.ProcessedDate).Skip((Math.Max(1, page) - 1) * 20).Take(20).ToListAsync());
    }

    [HttpGet]
    public IActionResult SampleCsv()
    {
        const string csv = "SourceSystem,AccountNumber,PnLAmount\r\nSYSTEM_A,10001,5000\r\nSYSTEM_B,10002,0\r\nSYSTEM_C,10003,-1500\r\n,0,250\r\n";
        return File(System.Text.Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", "PnL-StartOfDay.csv");
    }

    [Authorize(Roles = "Admin,Operator")]
    [HttpGet]
    public IActionResult ManualFeed() => View();

    [Authorize(Roles = "Admin,Operator")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ManualFeed(string? sourceSystem, int accountNumber, int pnlAmount, DateOnly? businessDate, [FromServices] IPnlProcessor processor, CancellationToken ct)
    {
        var saved = await processor.ProcessAsync(new ExcludedPnl
        {
            SourceSystem = sourceSystem?.Trim() ?? "",
            AccountNumber = accountNumber,
            PnlAmount = pnlAmount,
            FeedType = FeedType.Manual,
            BusinessDate = businessDate ?? DateOnly.FromDateTime(DateTime.UtcNow)
        }, ct);
        TempData["Message"] = saved.Status == PnlStatus.Validated
            ? "Manual feed saved as validated PnL."
            : $"Manual feed saved as excluded: {saved.ExclusionReason}.";
        return RedirectToAction(saved.Status == PnlStatus.Validated ? nameof(Validated) : nameof(Excluded));
    }

    [Authorize(Roles = "Admin,Operator")]
    [HttpGet]
    public IActionResult Upload() => View();

    [Authorize(Roles = "Admin,Operator")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(IFormFile? file, [FromServices] IPnlProcessor processor, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            ModelState.AddModelError("", "Choose a CSV or TXT file.");
            return View();
        }

        using var reader = new StreamReader(file.OpenReadStream());
        string? line;
        var row = 0;
        var processed = 0;
        var skipped = 0;
        while ((line = await reader.ReadLineAsync(ct)) is not null)
        {
            row++;
            if (row == 1 && line.Contains("SourceSystem", StringComparison.OrdinalIgnoreCase)) continue;
            var columns = line.Split(',');
            if (columns.Length < 3 || !int.TryParse(columns[1].Trim(), out var account) || !int.TryParse(columns[2].Trim(), out var amount))
            {
                skipped++;
                continue;
            }
            await processor.ProcessAsync(new ExcludedPnl
            {
                SourceSystem = columns[0].Trim(),
                AccountNumber = account,
                PnlAmount = amount,
                FeedType = FeedType.File
            }, ct);
            processed++;
        }

        TempData["Message"] = $"File processed: {processed} records submitted for validation; {skipped} malformed rows skipped.";
        return RedirectToAction(nameof(Validated));
    }
}
