namespace PaperFlow.IntegrationTests.Papers
{
    using System.Net;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.DependencyInjection;
    using PaperFlow.Data;
    using PaperFlow.IntegrationTests.Infrastructure;


[TestFixture]
[NonParallelizable]
public sealed class PaperLifecycleIntegrationTests
{
    private HttpScenarioFixture app = null!;
    [SetUp] public void SetUp() => app = new HttpScenarioFixture();
    [TearDown] public void TearDown() => app.Dispose();

    [Test]
    public async Task Create_ValidForm_PersistsOwnedPaperAndRedirects()
    {
        string token = await app.AntiforgeryAsync("/Papers/Create");
        using var response = await app.PostAsync("/Papers/Create", token, new Dictionary<string, string>
        {
            ["Title"] = "HTTP lifecycle paper",
            ["Doi"] = "10.1234/http-lifecycle",
            ["Authors"] = "Alice Smith, Bob Lee",
            ["Categories"] = "Robotics, Navigation"
        });
        using var scope = app.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PowerFlowDbContext>();
        var stored = await db.Papers.Include(p => p.PaperAuthors).Include(p => p.PaperCategories)
            .SingleOrDefaultAsync(p => p.UserId == "test-user" && p.Title == "HTTP lifecycle paper");
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(stored, Is.Not.Null);
            Assert.That(stored?.Doi, Is.EqualTo("10.1234/http-lifecycle"));
            Assert.That(stored?.PaperAuthors.Count, Is.EqualTo(2));
            Assert.That(stored?.PaperCategories.Count, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Create_DuplicateDoi_DoesNotInsertSecondPaper()
    {
        await app.SeedPaperAsync("test-user", "Existing paper", "10.1234/existing");
        string token = await app.AntiforgeryAsync("/Papers/Create");
        using var response = await app.PostAsync("/Papers/Create", token, new Dictionary<string, string>
        {
            ["Title"] = "Different title for duplicate doi",
            ["Doi"] = "10.1234/existing"
        });
        using var scope = app.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PowerFlowDbContext>();
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(db.Papers.Count(p => p.UserId == "test-user"), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Edit_ValidForm_UpdatesOwnedPaperAndRedirectsToDetails()
    {
        int id = await app.SeedPaperAsync("test-user", "Before integration edit");
        string token = await app.AntiforgeryAsync($"/Papers/Edit/{id}");
        using var response = await app.PostAsync($"/Papers/Edit/{id}", token, new Dictionary<string, string>
        {
            ["Id"] = id.ToString(),
            ["Title"] = "After integration edit",
            ["Abstract"] = "Updated through MVC"
        });
        var saved = await app.GetPaperAsync(id);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(saved?.Title, Is.EqualTo("After integration edit"));
            Assert.That(saved?.Abstract, Is.EqualTo("Updated through MVC"));
        });
    }

    [Test]
    public async Task Delete_ValidAntiforgery_RemovesOwnedPaper()
    {
        int id = await app.SeedPaperAsync("test-user", "Delete this lifecycle example");
        string token = await app.AntiforgeryAsync("/Papers/Create");
        using var response = await app.PostAsync($"/Papers/Delete/{id}", token, new Dictionary<string, string>());
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        });
        Assert.That(await app.GetPaperAsync(id), Is.Null);
    }

    [Test]
    public async Task Library_FilterByTitle_DoesNotShowOtherUsersPaper()
    {
        await app.SeedPaperAsync("test-user", "Owned distinct title for integration search");
        await app.SeedPaperAsync("test-admin", "Foreign private title for integration search");
        using var response = await app.GetAsync("/Papers?Search=" + Uri.EscapeDataString("integration search"));
        string html = await response.Content.ReadAsStringAsync();
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(html, Does.Contain("Owned distinct title for integration search"));
            Assert.That(html, Does.Not.Contain("Foreign private title for integration search"));
        });
    }
}
}
