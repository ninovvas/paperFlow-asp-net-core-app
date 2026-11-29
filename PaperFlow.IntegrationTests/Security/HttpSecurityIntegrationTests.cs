namespace PaperFlow.IntegrationTests.Security
{
    using System.Net;
    using System.Text.RegularExpressions;
    using NUnit.Framework;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.EntityFrameworkCore;
    using PaperFlow.Data;
    using PaperFlow.Data.Models;
    using PaperFlow.IntegrationTests.Infrastructure;


    [TestFixture]
    public sealed class HttpSecurityIntegrationTests
    {
        private PaperFlowWebFactory factory = null!;
        private HttpClient client = null!;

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

        private static HttpRequestMessage Request(HttpMethod method, string url, string? role = null)
        {
            var request = new HttpRequestMessage(method, url);
            if (role != null)
                request.Headers.Add(TestAuthenticationHandler.RoleHeader, role);
            return request;
        }

        [TestCase("/Admin/Dashboard")]
        [TestCase("/Admin/Users")]
        [TestCase("/Admin/ResearchSources")]
        public async Task AnonymousUser_CannotAccessAdminArea(string route)
        {
            using var response = await client.SendAsync(Request(HttpMethod.Get, route));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [TestCase("/Admin/Dashboard")]
        [TestCase("/Admin/Users")]
        [TestCase("/Admin/ResearchSources")]
        public async Task OrdinaryUser_CannotAccessAdminArea(string route)
        {
            using var response = await client.SendAsync(Request(HttpMethod.Get, route, "User"));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }

        [TestCase("/Admin/Dashboard")]
        [TestCase("/Admin/Users")]
        [TestCase("/Admin/ResearchSources")]
        public async Task Administrator_CanOpenAdminArea(string route)
        {
            using var response = await client.SendAsync(Request(HttpMethod.Get, route, "Administrator"));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        [TestCase("/Admin/Users/SetRole")]
        [TestCase("/Admin/ResearchSources/SetEnabled")]
        public async Task AdminPost_WithoutAntiforgeryToken_IsRejected(string route)
        {
            using var request = Request(HttpMethod.Post, route, "Administrator");
            request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["userId"] = "test-user",
                ["role"] = "Administrator",
                ["providerId"] = "crossref",
                ["enabled"] = "false"
            });
            using var response = await client.SendAsync(request);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [Test]
        public async Task ValidAntiforgeryToken_AllowsAdminSourcePost()
        {
            // Fetch a genuine token from a real Razor form. HttpClient retains the
            // antiforgery cookie issued by the same test-host instance.
            using var get = await client.SendAsync(Request(HttpMethod.Get,
                "/Admin/ResearchSources", "Administrator"));
            Assert.That(get.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            string html = await get.Content.ReadAsStringAsync();
            Match match = Regex.Match(html,
                "name=[\"']__RequestVerificationToken[\"'][^>]*value=[\"']([^\"']+)",
                RegexOptions.IgnoreCase);
            Assert.That(match.Success, Is.True,
                "Expected a Razor form containing __RequestVerificationToken.");

            using var post = Request(HttpMethod.Post,
                "/Admin/ResearchSources/SetEnabled", "Administrator");
            post.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = WebUtility.HtmlDecode(match.Groups[1].Value),
                ["providerId"] = "crossref",
                ["enabled"] = "false"
            });
            using var response = await client.SendAsync(post);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        }

        [Test]
        public async Task Response_IncludesSecurityHeaders()
        {
            using var response = await client.SendAsync(Request(HttpMethod.Get,
                "/Admin/Users", "Administrator"));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.Multiple(() =>
            {
                Assert.That(response.Headers.GetValues("X-Content-Type-Options"), Does.Contain("nosniff"));
                Assert.That(response.Headers.GetValues("X-Frame-Options"), Does.Contain("DENY"));
                Assert.That(response.Headers.Contains("Content-Security-Policy"), Is.True);
                Assert.That(response.Headers.Contains("Referrer-Policy"), Is.True);
            });
        }

        [Test]
        public async Task PaperIdTampering_CannotReadOtherUsersPaper()
        {
            // Real controller and service, two different users, isolated database.
            int paperId;
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<PowerFlowDbContext>();
                db.Users.AddRange(
                    new IdentityUser { Id = "test-user", UserName = "user@test.invalid" },
                    new IdentityUser { Id = "test-admin", UserName = "admin@test.invalid" });
                var ownedByAdmin = new Paper
                {
                    Title = "Private Admin Research Paper",
                    UserId = "test-admin"
                };
                db.Papers.Add(ownedByAdmin);
                await db.SaveChangesAsync();
                paperId = ownedByAdmin.Id;
            }

            using var ordinary = await client.SendAsync(Request(HttpMethod.Get,
                $"/Papers/Details/{paperId}", "User"));
            using var owner = await client.SendAsync(Request(HttpMethod.Get,
                $"/Papers/Details/{paperId}", "Administrator"));
            Assert.Multiple(() =>
            {
                Assert.That(ordinary.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
                Assert.That(owner.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            });
        }

        [Test]
        public async Task MissingRoute_ReturnsNotFound()
        {
            using var response = await client.SendAsync(Request(HttpMethod.Get,
                "/this-route-does-not-exist"));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }
    }
}

