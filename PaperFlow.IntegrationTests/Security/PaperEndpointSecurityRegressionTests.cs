namespace PaperFlow.IntegrationTests.Security
{
    using System.Net;
    using NUnit.Framework;
    using PaperFlow.IntegrationTests.Infrastructure;


/// <summary>HTTP regression coverage for controller entry-point policies.</summary>

[TestFixture]
public sealed class PaperEndpointSecurityRegressionTests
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

    [TestCase("/Papers/Create")]
    [TestCase("/Papers/Edit/777")]
    [TestCase("/Papers/Delete/777")]
    public async Task AnonymousPost_IsRejectedBeforeMutation(string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>())
        };
        using var response = await client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [TestCase("/Papers/Create")]
    [TestCase("/Papers/Edit/777")]
    [TestCase("/Papers/Delete/777")]
    public async Task AuthenticatedPostWithoutCsrf_IsRejected(string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>())
        };
        request.Headers.Add(TestAuthenticationHandler.RoleHeader, "User");
        using var response = await client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }
}
}

