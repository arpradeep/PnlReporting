using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace Pnl.Web.Controllers;

public sealed class AccountController(IHttpClientFactory clients) : Controller
{
    [HttpGet]
    public IActionResult Register() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(string email, string fullName, string password, string confirmPassword, CancellationToken ct)
    {
        if (password != confirmPassword)
        {
            ModelState.AddModelError(string.Empty, "Passwords do not match.");
            return View();
        }

        HttpResponseMessage response;
        try
        {
            var api = clients.CreateClient("PnlApi");
            response = await api.PostAsJsonAsync("api/auth/register", new { Email = email, FullName = fullName, Password = password }, ct);
        }
        catch (HttpRequestException)
        {
            ModelState.AddModelError(string.Empty, "The PnL API is unavailable. Start Pnl.Api and try again.");
            return View();
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var errors = await response.Content.ReadAsStringAsync(ct);
                ModelState.AddModelError(string.Empty, string.IsNullOrWhiteSpace(errors) ? "Registration failed." : errors);
                return View();
            }
        }

        try
        {
            if (await LoginWithApi(email, password, ct)) return RedirectToAction("Validated", "Reports");
        }
        catch (HttpRequestException)
        {
            ModelState.AddModelError(string.Empty, "Registration succeeded, but the PnL API became unavailable. Start Pnl.Api and log in.");
            return View("Login");
        }

        ModelState.AddModelError(string.Empty, "Registration succeeded, but sign in failed. Please log in.");
        return View("Login");
    }

    [HttpGet]
    public IActionResult Login() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string email, string password, CancellationToken ct)
    {
        try
        {
            if (await LoginWithApi(email, password, ct)) return RedirectToAction("Validated", "Reports");
        }
        catch (HttpRequestException)
        {
            ModelState.AddModelError(string.Empty, "The PnL API is unavailable at http://localhost:5081. Start Pnl.Api and try again.");
            return View();
        }

        ModelState.AddModelError(string.Empty, "Invalid login or account temporarily locked.");
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    private async Task<bool> LoginWithApi(string email, string password, CancellationToken ct)
    {
        var api = clients.CreateClient("PnlApi");
        using var response = await api.PostAsJsonAsync("api/auth/login", new { Email = email, Password = password }, ct);
        if (!response.IsSuccessStatusCode) return false;

        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var token = payload.RootElement.GetProperty("accessToken").GetString();
        if (string.IsNullOrWhiteSpace(token)) return false;

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        var claims = jwt.Claims.Where(c => c.Type != "exp" && c.Type != "iss" && c.Type != "aud" && c.Type != "nbf").ToList();
        var nameId = claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value
            ?? claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Sub)?.Value;
        if (nameId is null) return false;
        if (!claims.Any(c => c.Type == ClaimTypes.NameIdentifier)) claims.Add(new Claim(ClaimTypes.NameIdentifier, nameId));
        claims.Add(new Claim("access_token", token));

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme, ClaimTypes.Name, ClaimTypes.Role);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
        return true;
    }
}
