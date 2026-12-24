using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Pnl.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter a valid JWT access token."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});
builder.Services.AddPnlInfrastructure(builder.Configuration);
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!))
        };
    });
var app = builder.Build(); using (var scope = app.Services.CreateScope()) 
{ 
    var db = scope.ServiceProvider.GetRequiredService<PnlDbContext>();
    await db.Database.EnsureCreatedAsync(); 
    // EnsureCreated only initializes a new database; it does not evolve an existing one.
    await db.Database.ExecuteSqlRawAsync("""
        IF COL_LENGTH(N'dbo.AspNetUsers', N'RequestedRole') IS NULL
            ALTER TABLE dbo.AspNetUsers ADD RequestedRole nvarchar(max) NOT NULL CONSTRAINT DF_AspNetUsers_RequestedRole DEFAULT N'Viewer' WITH VALUES;
        IF COL_LENGTH(N'dbo.AspNetUsers', N'RoleApproved') IS NULL
            ALTER TABLE dbo.AspNetUsers ADD RoleApproved bit NOT NULL CONSTRAINT DF_AspNetUsers_RoleApproved DEFAULT (1) WITH VALUES;
        IF OBJECT_ID(N'dbo.PnlRecordSequence', N'SO') IS NULL
            EXEC(N'CREATE SEQUENCE dbo.PnlRecordSequence AS bigint START WITH 1 INCREMENT BY 1');
        IF OBJECT_ID(N'dbo.NegativePnL', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.NegativePnL (
                Id bigint NOT NULL CONSTRAINT DF_NegativePnL_Id DEFAULT (NEXT VALUE FOR dbo.PnlRecordSequence) CONSTRAINT PK_NegativePnL PRIMARY KEY,
                SourceSystem nvarchar(100) NOT NULL,
                AccountNumber int NOT NULL,
                PnlAmount int NOT NULL,
                FeedType int NOT NULL,
                BusinessDate date NOT NULL,
                ReceivedDate datetime2 NOT NULL,
                ProcessedDate datetime2 NOT NULL,
                MessageId nvarchar(100) NULL,
                Status int NOT NULL,
                ExclusionReason nvarchar(max) NULL
            );
        END
        """);
    var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>(); 
    foreach (var role in new[] { "Admin", "Operator", "Viewer" }) 
        if (!await roles.RoleExistsAsync(role)) await roles.CreateAsync(new IdentityRole(role)); 
}
app.UseSwagger(); app.UseSwaggerUI(); 
app.UseAuthentication(); app.UseAuthorization(); 
app.MapControllers(); app.Run();


