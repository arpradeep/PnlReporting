using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pnl.Domain;

namespace Pnl.Web.Controllers;

[Authorize]
[Route("[controller]/[action]")]
public sealed class ReportsController(IHttpClientFactory clients) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Validated(string? source, int? account, DateOnly? from, DateOnly? to, int page = 1, CancellationToken ct = default)
    {
        var url = $"api/pnl/validated?source={Uri.EscapeDataString(source ?? "")}&account={account}&from={from}&to={to}&page={Math.Max(1, page)}";
        using var response = await SendApi(HttpMethod.Get, url, ct);
        if (!response.IsSuccessStatusCode) return ApiError(response, "Could not load validated records.");
        var records = await response.Content.ReadFromJsonAsync<List<ValidatedPnl>>(cancellationToken: ct) ?? [];
        return View(records.Cast<PnlRecord>().ToList());
    }

    [HttpGet]
    public async Task<IActionResult> Excluded(string? kind, string? source, int page = 1, CancellationToken ct = default)
    {
        var url = $"api/pnl/excluded?kind={Uri.EscapeDataString(kind ?? "")}&source={Uri.EscapeDataString(source ?? "")}&page={Math.Max(1, page)}";
        using var response = await SendApi(HttpMethod.Get, url, ct);
        if (!response.IsSuccessStatusCode) return ApiError(response, "Could not load excluded records.");
        var records = await response.Content.ReadFromJsonAsync<List<ExcludedPnl>>(cancellationToken: ct) ?? [];
        return View(records.Cast<PnlRecord>().ToList());
    }

    [HttpGet]
    public async Task<IActionResult> Negative(string? source, int page = 1, CancellationToken ct = default)
    {
        var url = $"api/pnl/negative?source={Uri.EscapeDataString(source ?? "")}&page={Math.Max(1, page)}";
        using var response = await SendApi(HttpMethod.Get, url, ct);
        if (!response.IsSuccessStatusCode) return ApiError(response, "Could not load negative PnL records.");
        var records = await response.Content.ReadFromJsonAsync<List<NegativePnl>>(cancellationToken: ct) ?? [];
        return View(records.Cast<PnlRecord>().ToList());
    }

    [HttpGet]
    public IActionResult SampleCsv()
    {
        const string csv = "SourceSystem,AccountNumber,PnLAmount,MessageDateTime\r\nSYSTEM_A,10001,5000,2026-12-24T09:15:00+05:30\r\nSYSTEM_B,10002,0,2026-12-24T09:16:30+05:30\r\nSYSTEM_C,10003,-1500,2026-12-24T09:17:45+05:30\r\n,0,250,2026-12-24T09:18:00+05:30\r\n";
        return File(System.Text.Encoding.UTF8.GetBytes(csv), "text/csv; charset=utf-8", "PnL-StartOfDay.csv");
    }

    [Authorize(Roles = "Admin,Operator")]
    [HttpGet]
    public IActionResult ManualFeed() => View();

    [Authorize(Roles = "Admin,Operator")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ManualFeed(string? sourceSystem, int accountNumber, int pnlAmount, DateOnly? businessDate, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(sourceSystem)) ModelState.AddModelError(nameof(sourceSystem), "Enter the source system.");
        if (accountNumber <= 0) ModelState.AddModelError(nameof(accountNumber), "Account number must be greater than zero.");
        if (!ModelState.IsValid) return View();

        using var response = await SendApi(HttpMethod.Post, "api/pnl/manual", ct, new
        {
            SourceSystem = sourceSystem?.Trim() ?? "",
            AccountNumber = accountNumber,
            PnlAmount = pnlAmount,
            BusinessDate = businessDate ?? DateOnly.FromDateTime(DateTime.UtcNow)
        });
        if (!response.IsSuccessStatusCode) return ApiError(response, "Could not submit the manual feed.");
        var saved = await response.Content.ReadFromJsonAsync<PnlRecord>(cancellationToken: ct);
        TempData["Message"] = saved?.Status == PnlStatus.Validated
            ? "Manual feed saved as validated PnL."
            : $"Manual feed saved as excluded: {saved?.ExclusionReason ?? "validation failed"}.";
        return RedirectToAction(saved?.Status == PnlStatus.Validated ? nameof(Validated) : nameof(Excluded));
    }

    [Authorize(Roles = "Admin,Operator")]
    [HttpGet]
    public IActionResult Upload() => View();

    [Authorize(Roles = "Admin,Operator")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(IFormFile? file, CancellationToken ct)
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

            using var response = await SendApi(HttpMethod.Post, "api/feed/publish", ct, new
            {
                SourceSystem = columns[0].Trim(), AccountNumber = account, PnlAmount = amount,
                MessageId = $"file-{Guid.NewGuid():N}",
                MessageDateTime = columns.Length > 3 && DateTimeOffset.TryParse(columns[3].Trim(), out var timestamp) ? timestamp.UtcDateTime : DateTime.UtcNow
            });
            if (response.IsSuccessStatusCode) processed++;
            else skipped++;
        }

        TempData["Message"] = $"File processed: {processed} records submitted for validation; {skipped} malformed or rejected rows skipped. Zero and negative amounts are retained in their reports.";
        return RedirectToAction(nameof(Validated));
    }

    private async Task<HttpResponseMessage> SendApi(HttpMethod method, string path, CancellationToken ct, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        var token = User.FindFirstValue("access_token");
        if (!string.IsNullOrWhiteSpace(token)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await clients.CreateClient("PnlApi").SendAsync(request, ct);
    }

    private IActionResult ApiError(HttpResponseMessage response, string message)
    {
        TempData["Message"] = message + $" API response: {(int)response.StatusCode}.";
        return RedirectToAction("Index", "Home");
    }
}
