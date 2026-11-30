namespace PaperFlow.IntegrationTests.Infrastructure
{
    using System.Net;
    using System.Text.RegularExpressions;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.DependencyInjection;
    using PaperFlow.Data;
    using PaperFlow.Data.Models;


/// <summary>Each scenario gets a fresh WebApplicationFactory and a cookie-preserving client.</summary>
public sealed class HttpScenarioFixture : IDisposable
{
    public PaperFlowWebFactory Factory { get; } = new();
    public HttpClient Client { get; }

    public HttpScenarioFixture() => Client = Factory.CreateNonRedirectingClient();

    public HttpRequestMessage UserRequest(HttpMethod method, string path, string role = "User")
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add(TestAuthenticationHandler.RoleHeader, role);
        return request;
    }

    public async Task<HttpResponseMessage> GetAsync(string path, string role = "User")
    {
        using var request = UserRequest(HttpMethod.Get, path, role);
        return await Client.SendAsync(request);
    }

    public async Task<string> AntiforgeryAsync(string path, string? role = "User")
    {
        using var response = role == null ? await Client.GetAsync(path) : await GetAsync(path, role);
        if (response.StatusCode != HttpStatusCode.OK)
            throw new InvalidOperationException($"GET {path}: expected 200, got {response.StatusCode}");
        string html = await response.Content.ReadAsStringAsync();
        var input = Regex.Match(html,
            @"<input\b(?=[^>]*\bname\s*=\s*['""]__RequestVerificationToken['""])[^>]*>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
        var value = Regex.Match(input.Value, @"\bvalue\s*=\s*['""]([^'""]+)['""]", RegexOptions.IgnoreCase);
        if (!value.Success) throw new InvalidOperationException($"Antiforgery input missing at {path}");
        return WebUtility.HtmlDecode(value.Groups[1].Value);
    }

    public async Task<HttpResponseMessage> PostAsync(string path, string token, IDictionary<string, string> values, string role = "User")
    {
        using var request = UserRequest(HttpMethod.Post, path, role);
        var form = new Dictionary<string, string>(values) { ["__RequestVerificationToken"] = token };
        request.Content = new FormUrlEncodedContent(form);
        return await Client.SendAsync(request);
    }

    public async Task<int> SeedPaperAsync(string userId, string title, string? doi = null)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PowerFlowDbContext>();
        if (!await db.Users.AnyAsync(u => u.Id == userId))
            db.Users.Add(new IdentityUser { Id = userId, UserName = userId + "@paperflow.test", Email = userId + "@paperflow.test" });
        var paper = new Paper { UserId = userId, Title = title, Doi = doi };
        db.Papers.Add(paper);
        await db.SaveChangesAsync();
        return paper.Id;
    }

    public async Task<Paper?> GetPaperAsync(int id)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PowerFlowDbContext>();
        return await db.Papers.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id);
    }

    public void Dispose() { Client.Dispose(); Factory.Dispose(); }
}

}

