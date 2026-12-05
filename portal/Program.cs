using System.Threading.RateLimiting;
using AspnetCoreMvcFull.Data;
using AspnetCoreMvcFull.Data.Interceptors;
using AspnetCoreMvcFull.Entities;
using AspnetCoreMvcFull.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Context;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .CreateLogger();

builder.Host.UseSerilog();

// Core Services
builder.Services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
builder.Services.AddScoped<AuditSaveChangesInterceptor>();

// Database Context with Audit Interceptor
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Server=localhost\\SQLEXPRESS;Database=AstraDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True;";

bool useInMemoryDb = string.Equals(builder.Configuration["Astra:Database:UseInMemory"], "true", StringComparison.OrdinalIgnoreCase);

if (!useInMemoryDb && connectionString.Contains("(localdb)", StringComparison.OrdinalIgnoreCase))
{
    var localDbExe = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        "Microsoft SQL Server");
    var hasSqlLocalDb = Directory.Exists(localDbExe) &&
                        Directory.EnumerateFiles(localDbExe, "SqlLocalDB.exe", SearchOption.AllDirectories).Any();

    if (!hasSqlLocalDb)
    {
        useInMemoryDb = true;
        Log.Warning("SQL Server LocalDB runtime was not found on this machine. Automatically falling back to EF Core In-Memory database ('AstraDb') with full seed data.");
    }
}

builder.Services.AddDbContext<ApplicationDbContext>((sp, options) =>
{
    var auditInterceptor = sp.GetRequiredService<AuditSaveChangesInterceptor>();
    if (useInMemoryDb)
    {
        options.UseInMemoryDatabase("AstraDb")
               .AddInterceptors(auditInterceptor);
    }
    else
    {
        options.UseSqlServer(connectionString)
               .AddInterceptors(auditInterceptor);
    }
});

// ASP.NET Core Identity Configuration
builder.Services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
{
    // Password Policy (Strict 12-char complex policy in Staging/Production; dev-friendly in Development)
    if (builder.Environment.IsDevelopment())
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequiredUniqueChars = 4;
    }
    else
    {
        options.Password.RequiredLength = 12;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequiredUniqueChars = 4;
    }

    // Account Lockout Policy (Spec Section 4.1: 5 failed attempts locks for 15 mins)
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;

    // User Requirements
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedAccount = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// Cookie Authentication Configuration
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "Astra.Auth.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.LoginPath = "/Auth/Login";
    options.LogoutPath = "/Auth/Logout";
    options.AccessDeniedPath = "/Auth/AccessDenied";
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
});

// Immediate Security Stamp Validation (Role change / Deactivation terminates session instantly)
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
});

// Authorization: Deny-by-Default Fallback Policy + Role Policies
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.AddPolicy("RequireAdminRole", policy => policy.RequireRole("Admin"));
    options.AddPolicy("RequireManagerRole", policy => policy.RequireRole("Admin", "Manager"));
    options.AddPolicy("RequireViewerRole", policy => policy.RequireRole("Admin", "Manager", "Viewer"));
});

// Application Services
builder.Services.Configure<EmailSettings>(builder.Configuration.GetSection("EmailSettings"));
builder.Services.Configure<AstraThresholdOptions>(builder.Configuration.GetSection("Astra:Thresholds"));
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddHostedService<EmailOutboxRetryWorker>();
builder.Services.AddScoped<IOpenTaskSource, DatabaseOpenTaskSource>();
builder.Services.AddScoped<IProgressTrackingService, ProgressTrackingService>();
builder.Services.AddScoped<IProjectHealthService, ProjectHealthService>();
builder.Services.AddScoped<IReportExportService, ReportExportService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IProjectCodeGenerator, ProjectCodeGenerator>();
builder.Services.AddScoped<IProjectScopingService, ProjectScopingService>();
builder.Services.AddScoped<ITeamAssignmentService, TeamAssignmentService>();
builder.Services.AddScoped<IReassignmentService, ReassignmentService>();

builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
{
    options.TokenLifespan = TimeSpan.FromHours(2);
});

// Rate Limiting for Authentication Endpoints (Brute-Force Protection)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("AuthRateLimit", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

// Health Checks (Liveness & Readiness)
builder.Services.AddHealthChecks();

// Global Anti-Forgery Token Validation on Mutating Requests
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

var app = builder.Build();

// Seed Database and Identity Roles on Startup
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<ApplicationRole>>();
        var auditService = services.GetRequiredService<IAuditService>();
        var logger = services.GetRequiredService<ILogger<Program>>();
        var seedDemoData = app.Environment.IsDevelopment() ||
                           string.Equals(app.Configuration["Astra:SeedDemoData"], "true", StringComparison.OrdinalIgnoreCase);

        await DbInitializer.InitializeAsync(context, userManager, roleManager, app.Configuration, auditService, logger, seedDemoData);
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "An error occurred during database migration/seeding.");
    }
}

// HTTP Request Pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Correlation ID + Security Response Headers Middleware
app.Use(async (context, next) =>
{
    var correlationId = context.Request.Headers["X-Correlation-ID"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(correlationId) || correlationId.Length > 64)
    {
        correlationId = context.TraceIdentifier;
    }

    context.Response.Headers["X-Correlation-ID"] = correlationId;
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline'; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
        "font-src 'self' https://fonts.gstatic.com data:; " +
        "img-src 'self' data: blob:; " +
        "connect-src 'self' ws: wss:; " +
        "frame-ancestors 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self';";

    using (LogContext.PushProperty("CorrelationId", correlationId))
    {
        await next();
    }
});

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboards}/{action=Index}/{id?}");

app.Run();

public partial class Program { }
