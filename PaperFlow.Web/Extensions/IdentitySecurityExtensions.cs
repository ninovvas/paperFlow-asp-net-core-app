namespace PaperFlow.Web.Extensions
{
    using Microsoft.AspNetCore.Authentication.Cookies;
    using Microsoft.AspNetCore.Http;
    using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Harden the existing ASP.NET Core Identity application cookie.
/// Call after AddDefaultIdentity/AddRoles; do not add another authentication scheme.
/// </summary>
public static class IdentitySecurityExtensions
{
    public static IServiceCollection AddPaperFlowIdentityCookieSecurity(
        this IServiceCollection services)
    {
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.Path = "/";

            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;
            options.LoginPath = "/Identity/Account/Login";
            options.AccessDeniedPath = "/Identity/Account/AccessDenied";
        });
        return services;
    }
}
}
