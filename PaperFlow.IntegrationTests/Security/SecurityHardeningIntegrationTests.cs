

namespace PaperFlow.IntegrationTests.Security
{
    using System.Net;
    using System.Text.RegularExpressions;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.DependencyInjection;
    using NUnit.Framework;
    using PaperFlow.Data;
    using PaperFlow.Data.Models;
    using PaperFlow.IntegrationTests.Infrastructure;


    /// <summary>
    /// MVC + antiforgery + authorization regression tests. Uses the existing isolated PaperFlowWebFactory, never the development SQL Server database.
    /// </summary>

    [TestFixture]
    [NonParallelizable]
    public sealed class SecurityHardeningIntegrationTests
    {
        private PaperFlowWebFactory? factory;
        private HttpClient? client;

        [SetUp]
        public void SetUp()
        {
            factory = new PaperFlowWebFactory();
            client = factory.CreateNonRedirectingClient();
        }

        [TearDown]
        public void TearDown()
        {
            client?.Dispose();
            factory?.Dispose();
        }

        private static HttpRequestMessage AsRole(HttpMethod method, string path, string role)
        {
            var request = new HttpRequestMessage(method, path);
            request.Headers.Add(TestAuthenticationHandler.RoleHeader, role);
            return request;
        }

        private async Task<string> GetAntiforgeryTokenAsync(string path, string role)
        {
            using var get = await client!.SendAsync(AsRole(HttpMethod.Get, path, role));
            Assert.That(get.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"Cannot open form at {path}.");

            var html = await get.Content.ReadAsStringAsync();
            // Search by name without depending on whether Razor emits value before name.
            var input = Regex.Match(html,
                @"<input\b(?=[^>]*\bname\s*=\s*['""']__RequestVerificationToken['""'])[^>]*>",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            Assert.That(input.Success, Is.True, "Antiforgery input missing from form.");
            var value = Regex.Match(input.Value, @"\bvalue\s*=\s*['""']([^'""']+)['""']", RegexOptions.IgnoreCase);
            Assert.That(value.Success, Is.True, "Antiforgery token value missing.");
            return WebUtility.HtmlDecode(value.Groups[1].Value);
        }

        [Test]
        [Property("Requirement", "REQ-SEC-XSS-SEARCH-02")]
        public async Task Library_HighlightedUntrustedSearchText_RemainsHtmlEncoded()
        {
            const string injected = "Report <img src=x onerror=alert(991)>";
            using (var scope = factory!.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PowerFlowDbContext>();
                db.Users.Add(new IdentityUser { Id = "test-user", UserName = "test-user@paperflow.test", Email = "test-user@paperflow.test" });
                db.Papers.Add(new Paper { UserId = "test-user", Title = injected });
                await db.SaveChangesAsync();
            }

            // Exact search term triggers the library's custom <mark> highlighter.
            string url = "/Papers?Search=" + Uri.EscapeDataString("<img");
            using var response = await client!.SendAsync(AsRole(HttpMethod.Get, url, "User"));
            string body = await response.Content.ReadAsStringAsync();
            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(body, Does.Not.Contain("<img src=x onerror=alert(991)>"));
                Assert.That(body, Does.Contain("&lt;img"), "Highlighted HTML tag must remain encoded.");
            });
        }

        [Test]
        [Property("Requirement", "REQ-SEC-XSS-ADMIN-01")]
        public async Task UserManagement_EncodesEmailAddressFromDatabase()
        {
            const string injectedEmail = "person<script>alert(772)</script>@test.invalid";
            using (var scope = factory!.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PowerFlowDbContext>();
                db.Users.Add(new IdentityUser { Id = "untrusted-email", UserName = "untrusted-email", Email = injectedEmail });
                await db.SaveChangesAsync();
            }
            using var response = await client!.SendAsync(AsRole(HttpMethod.Get, "/Admin/Users", "Administrator"));
            string body = await response.Content.ReadAsStringAsync();
            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(body, Does.Not.Contain("<script>alert(772)</script>"));
                Assert.That(body, Does.Contain("&lt;script&gt;"));
            });
        }

        [Test]
        [Property("Requirement", "REQ-SEC-ROLE-TAMPER-01")]
        public async Task AdminSetRole_InvalidRole_WithValidAntiforgery_DoesNotAddRole()
        {
            const string targetUserId = "role-target";
            using (var scope = factory!.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PowerFlowDbContext>();
                db.Users.Add(new IdentityUser { Id = targetUserId, UserName = "target@paperflow.test", Email = "target@paperflow.test" });
                await db.SaveChangesAsync();
            }
            string token = await GetAntiforgeryTokenAsync("/Admin/Users", "Administrator");
            using var post = AsRole(HttpMethod.Post, "/Admin/Users/SetRole", "Administrator");
            post.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["userId"] = targetUserId,
                ["role"] = "SuperAdministrator" // not in RoleConstants
            });
            using var response = await client!.SendAsync(post);
            using var scope2 = factory!.Services.CreateScope();
            var check = scope2.ServiceProvider.GetRequiredService<PowerFlowDbContext>();
            int assignedRoles = await check.UserRoles.CountAsync(x => x.UserId == targetUserId);
            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
                Assert.That(assignedRoles, Is.Zero, "Invalid role must never be persisted.");
            });
        }

        [Test]
        [Property("Requirement", "REQ-SEC-ROLE-AUTH-02")]
        public async Task NormalUser_CannotChangeRoles_EvenWithValidAntiforgery()
        {
            // Obtain a real token as an Administrator, then submit with the User identity.
            // Antiforgery tokens are not a substitute for role-based authorization.
            string token = await GetAntiforgeryTokenAsync("/Admin/Users", "Administrator");
            using var post = AsRole(HttpMethod.Post, "/Admin/Users/SetRole", "User");
            post.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["userId"] = "test-user",
                ["role"] = "Administrator"
            });
            using var response = await client!.SendAsync(post);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }

        [Test]
        [Property("Requirement", "REQ-SEC-SOURCE-TAMPER-01")]
        public async Task AdminSetEnabled_UnknownProvider_WithValidAntiforgery_DoesNotCreateSource()
        {
            string token = await GetAntiforgeryTokenAsync("/Admin/ResearchSources", "Administrator");
            using var post = AsRole(HttpMethod.Post, "/Admin/ResearchSources/SetEnabled", "Administrator");
            post.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["providerId"] = "unknown-provider-not-supported",
                ["enabled"] = "true"
            });
            using var response = await client!.SendAsync(post);
            using var scope = factory!.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PowerFlowDbContext>();
            bool unknownExists = await db.ResearchSources.AnyAsync(x => x.Name == "unknown-provider-not-supported");
            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
                Assert.That(unknownExists, Is.False);
            });
        }
    }
}


