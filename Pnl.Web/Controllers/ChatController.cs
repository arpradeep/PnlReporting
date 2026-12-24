using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pnl.Domain;
using Pnl.Web.Hubs;

namespace Pnl.Web.Controllers;

[Authorize]
[Route("[controller]/[action]")]
public sealed class ChatController(IHttpClientFactory clients, OnlineUsers onlineUsers) : Controller
{
    [HttpGet]
    public IActionResult Index() => View();

    [HttpGet]
    public IActionResult VerificationToken()
    {
        var tokens = HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.Antiforgery.IAntiforgery>().GetAndStoreTokens(HttpContext);
        return Json(new { token = tokens.RequestToken });
    }

    [HttpGet]
    public async Task<IActionResult> UsersList(CancellationToken ct)
    {
        using var response = await SendApi(HttpMethod.Get, "api/chat/users", ct);
        if (!response.IsSuccessStatusCode) return StatusCode((int)response.StatusCode);
        var people = await response.Content.ReadFromJsonAsync<List<ChatUserDto>>(cancellationToken: ct) ?? [];
        return Json(people.Select(x => new { x.Id, x.Name, x.Email, x.Unread, Online = onlineUsers.IsOnline(x.Id) }));
    }

    [HttpGet]
    public async Task<IActionResult> History(string userId, int page = 1, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userId)) return NotFound();
        using var response = await SendApi(HttpMethod.Get, $"api/chat/history/{Uri.EscapeDataString(userId)}?page={Math.Max(1, page)}", ct);
        if (!response.IsSuccessStatusCode) return StatusCode((int)response.StatusCode);
        return Content(await response.Content.ReadAsStringAsync(ct), "application/json");
    }

    private async Task<HttpResponseMessage> SendApi(HttpMethod method, string path, CancellationToken ct)
    {
        var request = new HttpRequestMessage(method, path);
        var token = User.FindFirst("access_token")?.Value;
        if (!string.IsNullOrWhiteSpace(token)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await clients.CreateClient("PnlApi").SendAsync(request, ct);
    }

}
