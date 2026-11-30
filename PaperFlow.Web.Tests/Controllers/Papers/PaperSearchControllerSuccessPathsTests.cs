namespace PaperFlow.Web.Tests.Controllers.Papers
{
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.Extensions.Caching.Memory;
    using Microsoft.Extensions.Logging.Abstractions;
    using Moq;
    using NUnit.Framework;
    using PaperFlow.Services.Interfaces.Papers;
    using PaperFlow.Services.Interfaces.Search;
    using PaperFlow.Services.Models.Papers;
    using PaperFlow.Services.Models.Search;
    using PaperFlow.Web.Controllers;
    using PaperFlow.Web.Tests.Infrastructure;
    using PaperFlow.Web.ViewModels.Papers;




[TestFixture]
public sealed class PaperSearchControllerSuccessPathsTests
{
    private static readonly CancellationToken Token = CancellationToken.None;
    private Mock<IPaperSearchService> search = null!;
    private Mock<IPaperImportService> imports = null!;
    private Mock<IPaperSavedStatusService> statuses = null!;
    private IMemoryCache cache = null!;

    [SetUp]
    public void Setup()
    {
        search = new Mock<IPaperSearchService>(MockBehavior.Strict);
        imports = new Mock<IPaperImportService>(MockBehavior.Strict);
        statuses = new Mock<IPaperSavedStatusService>(MockBehavior.Strict);
        cache = new MemoryCache(new MemoryCacheOptions());
    }

    [TearDown]
    public void Cleanup() => cache.Dispose();

    private PaperSearchController Controller(string? user = "alice") =>
        ControllerTestContext.Attach(new PaperSearchController(
            search.Object, imports.Object, statuses.Object, cache,
            NullLogger<PaperSearchController>.Instance), user);

    private static PaperSearchResult Paper(string source, string id, string? doi = null) =>
        new() { SourceName = source, ExternalId = id, Title = "Paper " + id, Doi = doi };

    private PaperSearchViewModel Cached(string searchId, params PaperSearchResult[] papers)
    {
        var model = new PaperSearchViewModel
        {
            SearchId = searchId,
            SelectedSources = ["arxiv"],
            Results = papers.ToList(),
            MaxResults = 2,
            HasSearched = true,
            HasMoreResults = true,
            NextStart = 2
        };
        cache.Set($"PaperFlow:Search:alice:{searchId}", model);
        return model;
    }

    private void SetupSavedStatus(HashSet<string>? arxiv = null,
        HashSet<string>? crossref = null, HashSet<string>? openalex = null)
    {
        statuses.Setup(s => s.GetSavedArxivIdsAsync("alice",
                It.IsAny<IReadOnlyCollection<string>>(), Token))
            .ReturnsAsync(() => new HashSet<string>(arxiv ?? [], StringComparer.OrdinalIgnoreCase));
        statuses.Setup(s => s.GetSavedCrossrefIdsAsync("alice",
                It.IsAny<IReadOnlyCollection<string>>(), Token))
            .ReturnsAsync(() => new HashSet<string>(crossref ?? [], StringComparer.OrdinalIgnoreCase));
        statuses.Setup(s => s.GetSavedOpenAlexIdsAsync("alice",
                It.IsAny<IReadOnlyCollection<PaperSearchResult>>(), Token))
            .ReturnsAsync(() => new HashSet<string>(openalex ?? [], StringComparer.OrdinalIgnoreCase));
    }

    [Test]
    public async Task Index_ExecutedSearch_CachesResultsAndMarksSavedPaper()
    {
        var model = new PaperSearchViewModel { SelectedSources = ["arxiv", "ARXIV"], MaxResults = 2 };
        search.Setup(s => s.GetEnabledProviderIdsAsync(Token))
            .ReturnsAsync(["arxiv"]);
        search.Setup(s => s.SearchAsync(It.IsAny<PaperSearchCriteria>(),
                It.IsAny<IReadOnlyCollection<string>>(), Token))
            .ReturnsAsync(new MultiSourceSearchResult { Papers = [Paper("arxiv", "a1"), Paper("arxiv", "a2")] });
        SetupSavedStatus(arxiv: ["a1"]);

        var action = await Controller().Index(model, execute: true, searchId: null, cancellationToken: Token);

        Assert.That(action, Is.InstanceOf<ViewResult>());
        Assert.Multiple(() =>
        {
            Assert.That(model.HasSearched, Is.True);
            Assert.That(model.SearchId, Is.Not.Empty);
            Assert.That(model.HasMoreResults, Is.True);
            Assert.That(model.NextStart, Is.EqualTo(2));
            Assert.That(model.SelectedSources, Is.EqualTo(new[] { "arxiv" }));
            Assert.That(model.SavedExternalIds, Does.Contain("a1"));
        });
        Assert.That(cache.TryGetValue($"PaperFlow:Search:alice:{model.SearchId}", out PaperSearchViewModel? stored), Is.True);
        Assert.That(stored, Is.SameAs(model));
        search.Verify(s => s.SearchAsync(It.IsAny<PaperSearchCriteria>(),
            It.Is<IReadOnlyCollection<string>>(x => x.Count == 1 && x.Contains("arxiv")), Token), Times.Once);
    }

    [Test]
    public async Task Index_RestoreCachedSearch_DoesNotCallExternalSearch_RefreshesSavedStatus()
    {
        var cached = Cached("restore", Paper("arxiv", "a1"));
        cached.SavedExternalIds.Add("stale");
        search.Setup(s => s.GetEnabledProviderIdsAsync(Token)).ReturnsAsync(["arxiv"]);
        SetupSavedStatus(arxiv: ["a1"]);

        var result = await Controller().Index(new PaperSearchViewModel(), false, "restore", Token);

        Assert.That(result, Is.InstanceOf<ViewResult>());
        Assert.That(((ViewResult)result).Model, Is.SameAs(cached));
        Assert.That(cached.SavedExternalIds, Is.EquivalentTo(new[] { "a1" }));
        search.Verify(s => s.SearchAsync(It.IsAny<PaperSearchCriteria>(),
            It.IsAny<IReadOnlyCollection<string>>(), Token), Times.Never);
    }

    [Test]
    public async Task Index_ProviderFailureWithNoResults_ShowsErrorAndDisablesPagination()
    {
        var model = new PaperSearchViewModel { SelectedSources = ["arxiv"], MaxResults = 2 };
        search.Setup(s => s.GetEnabledProviderIdsAsync(Token)).ReturnsAsync(["arxiv"]);
        search.Setup(s => s.SearchAsync(It.IsAny<PaperSearchCriteria>(),
                It.IsAny<IReadOnlyCollection<string>>(), Token))
            .ReturnsAsync(new MultiSourceSearchResult { FailedSources = ["arxiv"] });
        SetupSavedStatus();

        var result = await Controller().Index(model, true, null, Token);

        Assert.That(result, Is.InstanceOf<ViewResult>());
        Assert.Multiple(() =>
        {
            Assert.That(model.ErrorMessage, Is.Not.Empty);
            Assert.That(model.HasMoreResults, Is.False);
            Assert.That(model.FailedSources, Does.Contain("arxiv"));
        });
    }

    [Test]
    public async Task LoadMore_DeduplicatesExistingDoiAndAddsOnlyNewPapers()
    {
        var cached = Cached("next", Paper("arxiv", "old", "10.1234/same"));
        search.Setup(s => s.SearchAsync(
            It.Is<PaperSearchCriteria>(c => c.Start == 2 && c.MaxResults == 2),
            It.Is<IReadOnlyCollection<string>>(x => x.Contains("arxiv")), Token))
            .ReturnsAsync(new MultiSourceSearchResult
            {
                Papers = [Paper("arxiv", "duplicate", "https://doi.org/10.1234/SAME"),
                          Paper("arxiv", "new", "10.1234/new")]
            });
        SetupSavedStatus();
        var controller = Controller();

        var result = await controller.LoadMore("next", Token);

        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
        Assert.Multiple(() =>
        {
            Assert.That(cached.Results.Select(x => x.ExternalId), Is.EquivalentTo(new[] { "old", "new" }));
            Assert.That(cached.NextStart, Is.EqualTo(4));
            Assert.That(cached.HasMoreResults, Is.True);
            Assert.That(controller.TempData["InfoMessage"], Does.Contain("1 additional"));
        });
        search.VerifyAll();
    }

    [Test]
    public async Task LoadMore_EmptyNextPage_DisablesLoadMore()
    {
        var cached = Cached("empty", Paper("arxiv", "old"));
        search.Setup(s => s.SearchAsync(It.IsAny<PaperSearchCriteria>(),
            It.IsAny<IReadOnlyCollection<string>>(), Token))
            .ReturnsAsync(new MultiSourceSearchResult());
        SetupSavedStatus();

        await Controller().LoadMore("empty", Token);

        Assert.That(cached.HasMoreResults, Is.False);
        Assert.That(cached.NextStart, Is.EqualTo(4));
        Assert.That(cached.Results, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task LoadMore_ProviderFailure_PreservesPreviouslyLoadedPapers()
    {
        var cached = Cached("failed", Paper("arxiv", "old"));
        search.Setup(s => s.SearchAsync(It.IsAny<PaperSearchCriteria>(),
            It.IsAny<IReadOnlyCollection<string>>(), Token))
            .ReturnsAsync(new MultiSourceSearchResult { FailedSources = ["arxiv"] });
        SetupSavedStatus();
        var controller = Controller();

        await controller.LoadMore("failed", Token);

        Assert.That(cached.Results.Select(p => p.ExternalId), Is.EqualTo(new[] { "old" }));
        Assert.That(cached.HasMoreResults, Is.False);
        Assert.That(controller.TempData["ErrorMessage"], Is.Not.Null);
    }

    [TestCase("arxiv", "a1")]
    [TestCase("crossref", "10.1234/test")]
    [TestCase("openalex", "W123")]
    public async Task Save_ValidPaper_CallsCorrectProviderAndMarksCachedPaperSaved(string source, string id)
    {
        var cached = Cached("save", Paper(source, id));
        SetupImport(source, id, PaperImportResult.Imported(42));
        var controller = Controller();

        var result = await controller.Save(source, id, "save", Token);

        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(cached.SavedExternalIds, Does.Contain(id));
        Assert.That(controller.TempData["SuccessMessage"], Is.EqualTo("Paper successfully saved."));
        imports.VerifyAll();
    }

    [Test]
    public async Task Save_AjaxSuccessfulImport_ReturnsJsonWithoutLeavingSuccessTempData()
    {
        var cached = Cached("ajax", Paper("arxiv", "a1"));
        SetupImport("arxiv", "a1", PaperImportResult.Imported(12));
        var controller = Controller();
        controller.Request.Headers["X-Requested-With"] = "XMLHttpRequest";

        var result = await controller.Save("arxiv", "a1", "ajax", Token);

        Assert.That(result, Is.InstanceOf<JsonResult>());
        Assert.That(cached.SavedExternalIds, Does.Contain("a1"));
        Assert.That(controller.TempData.ContainsKey("SuccessMessage"), Is.False);
        Assert.That(((JsonResult)result).Value?.ToString(), Is.Not.Null);
    }

    [Test]
    public async Task Save_DuplicatePaper_AjaxStillReportsSuccessAndAlreadySaved()
    {
        var cached = Cached("duplicate", Paper("crossref", "doi-1"));
        SetupImport("crossref", "doi-1", PaperImportResult.Duplicate(25));
        var controller = Controller();
        controller.Request.Headers["X-Requested-With"] = "XMLHttpRequest";

        var result = await controller.Save("crossref", "doi-1", "duplicate", Token);

        Assert.That(result, Is.InstanceOf<JsonResult>());
        Assert.That(cached.SavedExternalIds, Does.Contain("doi-1"));
        Assert.That(controller.TempData.ContainsKey("InfoMessage"), Is.False);
    }

    [Test]
    public async Task Save_ImportNotFound_RedirectsAndKeepsPaperUnsaved()
    {
        var cached = Cached("notfound", Paper("arxiv", "missing"));
        SetupImport("arxiv", "missing", PaperImportResult.NotFound());
        var controller = Controller();

        var result = await controller.Save("arxiv", "missing", "notfound", Token);

        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(cached.SavedExternalIds, Does.Not.Contain("missing"));
        Assert.That(controller.TempData["ErrorMessage"], Is.Not.Null);
    }

    [Test]
    public async Task SaveSelected_MixedOutcomes_ProducesAccurateSummaryAndTracksFailedIds()
    {
        var cached = Cached("bulk",
            Paper("arxiv", "new"), Paper("crossref", "exists"),
            Paper("openalex", "failed"), Paper("arxiv", "skip"));
        cached.SavedExternalIds.Add("skip");
        SetupImport("arxiv", "new", PaperImportResult.Imported(11));
        SetupImport("crossref", "exists", PaperImportResult.Duplicate(12));
        SetupImport("openalex", "failed", PaperImportResult.NotFound());
        var controller = Controller();

        var result = await controller.SaveSelected("bulk",
            ["arxiv:new", "crossref:exists", "openalex:failed", "arxiv:skip"], Token);

        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(controller.TempData["BulkImportSummary"],
            Is.EqualTo("Bulk import: 1 imported, 1 already in library, 1 previously saved in this search, 1 failed."));
        Assert.That(controller.TempData["BulkImportFailures"], Does.Contain("failed"));
        Assert.That(cached.SavedExternalIds, Is.SupersetOf(new[] { "skip", "new", "exists" }));
        Assert.That(cached.SavedExternalIds, Does.Not.Contain("failed"));
        imports.VerifyAll();
    }

    [Test]
    public async Task SaveSelected_RepeatedSelection_ImportsOnlyOnce()
    {
        var cached = Cached("repeated", Paper("arxiv", "a1"));
        SetupImport("arxiv", "a1", PaperImportResult.Imported(1));
        var controller = Controller();

        await controller.SaveSelected("repeated", ["arxiv:a1", "arxiv:a1"], Token);

        Assert.That(controller.TempData["BulkImportSummary"], Does.Contain("1 imported"));
        Assert.That(cached.SavedExternalIds, Does.Contain("a1"));
        imports.VerifyAll();
    }

    private void SetupImport(string source, string id, PaperImportResult result)
    {
        switch (source)
        {
            case "arxiv":
                imports.Setup(s => s.ImportFromArxivAsync(id, "alice", Token)).ReturnsAsync(result);
                break;
            case "crossref":
                imports.Setup(s => s.ImportFromCrossrefAsync(id, "alice", Token)).ReturnsAsync(result);
                break;
            case "openalex":
                imports.Setup(s => s.ImportFromOpenAlexAsync(id, "alice", Token)).ReturnsAsync(result);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(source));
        }
    }
}
}

