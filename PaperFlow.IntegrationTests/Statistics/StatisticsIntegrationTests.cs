namespace PaperFlow.IntegrationTests.Statistics
{
    using System.Net;
    using PaperFlow.IntegrationTests.Infrastructure;


[TestFixture]
[NonParallelizable]
public sealed class StatisticsIntegrationTests
{
    private HttpScenarioFixture app = null!;
    [SetUp] public void SetUp() => app = new HttpScenarioFixture();
    [TearDown] public void TearDown() => app.Dispose();

    [Test]
    public async Task Statistics_AuthenticatedUser_ReturnsSuccessWithSeededPaper()
    {
        await app.SeedPaperAsync("test-user", "Statistics HTTP integration sample");
        using var response = await app.GetAsync("/Statistics");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Statistics_AnonymousUser_IsChallenged()
    {
        using var response = await app.Client.GetAsync("/Statistics");
        Assert.That((int)response.StatusCode, Is.InRange(300, 403));
        Assert.That(response.StatusCode, Is.Not.EqualTo(HttpStatusCode.OK));
    }
}
}

