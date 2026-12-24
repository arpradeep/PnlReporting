using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Pnl.Application;
using Pnl.Domain;
namespace Pnl.Infrastructure;

public sealed class PnlDbContext(DbContextOptions<PnlDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<ValidatedPnl> ValidatedPnl => Set<ValidatedPnl>(); public DbSet<ExcludedPnl> ExcludedPnl => Set<ExcludedPnl>(); public DbSet<NegativePnl> NegativePnl => Set<NegativePnl>(); public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    protected override void OnModelCreating(ModelBuilder b) 
    { 
        base.OnModelCreating(b);
        b.Entity<PnlRecord>().UseTpcMappingStrategy(); b.Entity<PnlRecord>().HasKey(x => x.Id); 
        b.Entity<PnlRecord>().Property(x => x.SourceSystem).HasMaxLength(100).IsRequired(); 
        b.Entity<PnlRecord>().Property(x => x.MessageId).HasMaxLength(100);
        b.Entity<ValidatedPnl>().ToTable("ValidatedPnL"); b.Entity<ExcludedPnl>().ToTable("ExcludedPnL"); b.Entity<NegativePnl>().ToTable("NegativePnL");
        b.Entity<ChatMessage>().Property(x => x.SenderUserId).HasMaxLength(450);
        b.Entity<ChatMessage>().Property(x => x.RecipientUserId).HasMaxLength(450); 
        b.Entity<ChatMessage>().HasIndex(x => x.RecipientUserId).HasDatabaseName("IX_ChatMessages_RecipientUserId"); }
}
public sealed class PnlRepository(PnlDbContext db) : IPnlRepository
{
    public IQueryable<PnlRecord> Query() => db.Set<PnlRecord>().AsNoTracking();
    public async Task<PnlRecord> SaveAsync(PnlRecord r, CancellationToken ct = default) 
    { 
        if (!string.IsNullOrWhiteSpace(r.MessageId)) 
        {
            var existing = await db.Set<PnlRecord>().AsNoTracking().FirstOrDefaultAsync(x => x.MessageId == r.MessageId, ct); 
            if (existing is not null)
                return existing;
        }
        if (r is ValidatedPnl v) db.ValidatedPnl.Add(v);
        else if (r is NegativePnl n) db.NegativePnl.Add(n);
        else db.ExcludedPnl.Add((ExcludedPnl)r);
        await db.SaveChangesAsync(ct); return r; 
    }
}
public static class ServiceRegistration
{
    public static IServiceCollection AddPnlInfrastructure(this IServiceCollection s, IConfiguration c) 
    { 
        s.AddDbContext<PnlDbContext>(o => o.UseSqlServer(c.GetConnectionString("Pnl"))); 
        s.AddIdentity<AppUser, IdentityRole>(o => { o.User.RequireUniqueEmail = true; o.Password.RequiredLength = 10; }).AddEntityFrameworkStores<PnlDbContext>().AddDefaultTokenProviders();
        s.AddScoped<IPnlRepository, PnlRepository>(); 
        s.AddSingleton<IFeedPublisher, RabbitFeedPublisher>();
        s.AddScoped<PnlRules>(); 
        s.AddScoped<IPnlProcessor, PnlProcessor>(); 
        return s; 
    }
}





