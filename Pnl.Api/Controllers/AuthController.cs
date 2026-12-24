using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Pnl.Domain;
using Pnl.Infrastructure;
namespace Pnl.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(UserManager<AppUser> users, IConfiguration config) : ControllerBase
{
    [HttpPost("register")] 
    public async Task<IActionResult> Register(AuthRegister req) 
    { 
        var role = req.RequestedRole is "Admin" or "Operator" ? req.RequestedRole : "Viewer";
        var elevated = role is "Admin" or "Operator";
        var user = new AppUser { UserName = req.Email, Email = req.Email, FullName = req.FullName, RequestedRole = role, RoleApproved = !elevated };
        var result = await users.CreateAsync(user, req.Password); 
        if (!result.Succeeded) return BadRequest(result.Errors.Select(x => x.Description)); 
        await users.AddToRoleAsync(user, elevated ? "Viewer" : role);
        return Ok(new { user.Id, user.Email, user.RequestedRole, user.RoleApproved, Message = elevated ? "Account created. An administrator must approve the requested role; you can sign in as Viewer meanwhile." : "Account created." });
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

    [HttpGet("role-requests")]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin")]
    public async Task<IActionResult> RoleRequests(CancellationToken ct) => Ok(await users.Users.Where(x => !x.RoleApproved && x.RequestedRole != "Viewer").OrderBy(x => x.Email).Select(x => new { x.Id, x.Email, x.FullName, x.RequestedRole }).ToListAsync(ct));

    [HttpPost("role-requests/{userId}/approve")]
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin")]
    public async Task<IActionResult> ApproveRole(string userId, [FromBody] RoleDecisionRequest request)
    {
        if (request.Role is not ("Admin" or "Operator")) return BadRequest("Only Admin or Operator requests can be approved.");
        var user = await users.FindByIdAsync(userId);
        if (user is null || user.RoleApproved || user.RequestedRole != request.Role) return NotFound("Pending request not found.");
        var result = await users.AddToRoleAsync(user, request.Role);
        if (!result.Succeeded) return BadRequest(result.Errors.Select(x => x.Description));
        user.RoleApproved = true;
        await users.UpdateAsync(user);
        return Ok(new { user.Id, user.Email, user.RequestedRole, user.RoleApproved });
    }
}
