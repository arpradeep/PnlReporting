using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Pnl.Infrastructure;

namespace Pnl.Web.Controllers;

public class AccountController(
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn) : Controller
{
    [HttpGet]
    public IActionResult Register() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(
        string email,
        string fullName,
        string password,
        string confirmPassword)
    {
        if (password != confirmPassword)
        {
            ModelState.AddModelError(string.Empty, "Passwords do not match.");
            return View();
        }

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            FullName = fullName
        };

        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View();
        }

        await users.AddToRoleAsync(user, "Viewer");
        await signIn.SignInAsync(user, isPersistent: false);

        return RedirectToAction("Validated", "Reports");
    }

    [HttpGet]
    public IActionResult Login() => View();

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string email, string password)
    {
        var result = await signIn.PasswordSignInAsync(
            email,
            password,
            isPersistent: false,
            lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(
                string.Empty,
                "Invalid login or account temporarily locked.");
            return View();
        }

        return RedirectToAction("Validated", "Reports");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }
}
