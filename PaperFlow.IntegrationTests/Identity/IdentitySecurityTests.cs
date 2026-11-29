namespace PaperFlow.IntegrationTests.Identity
{
    using Microsoft.AspNetCore.Authentication.Cookies;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Options;
    using NUnit.Framework;
    using PaperFlow.Data;
    using PaperFlow.IntegrationTests.Infrastructure;


    [TestFixture]
    public sealed class IdentitySecurityTests
    {
        private PaperFlowWebFactory factory = null!;

        [SetUp]
        public void SetUp() => factory = new PaperFlowWebFactory();

        [TearDown]
        public void TearDown() => factory?.Dispose();

        [Test]
        [Property("Requirement", "SEC-ID-01")]
        public void PasswordPolicy_UsesConfiguredBaseline()
        {
            using var scope = factory.Services.CreateScope();
            var options = scope.ServiceProvider.GetRequiredService<IOptions<IdentityOptions>>().Value;

            Assert.Multiple(() =>
            {
                // Testing loads appsettings.json, not appsettings.Development.json.
                Assert.That(options.Password.RequiredLength, Is.EqualTo(12));
                Assert.That(options.Password.RequireDigit, Is.True);
                Assert.That(options.Password.RequireUppercase, Is.True);
                Assert.That(options.Password.RequireLowercase, Is.True);
                Assert.That(options.Password.RequireNonAlphanumeric, Is.True);
                Assert.That(options.User.RequireUniqueEmail, Is.True);
            });
        }

        [Test]
        [Property("Requirement", "SEC-ID-02")]
        public async Task WeakPassword_IsRejectedByRealIdentityValidator()
        {
            using var scope = factory.Services.CreateScope();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = new IdentityUser { UserName = "weak-user@test.invalid", Email = "weak-user@test.invalid" };

            var result = await manager.CreateAsync(user, "abc");
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Errors.Any(e => e.Code.StartsWith("Password", StringComparison.Ordinal)), Is.True);
        }

        [Test]
        [Property("Requirement", "SEC-ID-03")]
        public async Task StrongPassword_IsAcceptedByRealIdentityValidator()
        {
            using var scope = factory.Services.CreateScope();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = new IdentityUser { UserName = "strong-user@test.invalid", Email = "strong-user@test.invalid" };

            var result = await manager.CreateAsync(user, "Str0ng!PaperFlow2026");
            Assert.That(result.Succeeded, Is.True,
                string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        [Test]
        [Property("Requirement", "SEC-ID-04")]
        public void LockoutPolicy_IsConfigured()
        {
            using var scope = factory.Services.CreateScope();
            var options = scope.ServiceProvider.GetRequiredService<IOptions<IdentityOptions>>().Value;
            Assert.Multiple(() =>
            {
                Assert.That(options.Lockout.MaxFailedAccessAttempts, Is.EqualTo(5));
                Assert.That(options.Lockout.DefaultLockoutTimeSpan, Is.EqualTo(TimeSpan.FromMinutes(15)));
                Assert.That(options.Lockout.AllowedForNewUsers, Is.True);
            });
        }

        [Test]
        [Property("Requirement", "SEC-ID-05")]
        public async Task FiveFailedAccessAttempts_LockUserAccount()
        {
            using var scope = factory.Services.CreateScope();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var user = new IdentityUser
            {
                UserName = "lockout-user@test.invalid",
                Email = "lockout-user@test.invalid",
                LockoutEnabled = true
            };
            var creation = await manager.CreateAsync(user, "Str0ng!PaperFlow2026");
            Assert.That(creation.Succeeded, Is.True,
                string.Join("; ", creation.Errors.Select(e => e.Description)));

            for (var attempt = 0; attempt < 5; attempt++)
            {
                var result = await manager.AccessFailedAsync(user);
                Assert.That(result.Succeeded, Is.True);
            }

            Assert.That(await manager.IsLockedOutAsync(user), Is.True);
            Assert.That(await manager.GetLockoutEndDateAsync(user), Is.GreaterThan(DateTimeOffset.UtcNow));
        }

        [Test]
        [Property("Requirement", "SEC-ID-06")]


        public void ApplicationCookie_UsesSecureDefaults()
        {
            using var factory = new PaperFlowWebFactory();

            var options = factory.Services
                .GetRequiredService<
                    IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(IdentityConstants.ApplicationScheme);

            Assert.Multiple(() =>
            {
                Assert.That(
                    options.Cookie.HttpOnly,
                    Is.True);

                Assert.That(
                    options.Cookie.SecurePolicy,
                    Is.EqualTo(CookieSecurePolicy.Always));

                Assert.That(
                    options.Cookie.SameSite,
                    Is.EqualTo(SameSiteMode.Lax));

                Assert.That(
                    options.ExpireTimeSpan,
                    Is.EqualTo(TimeSpan.FromHours(8)));

                Assert.That(
                    options.SlidingExpiration,
                    Is.True);
            });
        }


        [Test]
        [Property("Requirement", "SEC-ID-07")]
        public async Task DuplicateEmail_IsRejected()
        {
            using var scope = factory.Services.CreateScope();
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var first = new IdentityUser { UserName = "first-unique@test.invalid", Email = "shared@test.invalid" };
            var second = new IdentityUser { UserName = "second-unique@test.invalid", Email = "shared@test.invalid" };

            var firstResult = await manager.CreateAsync(first, "Str0ng!PaperFlow2026");
            Assert.That(firstResult.Succeeded, Is.True);
            var secondResult = await manager.CreateAsync(second, "Str0ng!PaperFlow2026");
            Assert.That(secondResult.Succeeded, Is.False);
            Assert.That(secondResult.Errors.Any(e => e.Code == "DuplicateEmail"), Is.True);
        }
    }
}


