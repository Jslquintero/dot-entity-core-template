using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Template.Api.Middlewares;
using Template.Services.Accounts;
using Template.Services.Configuration;
using Template.Services.Email;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Hangfire;
using Hangfire.MemoryStorage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Serilog;
using Template.Api.Configuration;
using Template.Api.Services;
using Template.Api.Utils;
using Template.Data;
using Template.Data.Repository;
using Template.Model.Entities;
using Template.Services;
using Template.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);
    // Environment variables and command-line arguments take precedence over local settings.
    builder.Configuration.AddEnvironmentVariables().AddCommandLine(args);
}
builder.Host.UseSerilog((context, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration).WriteTo.Console());

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection for PostgreSQL.");
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
builder.Services.AddScoped<IUserServices, UserServices>();
builder.Services.AddScoped<IRoleServices, RoleServices>();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<IUserAccountService, UserAccountService>();
builder.Services.AddScoped<IPasswordService, PasswordService>();
builder.Services.AddScoped<IIdentitySeeder, IdentitySeeder>();
builder.Services.AddScoped<IEmailService, SmtpEmailService>();
builder.Services.AddScoped<PasswordResetDispatcher>();
builder.Services.Configure<SeedOptions>(builder.Configuration.GetSection("Seed"));
builder.Services.AddExceptionHandler<AccountExceptionHandler>();

var recovery = builder.Configuration.GetSection("PasswordRecovery").Get<PasswordRecoveryOptions>() ?? new();
builder.Services.AddOptions<PasswordRecoveryOptions>().BindConfiguration("PasswordRecovery")
    .ValidateDataAnnotations()
    .Validate(options => !options.Enabled || (Uri.TryCreate(options.ResetUrl, UriKind.Absolute, out var uri) &&
        string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Fragment) &&
        (uri.Scheme == "https" || (builder.Environment.IsDevelopment() && uri.Scheme == "http" && uri.IsLoopback))),
        "PasswordRecovery:ResetUrl must be a trusted HTTPS frontend URL (localhost HTTP allowed in Development).")
    .ValidateOnStart();
builder.Services.AddOptions<EmailOptions>().BindConfiguration("Email").ValidateDataAnnotations()
    .Validate(options => options.Security is "StartTls" or "SslOnConnect" ||
        (builder.Environment.IsDevelopment() && options.Security == "None"), "Email:Security must require TLS outside Development.")
    .ValidateOnStart();
builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
    options.TokenLifespan = TimeSpan.FromMinutes(recovery.TokenLifetimeMinutes));
var protection = builder.Services.AddDataProtection().SetApplicationName("Template.Api");
var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(keysPath))
{
    var directory = Directory.CreateDirectory(Path.GetFullPath(keysPath, builder.Environment.ContentRootPath));
    protection.PersistKeysToFileSystem(directory);
}
else if (recovery.Enabled && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException("Configure persistent DataProtection:KeysPath for recovery tokens.");
if (recovery.Enabled && builder.Configuration.GetValue("PasswordRecovery:ProcessQueue", true))
    builder.Services.AddHostedService<PasswordResetWorker>();

builder.Services.AddIdentityCore<User>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 12;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddRoles<Role>().AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager().AddDefaultTokenProviders();

builder.Services.AddOptions<JwtOptions>()
    .BindConfiguration(JwtOptions.SectionName).ValidateDataAnnotations()
    .Validate(options => options.HasStrongKey(), "Jwt:Key must contain at least 32 UTF-8 bytes.")
    .ValidateOnStart();
var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new();
if (!jwt.HasStrongKey())
    throw new InvalidOperationException("Configure Jwt:Key with at least 32 UTF-8 bytes using secrets or environment variables.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
        ValidateIssuer = true,
        ValidIssuer = jwt.Issuer,
        ValidateAudience = true,
        ValidAudience = jwt.Audience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var userManager = context.HttpContext.RequestServices.GetRequiredService<UserManager<User>>();
            var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var user = userId is null ? null : await userManager.FindByIdAsync(userId);
            // Database validation makes logout, password changes and deactivation revoke existing tokens.
            if (user is null || !user.IsActive ||
                context.Principal?.FindFirstValue(JwtOptions.SecurityStampClaim) != user.SecurityStamp)
                context.Fail("The session is no longer valid.");
        }
    };
});
builder.Services.AddAuthorization();
builder.Services.AddControllers();
builder.Services.AddAutoMapper(typeof(AutoMapping));
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Template API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
{
    var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    if (origins.Length > 0)
        policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
}));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("recovery", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(15), QueueLimit = 0 }));
    options.AddPolicy("password", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
});
builder.Services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>();

// Memory storage is explicitly opt-in and development-only. Production jobs need durable storage.
var hangfireEnabled = builder.Configuration.GetValue<bool>("Hangfire:Enabled");
if (hangfireEnabled)
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Configure durable Hangfire storage before enabling jobs outside Development.");
    builder.Services.AddHangfire(configuration => configuration.UseMemoryStorage());
    builder.Services.AddHangfireServer();
}

var app = builder.Build();
app.UseExceptionHandler();
app.UseSerilogRequestLogging();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
        foreach (var address in addresses)
            app.Logger.LogInformation("Swagger UI: {SwaggerUrl}", $"{address.TrimEnd('/')}/swagger");
    });
}
if (builder.Configuration.GetValue<bool>("HttpsRedirection:Enabled"))
    app.UseHttpsRedirection();
app.UseRouting();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
if (hangfireEnabled)
    app.UseHangfireDashboard(); // Hangfire's default dashboard filter allows local requests only.
app.MapHealthChecks("/healthz");
app.MapControllers();

await DatabaseInitializer.InitializeAsync(app.Services, app.Configuration);
await app.RunAsync();

public partial class Program;
