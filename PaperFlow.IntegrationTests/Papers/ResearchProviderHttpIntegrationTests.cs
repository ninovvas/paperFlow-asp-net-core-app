namespace PaperFlow.IntegrationTests.Papers
{
    using System.Net;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using Microsoft.Extensions.Caching.Memory;
    using Microsoft.Extensions.DependencyInjection;
    using Moq;
    using NUnit.Framework;
    using PaperFlow.IntegrationTests.Infrastructure;
    using PaperFlow.Services.Interfaces.Papers;
    using PaperFlow.Services.Interfaces.Search;
    using PaperFlow.Services.Models.Papers;
    using PaperFlow.Services.Models.Search;
    using PaperFlow.Web.ViewModels.Papers;




/// <summary>HTTP-level search/import tests: real MVC, antiforgery, 
/// cache and user identity,
/// but no calls to external arXiv/Crossref/OpenAlex APIs.</summary>
[TestFixture]
public sealed class ResearchProviderHttpIntegrationTests
{
    private Mock<IPaperSearchService> search = null!;
    private Mock<IPaperImportService> imports = null!;
    private Mock<IPaperSavedStatusService> saved = null!;
    private MockProviderWebFactory factory = null!;
    private HttpClient client = null!;

    [SetUp]
    public void SetUp()
    {
        search = new Mock<IPaperSearchService>(MockBehavior.Loose);
        imports = new Mock<IPaperImportService>(MockBehavior.Strict);
        saved = new Mock<IPaperSavedStatusService>(MockBehavior.Loose);
        search.Setup(s => s.GetEnabledProviderIdsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<string> { "arxiv", "crossref", "openalex" });
        saved.Setup(s => s.GetSavedArxivIdsAsync(It.IsAny<string>(), It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        saved.Setup(s => s.GetSavedCrossrefIdsAsync(It.IsAny<string>(), It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        saved.Setup(s => s.GetSavedOpenAlexIdsAsync(It.IsAny<string>(), It.IsAny<IReadOnlyCollection<PaperSearchResult>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        factory = new MockProviderWebFactory(search.Object, imports.Object, saved.Object);
        client = factory.CreateNonRedirectingClient();
    }

    [TearDown]
    public void TearDown()
    {
        client.Dispose();
        factory.Dispose();
    }

    private static PaperSearchResult Paper(string source, string id) => new()
    {
        SourceName = source,
        ExternalId = id,
        Title = $"Research paper {id}",
        Doi = source == "crossref" ? id : null
    };

    private HttpRequestMessage Request(HttpMethod method, string url, string role = "User")
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Add(TestAuthenticationHandler.RoleHeader, role);
        return request;
    }

    private async Task<string> TokenAsync()
    {
        using var request = Request(HttpMethod.Get, "/Papers/Create");
        using var response = await client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK),
            "Expected a valid Razor search page containing an antiforgery form.");
        string html = await response.Content.ReadAsStringAsync();
        System.Text.RegularExpressions.Match match = Regex.Match(html,
            "name=[\\\"']__RequestVerificationToken[\\\"'][^>]*value=[\\\"']([^\\\"']+)",
            RegexOptions.IgnoreCase);
        Assert.That(match.Success, Is.True,
            "No form antiforgery token in /Papers/Create. Check the real form markup.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private string SeedSearch(params PaperSearchResult[] papers)
    {
        string id = Guid.NewGuid().ToString("N");
        var model = new PaperSearchViewModel
        {
            SearchId = id,
            HasSearched = true,
            HasMoreResults = true,
            SelectedSources = new List<string> { "arxiv", "crossref", "openalex" },
            Results = papers,
            NextStart = 20
        };
        var cache = factory.Services.GetRequiredService<IMemoryCache>();
        cache.Set($"PaperFlow:Search:test-user:{id}", model);
        return id;
    }

    private async Task<HttpResponseMessage> PostAsync(string route, string token,
        Dictionary<string, string> form, bool ajax = false)
    {
        form["__RequestVerificationToken"] = token;
        using var request = Request(HttpMethod.Post, route);
        if (ajax) request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        request.Content = new FormUrlEncodedContent(form);
        return await client.SendAsync(request);
    }


    [Test]
    public async Task ExecuteSearch_ReturnsRealHtmlWithMockedProviderResults()
    {
        search.Setup(s => s.SearchAsync(It.IsAny<PaperSearchCriteria>(),
                It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MultiSourceSearchResult
            {
                Papers = new List<PaperSearchResult> { Paper("arxiv", "2401.99999") }
            });
        using var response = await client.SendAsync(Request(HttpMethod.Get,
            "/PaperSearch?execute=true&Advanced=false&Query=robot&SelectedSources=arxiv"));
        string html = await response.Content.ReadAsStringAsync();
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(html, Does.Contain("Research paper 2401.99999"));
        });
        search.Verify(s => s.SearchAsync(It.IsAny<PaperSearchCriteria>(),
            It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task LoadMore_UsesServerSideCachedOffsetNotClientSuppliedOffset()
    {
        string token = await TokenAsync();
        string searchId = SeedSearch(Paper("arxiv", "initial"));
        search.Setup(s => s.SearchAsync(It.Is<PaperSearchCriteria>(x => x.Start == 20),
                It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MultiSourceSearchResult
            {
                Papers = new List<PaperSearchResult> { Paper("arxiv", "next") }
            });
        using var response = await PostAsync("/PaperSearch/LoadMore", token, new()
        {
            ["searchId"] = searchId,
            ["start"] = "999999",
            ["maxResults"] = "5000"
        });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        search.Verify(s => s.SearchAsync(It.Is<PaperSearchCriteria>(x => x.Start == 20),
            It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()), Times.Once);
        var cache = factory.Services.GetRequiredService<IMemoryCache>();
        Assert.That(cache.TryGetValue($"PaperFlow:Search:test-user:{searchId}", out PaperSearchViewModel? model), Is.True);
        Assert.That(model!.Results.Select(p => p.ExternalId), Does.Contain("next"));
    }

    [Test]
    public async Task LoadMore_ProviderException_PreservesExistingCachedPapers()
    {
        string token = await TokenAsync();
        string searchId = SeedSearch(Paper("arxiv", "keep"));
        search.Setup(s => s.SearchAsync(It.IsAny<PaperSearchCriteria>(),
                It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Rate limited", null, HttpStatusCode.TooManyRequests));
        using var response = await PostAsync("/PaperSearch/LoadMore", token, new()
        {
            ["searchId"] = searchId
        });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        var cache = factory.Services.GetRequiredService<IMemoryCache>();
        Assert.That(cache.TryGetValue($"PaperFlow:Search:test-user:{searchId}", out PaperSearchViewModel? model), Is.True);
        Assert.That(model!.Results.Select(p => p.ExternalId), Does.Contain("keep"));
    }

    [Test]
    public async Task BulkImport_OverFiftyKeys_RejectsWithoutProviderCalls()
    {
        string token = await TokenAsync();
        string searchId = SeedSearch(Paper("arxiv", "allowed"));
        var form = new Dictionary<string, string> { ["searchId"] = searchId };
        for (int i = 0; i < 51; i++) form[$"selectedPapers[{i}]"] = $"arxiv:{i}";
        using var response = await PostAsync("/PaperSearch/SaveSelected", token, form);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        imports.VerifyNoOtherCalls();
    }

    [TestCase("/PaperSearch/LoadMore")]
    [TestCase("/PaperSearch/Save")]
    [TestCase("/PaperSearch/SaveSelected")]
    public async Task MutatingSearchEndpoints_RejectMissingAntiforgeryToken(string route)
    {
        using var request = Request(HttpMethod.Post, route);
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>());
        using var response = await client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [TestCase("/PaperSearch")]
    [TestCase("/PaperSearch?execute=true&SelectedSources=arxiv")]
    public async Task AnonymousUser_CannotAccessSearch(string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        using var response = await client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task ExpiredSearchId_RedirectsWithoutContactingExternalProvider()
    {
        using var response = await client.SendAsync(Request(HttpMethod.Get,
            "/PaperSearch?searchId=unknown"));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        search.Verify(s => s.SearchAsync(It.IsAny<PaperSearchCriteria>(),
            It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task ForgedCacheId_CannotImportPaper_AndDoesNotCallProvider()
    {
        string token = await TokenAsync();
        using var response = await PostAsync("/PaperSearch/Save", token, new()
        {
            ["searchId"] = "not-this-users-search",
            ["sourceId"] = "arxiv",
            ["externalId"] = "forged"
        }, ajax: true);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        imports.VerifyNoOtherCalls();
    }

    [TestCase("arxiv", "2401.00001")]
    [TestCase("crossref", "10.1234/abc")]
    [TestCase("openalex", "W123456")]
    public async Task ValidCachedSelection_AjaxImport_ReturnsSuccess(string provider, string id)
    {
        string token = await TokenAsync();
        string searchId = SeedSearch(Paper(provider, id));
        if (provider == "arxiv")
            imports.Setup(s => s.ImportFromArxivAsync(id, "test-user", It.IsAny<CancellationToken>()))
                .ReturnsAsync(PaperImportResult.Imported(22));
        if (provider == "crossref")
            imports.Setup(s => s.ImportFromCrossrefAsync(id, "test-user", It.IsAny<CancellationToken>()))
                .ReturnsAsync(PaperImportResult.Imported(22));
        if (provider == "openalex")
            imports.Setup(s => s.ImportFromOpenAlexAsync(id, "test-user", It.IsAny<CancellationToken>()))
                .ReturnsAsync(PaperImportResult.Imported(22));
        using var response = await PostAsync("/PaperSearch/Save", token, new()
        {
            ["searchId"] = searchId,
            ["sourceId"] = provider,
            ["externalId"] = id
        }, ajax: true);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(json.RootElement.GetProperty("success").GetBoolean(), Is.True);
        Assert.That(json.RootElement.GetProperty("alreadySaved").GetBoolean(), Is.False);
        imports.VerifyAll();
    }

    [Test]
    public async Task ExistingPaper_AjaxImport_ReturnsAlreadySaved()
    {
        string token = await TokenAsync();
        string searchId = SeedSearch(Paper("arxiv", "2401.00002"));
        imports.Setup(s => s.ImportFromArxivAsync("2401.00002", "test-user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaperImportResult.Duplicate(9));
        using var response = await PostAsync("/PaperSearch/Save", token, new()
        {
            ["searchId"] = searchId,
            ["sourceId"] = "arxiv",
            ["externalId"] = "2401.00002"
        }, ajax: true);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.That(json.RootElement.GetProperty("alreadySaved").GetBoolean(), Is.True);
        imports.VerifyAll();
    }

    [Test]
    public async Task ProviderNotFound_AjaxImport_DoesNotClaimSuccess()
    {
        string token = await TokenAsync();
        string searchId = SeedSearch(Paper("arxiv", "missing-1"));
        imports.Setup(s => s.ImportFromArxivAsync("missing-1", "test-user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaperImportResult.NotFound());
        using var response = await PostAsync("/PaperSearch/Save", token, new()
        {
            ["searchId"] = searchId,
            ["sourceId"] = "arxiv",
            ["externalId"] = "missing-1"
        }, ajax: true);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        imports.VerifyAll();
    }

    [Test]
    public async Task InvalidSource_DoesNotContactImportService()
    {
        string token = await TokenAsync();
        string searchId = SeedSearch(Paper("unknown", "x"));
        using var response = await PostAsync("/PaperSearch/Save", token, new()
        {
            ["searchId"] = searchId,
            ["sourceId"] = "unknown",
            ["externalId"] = "x"
        }, ajax: true);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        imports.VerifyNoOtherCalls();
    }

    [Test]
    public async Task InjectedPaperId_DoesNotContactImportService()
    {
        string token = await TokenAsync();
        string searchId = SeedSearch(Paper("arxiv", "allowed"));
        using var response = await PostAsync("/PaperSearch/Save", token, new()
        {
            ["searchId"] = searchId,
            ["sourceId"] = "arxiv",
            ["externalId"] = "not-allowed"
        }, ajax: true);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        imports.VerifyNoOtherCalls();
    }

    [Test]
    public async Task BulkImport_ValidKeys_InvokesOnlySelectedProviders()
    {
        string token = await TokenAsync();
        string searchId = SeedSearch(Paper("arxiv", "a1"), Paper("crossref", "10.1234/b"));
        imports.Setup(s => s.ImportFromArxivAsync("a1", "test-user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaperImportResult.Imported(1));
        imports.Setup(s => s.ImportFromCrossrefAsync("10.1234/b", "test-user", It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaperImportResult.Duplicate(2));
        using var response = await PostAsync("/PaperSearch/SaveSelected", token, new()
        {
            ["searchId"] = searchId,
            ["selectedPapers[0]"] = "arxiv:a1",
            ["selectedPapers[1]"] = "crossref:10.1234/b"
        });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        imports.VerifyAll();
    }

    [Test]
    public async Task BulkImport_InvalidKey_RejectsEntireRequest()
    {
        string token = await TokenAsync();
        string searchId = SeedSearch(Paper("arxiv", "a1"));
        using var response = await PostAsync("/PaperSearch/SaveSelected", token, new()
        {
            ["searchId"] = searchId,
            ["selectedPapers[0]"] = "arxiv:a1",
            ["selectedPapers[1]"] = "arxiv:injected"
        });
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
        imports.VerifyNoOtherCalls();
    }
}
}

