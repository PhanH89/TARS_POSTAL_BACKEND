using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using QuestPDF.Infrastructure;
using System.Text;
using TARS_BACKEND.Data;
using TARS_BACKEND.Models;
using TARS_BACKEND.Services;

var builder = WebApplication.CreateBuilder(args);

QuestPDF.Settings.License = LicenseType.Community;

// Configuration defaults
var configuration = builder.Configuration;
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, ".keys")));
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "TARS Postal System API",
        Version = "v1"
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter JWT Bearer token."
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

// Configure DbContext
var connectionString = configuration.GetConnectionString("DefaultConnection");
var databaseProvider = configuration["Database:Provider"] ?? "SqlServer";
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    if (databaseProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlite(connectionString ?? "Data Source=tars_postal.db");
    }
    else
    {
        options.UseSqlServer(connectionString);
    }
});

builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<IReferenceDataService, ReferenceDataService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IComplaintService, ComplaintService>();
builder.Services.AddScoped<ISlaService, SlaService>();
builder.Services.AddSingleton<InMemorySlaScheduler>();
builder.Services.AddScoped<IShipperService, ShipperService>();
builder.Services.AddSingleton<ISlaScheduler>(sp => sp.GetRequiredService<InMemorySlaScheduler>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<InMemorySlaScheduler>());

// JWT setup - read from configuration or use a development key
var jwtKey = configuration["Jwt:Key"] ?? "very_secret_development_key_change";
var jwtIssuer = configuration["Jwt:Issuer"] ?? "tars.local";
var jwtAudience = configuration["Jwt:Audience"] ?? "tars.local";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1)
    };
});

builder.Services.AddAuthorization();

var app = builder.Build();

// Ensure database is created and seed minimal data
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Database.EnsureCreated();

    if (db.Database.IsSqlServer())
    {
        db.Database.ExecuteSqlRaw("""
            IF OBJECT_ID(N'[InternalMessages]', N'U') IS NULL
            BEGIN
                CREATE TABLE [InternalMessages] (
                    [id] bigint NOT NULL IDENTITY,
                    [sender_id] bigint NOT NULL,
                    [receiver_id] bigint NOT NULL,
                    [content] nvarchar(max) NOT NULL,
                    [is_read] bit NOT NULL DEFAULT CAST(0 AS bit),
                    [created_at] datetime NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    CONSTRAINT [PK_InternalMessages] PRIMARY KEY ([id]),
                    CONSTRAINT [FK_InternalMessages_Users_sender_id] FOREIGN KEY ([sender_id]) REFERENCES [Users] ([id]),
                    CONSTRAINT [FK_InternalMessages_Users_receiver_id] FOREIGN KEY ([receiver_id]) REFERENCES [Users] ([id])
                );
                CREATE INDEX [IX_InternalMessages_Conversation] ON [InternalMessages] ([sender_id], [receiver_id], [created_at]);
            END
            """);
    }

    if (!db.Branches.Any())
    {
        db.Branches.AddRange(
            new Branch { Id = "BR_HCM_01", BranchName = "TARS Ho Chi Minh", PhoneNumber = "0280000001", Province = "Ho Chi Minh", Address = "1 Nguyen Hue, District 1", Pincode = "700000" },
            new Branch { Id = "BR_HAN_01", BranchName = "TARS Ha Noi", PhoneNumber = "0240000001", Province = "Ha Noi", Address = "1 Trang Tien, Hoan Kiem", Pincode = "100000" });
        db.SaveChanges();
    }

    if (!db.PricingRules.Any())
    {
        db.PricingRules.AddRange(
            new PricingRule { FromProvince = "Ho Chi Minh", ToProvince = "Ho Chi Minh", BasePrice = 15000m, BaseWeight = 1m, PricePerKg = 4000m },
            new PricingRule { FromProvince = "Ho Chi Minh", ToProvince = "Ha Noi", BasePrice = 28000m, BaseWeight = 1m, PricePerKg = 7000m },
            new PricingRule { FromProvince = "Ha Noi", ToProvince = "Ho Chi Minh", BasePrice = 28000m, BaseWeight = 1m, PricePerKg = 7000m });
        db.SaveChanges();
    }

    if (!db.Users.Any())
    {
        var hcmBranchId = "BR_HCM_01";
        db.Users.AddRange(
            new User
            {
                FullName = "TARS Admin",
                PhoneNumber = "0900000001",
                Email = "admin@tars.local",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!"),
                Role = UserRoles.Admin,
                BranchId = hcmBranchId
            },
            new User
            {
                FullName = "TARS Shipper",
                PhoneNumber = "0900000002",
                Email = "shipper@tars.local",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Shipper123!"),
                Role = UserRoles.Shipper,
                BranchId = hcmBranchId
            },
            new User
            {
                FullName = "TARS User",
                PhoneNumber = "0900000003",
                Email = "user@tars.local",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("User123!"),
                Role = UserRoles.User,
                BranchId = hcmBranchId
            });
        db.SaveChanges();
    }
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "TARS Postal System API v1");
    });
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
