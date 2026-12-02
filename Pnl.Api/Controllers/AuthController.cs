using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Pnl.Infrastructure;
namespace Pnl.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(UserManager<AppUser> users, IConfiguration config) : ControllerBase
{
    [HttpPost("register")] 
    public async Task<IActionResult> Register(AuthRegister req) 
    { 
        var user = new AppUser { UserName = req.Email, Email = req.Email, FullName = req.FullName };
        var result = await users.CreateAsync(user, req.Password); 
        if (!result.Succeeded) return BadRequest(result.Errors.Select(x => x.Description)); 
        await users.AddToRoleAsync(user, "Viewer"); 
        return Ok(new { user.Id, user.Email });
    }
    [HttpPost("login")] 
    public async Task<IActionResult> Login(AuthLogin req) 
    { 
        var user = await users.FindByEmailAsync(req.Email);
        if (user is null || !user.IsActive || !await users.CheckPasswordAsync(user, req.Password))
            return Unauthorized();
        var roles = await users.GetRolesAsync(user); 
        var claims = new List<Claim> { new(JwtRegisteredClaimNames.Sub, user.Id), new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Name, user.UserName ?? req.Email), new(JwtRegisteredClaimNames.Email, user.Email ?? req.Email) };
        claims.AddRange(roles.Select(x => new Claim(ClaimTypes.Role, x))); 
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!)); 
        var token = new JwtSecurityToken(config["Jwt:Issuer"], config["Jwt:Audience"], claims, expires: DateTime.UtcNow.AddHours(2), signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)); 
        return Ok(new { accessToken = new JwtSecurityTokenHandler().WriteToken(token), expiresUtc = token.ValidTo }); }
}
public sealed record AuthRegister(string Email, string FullName, string Password); public sealed record AuthLogin(string Email, string Password);
