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
    /// End-to-end MVC security checks using the existing isolated WebApplicationFactory.
    /// No real provider or SQL Server is used by these tests.
    /// </summary>
    /// 
    [TestFixture]
    [NonParallelizable]
    public sealed class AdditionalApplicationSecurityTests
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

        private static HttpRequestMessage AsUser(HttpMethod method, string url)
        {
            var request = new HttpRequestMessage(method, url);
            request.Headers.Add(TestAuthenticationHandler.RoleHeader, "User");
            return request;
        }

        private async Task<int> AddPaperAsync(string userId, string title)
        {
            using var scope = factory!.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PowerFlowDbContext>();

            if (!await db.Users.AnyAsync(user => user.Id == userId))
            {
                db.Users.Add(new IdentityUser
                {
                    Id = userId,
                    UserName = userId + "@paperflow.test",
                    Email = userId + "@paperflow.test"
                });
            }

            var paper = new Paper { UserId = userId, Title = title };
            db.Papers.Add(paper);
            await db.SaveChangesAsync();
            return paper.Id;
        }

        private async Task<string> GetUserAntiforgeryTokenAsync()
        {
            // A real form issues an antiforgery cookie. Reuse the same HttpClient so the subsequent POST uses that cookie.

            using var get = await client!.SendAsync(AsUser(HttpMethod.Get, "/Papers/Create"));
            Assert.That(get.StatusCode, Is.EqualTo(HttpStatusCode.OK),
                "The Create form must be accessible to a signed-in User.");

            string html = await get.Content.ReadAsStringAsync();
            var input = Regex.Match(html,
                @"<input\b(?=[^>]*\bname\s*=\s*['""]__RequestVerificationToken['""])[^>]*>",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            Assert.That(input.Success, Is.True,
                "The Create form must include __RequestVerificationToken.");

            var value = Regex.Match(input.Value,
                @"\bvalue\s*=\s*['""]([^'""]+)['""]",
                RegexOptions.IgnoreCase);
            Assert.That(value.Success, Is.True, "Antiforgery value was not found.");
            return WebUtility.HtmlDecode(value.Groups[1].Value);
        }

        [Test]
        [Property("Requirement", "REQ-SEC-XSS-01")]
        public async Task Library_EncodesUntrustedPaperTitle()
        {
            const string hostileTitle = "Research <script>alert(12345)</script>";
            await AddPaperAsync("test-user", hostileTitle);

            using var response = await client!.SendAsync(AsUser(HttpMethod.Get, "/Papers"));
            string html = await response.Content.ReadAsStringAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(html, Does.Not.Contain("<script>alert(12345)</script>"),
                    "The stored title must not be rendered as executable markup.");
                Assert.That(html, Does.Contain("&lt;script&gt;"),
                    "The untrusted title should be rendered with HTML encoding.");
            });
        }

        [Test]
        [Property("Requirement", "REQ-SEC-INPUT-01")]
        public async Task Library_SqlStyleSearchText_DoesNotRevealAnotherUsersPaper()
        {
            const string foreignTitle = "Hidden research record for owner only";
            await AddPaperAsync("test-admin", foreignTitle);
            await AddPaperAsync("test-user", "Public example from current user");

            string injectionLikeValue = "' OR 1=1 --";
            using var response = await client!.SendAsync(AsUser(
                HttpMethod.Get,
                "/Papers?Search=" + Uri.EscapeDataString(injectionLikeValue)));
            string html = await response.Content.ReadAsStringAsync();

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                Assert.That(html, Does.Not.Contain(foreignTitle),
                    "Search must never display another user's papers.");
            });
        }

        [Test]
        [Property("Requirement", "REQ-SEC-IDOR-01")]
        public async Task ForeignPaper_EditPage_IsNotFound()
        {
            int paperId = await AddPaperAsync("test-admin", "Admins confidential editing record");

            using var response = await client!.SendAsync(AsUser(
                HttpMethod.Get, $"/Papers/Edit/{paperId}"));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }

        [Test]
        [Property("Requirement", "REQ-SEC-IDOR-02")]
        public async Task ForeignPaper_EditPost_WithValidAntiforgery_DoesNotChangePaper()
        {
            const string originalTitle = "Only admin may edit this paper";
            int paperId = await AddPaperAsync("test-admin", originalTitle);
            string token = await GetUserAntiforgeryTokenAsync();

            using var post = AsUser(HttpMethod.Post, $"/Papers/Edit/{paperId}");
            post.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Id"] = paperId.ToString(),
                ["Title"] = "Malicious change"
            });
            using var response = await client!.SendAsync(post);

            using var scope = factory!.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PowerFlowDbContext>();
            var stored = await db.Papers.AsNoTracking().SingleAsync(p => p.Id == paperId);
            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
                Assert.That(stored.Title, Is.EqualTo(originalTitle));
            });
        }

        [Test]
        [Property("Requirement", "REQ-SEC-IDOR-03")]
        public async Task ForeignPaper_DeletePost_WithValidAntiforgery_DoesNotDeletePaper()
        {
            int paperId = await AddPaperAsync("test-admin", "Another user's private paper");
            string token = await GetUserAntiforgeryTokenAsync();

            using var post = AsUser(HttpMethod.Post, $"/Papers/Delete/{paperId}");
            post.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            });
            using var response = await client!.SendAsync(post);

            using var scope = factory!.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PowerFlowDbContext>();
            bool stillExists = await db.Papers.AnyAsync(p => p.Id == paperId && p.UserId == "test-admin");
            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
                Assert.That(stillExists, Is.True);
            });
        }

        [Test]
        [Property("Requirement", "REQ-SEC-CSRF-02")]
        public async Task PaperDeletePost_WithoutAntiforgery_IsBadRequest()
        {
            int paperId = await AddPaperAsync("test-user", "Paper protected by antiforgery");
            using var post = AsUser(HttpMethod.Post, $"/Papers/Delete/{paperId}");
            post.Content = new FormUrlEncodedContent(new Dictionary<string, string>());
            using var response = await client!.SendAsync(post);

            using var scope = factory!.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PowerFlowDbContext>();
            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
                Assert.That(db.Papers.Any(p => p.Id == paperId), Is.True);
            });
        }
    }
}


