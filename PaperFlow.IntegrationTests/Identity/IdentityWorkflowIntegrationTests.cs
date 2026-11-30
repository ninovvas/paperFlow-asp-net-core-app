namespace PaperFlow.IntegrationTests.Identity
{
    using System.Net;
    using PaperFlow.IntegrationTests.Infrastructure;


[TestFixture]
[NonParallelizable]
public sealed class IdentityWorkflowIntegrationTests
{
    private HttpScenarioFixture app = null!;
    [SetUp] public void SetUp() => app = new HttpScenarioFixture();
    [TearDown] public void TearDown() => app.Dispose();

    [TestCase("/Identity/Account/Login")]
    [TestCase("/Identity/Account/Register")]
    public async Task AnonymousAccountForms_AreAccessibleAndContainAntiforgery(string path)
    {
        using var response = await app.Client.GetAsync(path);
        string html = await response.Content.ReadAsStringAsync();
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(html, Does.Contain("__RequestVerificationToken"));
        });
    }

    [Test]
    public async Task Login_InvalidCredentials_DoesNotAuthenticateUser()
    {
        string token = await app.AntiforgeryAsync("/Identity/Account/Login", role: null);
        // An anonymous request is intentional: no test-authentication header is sent.
        using var request = new HttpRequestMessage(HttpMethod.Post, "/Identity/Account/Login");
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Input.Email"] = "nonexistent@paperflow.test",
            ["Input.Password"] = "InvalidPassword!123456",
            ["Input.RememberMe"] = "false"
        });
        using var response = await app.Client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var securePage = await app.Client.GetAsync("/Papers");
        Assert.That(securePage.StatusCode, Is.Not.EqualTo(HttpStatusCode.OK));
    }
}
}

