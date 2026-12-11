using Microsoft.EntityFrameworkCore;
using ScheduleCentral.Data;
using Microsoft.AspNetCore.Identity;
using ScheduleCentral.Models;
using ScheduleCentral.Services;
using Microsoft.AspNetCore.Identity.UI.Services;
using System.Threading.RateLimiting;
using Microsoft.OpenApi.Models;
using System.Reflection;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ScheduleCentral Public & Operations API",
        Version = "v1",
        Description = "Multi-tenant academic scheduling public endpoints and background timetable solver status API."
    });

    options.DocInclusionPredicate((_, apiDesc) =>
        apiDesc.ActionDescriptor is Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor cad
        && cad.ControllerTypeInfo.IsDefined(typeof(Microsoft.AspNetCore.Mvc.ApiControllerAttribute), inherit: true));

    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }
});
// 1. Add the distributed memory cache (required for session state storage)
builder.Services.AddDistributedMemoryCache();

// 2. Configure and add the session service
builder.Services.AddSession(options =>
{
    // Configure session options here:
    options.IdleTimeout = TimeSpan.FromMinutes(30); // Session lasts 30 minutes of inactivity
    options.Cookie.HttpOnly = true;                 // Session cookie should not be accessible via client-side script
    options.Cookie.IsEssential = true;             // Make the session cookie essential
});
builder.Services.AddRazorPages();
builder.Services.AddHttpContextAccessor();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("InstitutionSignUpLimit", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 5,
                QueueLimit = 0,
                Window = TimeSpan.FromMinutes(15)
            }));

    options.AddPolicy("InstitutionAccessLimit", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 15,
                QueueLimit = 0,
                Window = TimeSpan.FromMinutes(1)
            }));

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        string? demoRole = null;
        try
        {
            demoRole = httpContext.Session?.GetString("DemoRole");
        }
        catch (Exception)
        {
        }

        if (!string.IsNullOrEmpty(demoRole))
        {
            return RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.Session?.Id ?? "default",
                factory: partition => new FixedWindowRateLimiterOptions
                {
                    AutoReplenishment = true,
                    PermitLimit = 30,
                    QueueLimit = 0,
                    Window = TimeSpan.FromMinutes(1)
                });
        }
        return RateLimitPartition.GetNoLimiter("NoLimit");
    });
});

// Register Tenant Context, DataSeeder and other services
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
builder.Services.AddSingleton<IPasswordHasher<Institution>, PasswordHasher<Institution>>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddSingleton<IScheduleJobStore, InMemoryScheduleJobStore>();
builder.Services.AddSingleton<ScheduleJobQueue>();
builder.Services.AddSingleton<IScheduleJobQueue>(sp => sp.GetRequiredService<ScheduleJobQueue>());
builder.Services.AddHostedService<ScheduleSolverBackgroundService>();
builder.Services.AddScoped<DataSeeder>();
builder.Services.AddScoped<InstructorService>();
builder.Services.AddScoped<ScheduleSolverService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<ScheduleSubscriptionService>();

builder.Services.AddScoped<DbContextOptions<ApplicationDbContext>>(serviceProvider =>
{
    var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
    var httpContextAccessor = serviceProvider.GetRequiredService<IHttpContextAccessor>();
    var httpContext = httpContextAccessor.HttpContext;

    string? demoRole = null;
    try
    {
        demoRole = httpContext?.Session?.GetString("DemoRole");
    }
    catch (Exception)
    {
    }

    if (!string.IsNullOrEmpty(demoRole))
    {
        var sessionId = httpContext!.Session.Id;
        var conn = ScheduleCentral.Services.DemoDbContextConnectionCache.GetConnection(sessionId);
        optionsBuilder.UseSqlite(conn);
    }
    else
    {
        var config = serviceProvider.GetRequiredService<IConfiguration>();
        var connStr = config.GetConnectionString("DefaultConnection");
        optionsBuilder.UseNpgsql(connStr, npgsqlOptions =>
        {
            // Retry on transient failures (e.g. Render free-tier Postgres going idle)
            npgsqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(10),
                errorCodesToAdd: null);
            npgsqlOptions.CommandTimeout(60);
        });
    }

    return optionsBuilder.Options;
});

builder.Services.AddScoped<ApplicationDbContext>();

builder.Services.AddDefaultIdentity<ApplicationUser>(options => options.SignIn.RequireConfirmedAccount = false)
    .AddRoles<IdentityRole>() // Ensure Roles are enabled
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddClaimsPrincipalFactory<InstitutionClaimsPrincipalFactory>()
    .AddTokenProvider<EmailTokenProvider<ApplicationUser>>("Email")
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.AccessDeniedPath = "/Home/Error/403";
});

// Register the email sender based on environment
if (builder.Environment.IsDevelopment())
{
    // In Development: log emails instead of sending them
    builder.Services.AddSingleton<IEmailSender, DevelopmentEmailSender>();
}
else
{
    // In Production: use the real SMTP email sender
    builder.Services.AddTransient<IEmailSender, EmailSender>();
}

var app = builder.Build();

if (args.Contains("--benchmark-solver", StringComparer.OrdinalIgnoreCase))
{
    var results = await SolverBenchmarkRunner.RunStandardSuiteAsync();
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(results, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    return;
}

// Run Seeding
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var tenantContext = services.GetRequiredService<ITenantContext>();
        tenantContext.BypassTenantFilter = true;
        var context = services.GetRequiredService<ApplicationDbContext>();
        // This creates the tables if they don't exist
        await context.Database.MigrateAsync();

        var seeder = services.GetRequiredService<DataSeeder>();
        await seeder.SeedDataAsync();
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while seeding the database.");
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseExceptionHandler("/Home/Error/500");
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseStatusCodePagesWithReExecute("/Home/Error/{0}");

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "ScheduleCentral API v1");
    options.RoutePrefix = "api-docs";
    options.DocumentTitle = "ScheduleCentral OpenAPI Documentation";
});

app.UseRouting();

app.UseSession();
app.UseRateLimiter();
app.UseMiddleware<ScheduleCentral.Middleware.DemoAuthMiddleware>();

app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
app.MapControllers();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");


app.Run();