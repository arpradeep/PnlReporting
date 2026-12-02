using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pnl.Infrastructure;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddPnlInfrastructure(builder.Configuration);
builder.Services.AddSignalR();
builder.Services.AddSingleton<Pnl.Web.Hubs.OnlineUsers>();
var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PnlDbContext>();
    await db.Database.EnsureCreatedAsync();
    await db.Database.ExecuteSqlRawAsync("IF OBJECT_ID(N'[ChatMessages]', N'U') IS NULL CREATE TABLE [ChatMessages] ([Id] bigint IDENTITY(1,1) NOT NULL CONSTRAINT [PK_ChatMessages] PRIMARY KEY, [SenderUserId] nvarchar(450) NOT NULL, [RecipientUserId] nvarchar(450) NOT NULL, [Text] nvarchar(4000) NOT NULL, [SentAtUtc] datetime2 NOT NULL, [ReadAtUtc] datetime2 NULL);");

    var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var role in new[] { "Admin", "Operator", "Viewer" })
        if (!await roles.RoleExistsAsync(role))
            await roles.CreateAsync(new IdentityRole(role));
}
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/", (HttpContext context) => Results.Redirect(context.User.Identity?.IsAuthenticated == true ? "/Reports/Validated" : "/Account/Login"));
app.MapControllerRoute(name: "default", pattern: "{controller=Reports}/{action=Validated}/{id?}");
app.MapHub<Pnl.Web.Hubs.ChatHub>("/hubs/chat");
app.Run();





