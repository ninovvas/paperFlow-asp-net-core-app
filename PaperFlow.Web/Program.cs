using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using PaperFlow.Data;
using PaperFlow.Data.Extensions;
using PaperFlow.Services.Admin;
using PaperFlow.Services.Extensions;
using PaperFlow.Services.Interfaces.Admin;
using PaperFlow.Web.Identity.Seeding;
using PaperFlow.Web.Infrastructure.Email;

var builder = WebApplication.CreateBuilder(args);

// Database
builder.Services.AddApplicationDbContext(builder.Configuration);
builder.Services.AddDatabaseDeveloperPageExceptionFilter();


// Identity
builder.Services
    .AddDefaultIdentity<IdentityUser>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<PowerFlowDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;

    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// Load Identity settings from appsettings.json
builder.Services.Configure<IdentityOptions>(
    builder.Configuration.GetSection("IdentitySettings"));

// Account verification and password recovery emails
builder.Services.AddTransient<IEmailSender, SmtpEmailSender>();

// Application services
builder.Services.AddPaperFlowServices();
builder.Services.AddScoped<IAdminDashboardService, AdminDashboardService>();
builder.Services.AddScoped<IAdminUserService, AdminUserService>();
builder.Services.AddScoped<IResearchSourceManagementService, ResearchSourceManagementService>();
builder.Services.AddMemoryCache();

// SignalR: notify authenticated users when new papers are imported.
builder.Services.AddSignalR();
builder.Services.AddSingleton<
    PaperFlow.Web.Notifications.IPaperImportNotifier,
    PaperFlow.Web.Notifications.SignalRPaperImportNotifier>();

// MVC and Razor Pages
builder.Services.AddControllersWithViews(options =>
{
    // Validates antiforgery tokens for unsafe HTTP methods (POST/PUT/PATCH/DELETE).
    // GET, HEAD, OPTIONS and TRACE are not subjected to antiforgery validation.
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
});
builder.Services.AddRazorPages();

//var app = builder.Build();

//await app.SeedIdentityAsync();

var app = builder.Build();

// Create database and apply migrations before Identity seeding.
if (app.Configuration.GetValue<bool>(
        "Deployment:ApplyMigrationsOnStartup"))
{
    const int maxAttempts = 20;

    for (int attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            await using var scope =
                app.Services.CreateAsyncScope();

            var db = scope.ServiceProvider
                .GetRequiredService<
                    PaperFlow.Data.PowerFlowDbContext>();

            await db.Database.MigrateAsync();

            break;
        }
        catch (Microsoft.Data.SqlClient.SqlException)
            when (attempt < maxAttempts)
        {
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}

// Seed Identity roles AFTER database initialization.
await app.SeedIdentityAsync();

// Error handling

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error/ServerError");
    app.UseHsts();
}


app.UseWhen(
    context =>
        HttpMethods.IsGet(context.Request.Method) ||
        HttpMethods.IsHead(context.Request.Method),
    branch =>
    {
        branch.UseStatusCodePagesWithReExecute(
            "/Error/StatusCode",
            "?code={0}");
    });



// HTTP pipeline
// Applies restrictive browser security headers without breaking existing inline scripts.
app.UseMiddleware<PaperFlow.Web.Middleware.SecurityHeadersMiddleware>();
app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Endpoints
app.MapStaticAssets();

app.MapControllerRoute(
    name: "admin-area",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// Private authenticated notification endpoint.
app.MapHub<PaperFlow.Web.Hubs.PaperImportHub>("/hubs/paper-import");

app.MapRazorPages()
    .WithStaticAssets();

app.Run();
