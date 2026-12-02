namespace PaperFlow.IntegrationTests.SignalR
{
    using System.Net;
    using System.Text.Json;
    using Microsoft.AspNetCore.Authorization;
    using NUnit.Framework;
    using PaperFlow.IntegrationTests.Infrastructure;
    using PaperFlow.Web.Hubs;


[TestFixture]
public sealed class PaperImportHubIntegrationTests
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
        client.Dispose();
        factory.Dispose();
    }

    private static HttpRequestMessage NegotiateRequest(string? role = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post,
            "/hubs/paper-import/negotiate?negotiateVersion=1")
        {
            Content = new StringContent(string.Empty)
        };
        if (role != null)
            request.Headers.Add(TestAuthenticationHandler.RoleHeader, role);
        return request;
    }

    [Test]
    public async Task AnonymousUser_CannotNegotiateHubConnection()
    {
        using var request = NegotiateRequest();
        using var response = await client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [TestCase("User")]
    [TestCase("Administrator")]
    public async Task AuthenticatedUser_CanNegotiateConnection(string role)
    {
        using var request = NegotiateRequest(role);
        using var response = await client.SendAsync(request);
        string body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
        using var json = JsonDocument.Parse(body);
        Assert.That(json.RootElement.TryGetProperty("connectionId", out var id), Is.True);
        Assert.That(id.GetString(), Is.Not.Empty);
        Assert.That(json.RootElement.TryGetProperty("availableTransports", out var transports), Is.True);
        Assert.That(transports.GetArrayLength(), Is.GreaterThan(0));
    }

    [Test]
    public void Hub_RequiresAuthenticationAndExposesNoClientMethods()
    {
        Assert.That(Attribute.IsDefined(typeof(PaperImportHub), typeof(AuthorizeAttribute)), Is.True);
        var declaredPublicMethods = typeof(PaperImportHub).GetMethods(
            System.Reflection.BindingFlags.DeclaredOnly |
            System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.Instance);
        Assert.That(declaredPublicMethods, Is.Empty);
    }
}

}
