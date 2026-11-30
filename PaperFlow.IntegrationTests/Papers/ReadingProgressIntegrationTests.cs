namespace PaperFlow.IntegrationTests.Papers
{
    using System.Net;
    using PaperFlow.Common.Enums;
    using PaperFlow.IntegrationTests.Infrastructure;


[TestFixture]
[NonParallelizable]
public sealed class ReadingProgressIntegrationTests
{
    private HttpScenarioFixture app = null!;
    [SetUp] public void SetUp() => app = new HttpScenarioFixture();
    [TearDown] public void TearDown() => app.Dispose();

    [Test]
    public async Task ReadingPost_ValidProgress_IsSavedAndCanBeReadAgain()
    {
        int id = await app.SeedPaperAsync("test-user", "Paper with reading progress");
        string token = await app.AntiforgeryAsync($"/Papers/Reading/{id}");
        using var response = await app.PostAsync($"/Papers/Reading/{id}", token, new Dictionary<string, string>
        {
            ["PaperId"] = id.ToString(),
            ["Status"] = "Reading",
            ["CurrentPage"] = "12",
            ["TotalPages"] = "100",
            ["Notes"] = "Reading integration note"
        });
        var saved = await app.GetPaperAsync(id);
        using var get = await app.GetAsync($"/Papers/Reading/{id}");
        string html = await get.Content.ReadAsStringAsync();
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(get.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(saved?.Status, Is.EqualTo(ReadingStatus.Reading));
            Assert.That(saved?.CurrentPage, Is.EqualTo(12));
            Assert.That(saved?.TotalPages, Is.EqualTo(100));
            Assert.That(saved?.Notes, Is.EqualTo("Reading integration note"));
            Assert.That(html, Does.Contain("Reading integration note"));
        });
    }

    [Test]
    public async Task ReadingPost_InvalidPageCount_DoesNotChangeStoredProgress()
    {
        int id = await app.SeedPaperAsync("test-user", "Paper protected from invalid progress");
        string token = await app.AntiforgeryAsync($"/Papers/Reading/{id}");
        using var response = await app.PostAsync($"/Papers/Reading/{id}", token, new Dictionary<string, string>
        {
            ["PaperId"] = id.ToString(),
            ["Status"] = "Reading",
            ["CurrentPage"] = "120",
            ["TotalPages"] = "100"
        });
        var saved = await app.GetPaperAsync(id);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(saved?.CurrentPage, Is.EqualTo(0));
            Assert.That(saved?.Status, Is.EqualTo(ReadingStatus.NotStarted));
        });
    }

    [Test]
    public async Task ReadingGet_AnotherUsersPaper_Returns404()
    {
        int id = await app.SeedPaperAsync("test-admin", "Foreign reading progress");
        using var response = await app.GetAsync($"/Papers/Reading/{id}");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
}

