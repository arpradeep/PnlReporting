using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Pnl.Domain;

namespace Pnl.Web.Controllers;

public class HomeController(IHttpClientFactory clients) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "api/pnl/summary");
            if (User.FindFirstValue("access_token") is { Length: > 0 } token)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await clients.CreateClient("PnlApi").SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
                ViewBag.Summary = await response.Content.ReadFromJsonAsync<HomeSummary>(cancellationToken: ct);
        }
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}

