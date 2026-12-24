using Microsoft.AspNetCore.Identity;

namespace Pnl.Domain;

public sealed class AppUser : IdentityUser
{
    public string FullName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public string RequestedRole { get; set; } = "Viewer";
    public bool RoleApproved { get; set; } = true;
}
