namespace PaperFlow.Web.Tests.Controllers.Papers
{
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.Extensions.Caching.Memory;
    using Microsoft.Extensions.Logging.Abstractions;
    using Moq;
    using NUnit.Framework;
    using PaperFlow.Services.Interfaces.Papers;
    using PaperFlow.Services.Interfaces.Search;
    using PaperFlow.Services.Models.Search;
    using PaperFlow.Web.Controllers;
    using PaperFlow.Web.Tests.Infrastructure;
    using PaperFlow.Web.ViewModels.Papers;




/// <summary>
/// WEB-T5: real controller branches for cache ownership, bulk selection validation
/// and guarded imports. No HTTP test factory and no external provider calls.
/// </summary>
[TestFixture]
public sealed class PaperSearchControllerCacheSecurityTests
{
    private static readonly CancellationToken Token = CancellationToken.None;
    private Mock<IPaperSearchService> search = null!;
    private Mock<IPaperImportService> import = null!;
    private Mock<IPaperSavedStatusService> saved = null!;
    private IMemoryCache cache = null!;

    [SetUp]
    public void SetUp()
    {
        search = new Mock<IPaperSearchService>(MockBehavior.Strict);
        import = new Mock<IPaperImportService>(MockBehavior.Strict);
        saved = new Mock<IPaperSavedStatusService>(MockBehavior.Strict);
        cache = new MemoryCache(new MemoryCacheOptions());
    }

    [TearDown]
    public void TearDown() => cache.Dispose();

    private PaperSearchController Controller(string? userId = "alice") =>
        ControllerTestContext.Attach(
            new PaperSearchController(search.Object, import.Object, saved.Object,
                cache, NullLogger<PaperSearchController>.Instance), userId);

    private PaperSearchViewModel CacheSearch(string userId = "alice", string searchId = "test-session")
    {
        var model = new PaperSearchViewModel
        {
            SearchId = searchId,
            Results = new List<PaperSearchResult>
            {
                new() { SourceName = "arxiv", ExternalId = "1234.5678", Title = "Trusted paper" }
            }
        };
        cache.Set($"PaperFlow:Search:{userId}:{searchId}", model);
        return model;
    }

    [Test]
    public async Task LoadMore_ExpiredSearch_RedirectsAndDoesNotCallProviders()
    {
        var controller = Controller();
        var result = await controller.LoadMore("missing-session", Token);
        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(controller.TempData["ErrorMessage"], Is.Not.Null);
        search.VerifyNoOtherCalls();
    }

    [Test]
    public async Task LoadMore_CachedSearchWithoutMoreResults_RedirectsWithoutProviderCall()
    {
        CacheSearch().HasMoreResults = false;
        var result = await Controller().LoadMore("test-session", Token);
        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
        search.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Save_AnotherUsersCachedResults_CannotBeImported()
    {
        CacheSearch(userId: "bob");
        var controller = Controller(userId: "alice");
        var result = await controller.Save("arxiv", "1234.5678", "test-session", Token);
        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(controller.TempData["ErrorMessage"], Is.Not.Null);
        import.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Save_UnsupportedProvider_IsRejectedBeforeImport()
    {
        CacheSearch();
        var controller = Controller();
        var result = await controller.Save("untrusted", "1234.5678", "test-session", Token);
        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(controller.TempData["ErrorMessage"], Is.EqualTo("Unsupported research source."));
        import.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Save_ValidProviderButUnknownPaper_IsRejectedBeforeImport()
    {
        CacheSearch();
        var controller = Controller();
        var result = await controller.Save("arxiv", "injected-id", "test-session", Token);
        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(controller.TempData["ErrorMessage"], Is.EqualTo("Invalid selected paper."));
        import.VerifyNoOtherCalls();
    }

    [Test]
    public async Task SaveSelected_EmptySelection_DoesNotCallImport()
    {
        CacheSearch();
        var controller = Controller();
        var result = await controller.SaveSelected("test-session", new List<string>(), Token);
        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(controller.TempData["InfoMessage"], Is.Not.Null);
        import.VerifyNoOtherCalls();
    }

    [Test]
    public async Task SaveSelected_MoreThan50Entries_RejectsRequestBeforeImport()
    {
        CacheSearch();
        var controller = Controller();
        var selections = Enumerable.Range(0, 51).Select(i => $"arxiv:{i}").ToList();
        var result = await controller.SaveSelected("test-session", selections, Token);
        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(controller.TempData["ErrorMessage"], Does.Contain("50"));
        import.VerifyNoOtherCalls();
    }

    [Test]
    public async Task SaveSelected_InjectedKey_RejectsEntireRequest()
    {
        CacheSearch();
        var controller = Controller();
        var selection = new List<string> { "arxiv:1234.5678", "arxiv:injected" };
        var result = await controller.SaveSelected("test-session", selection, Token);
        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(controller.TempData["ErrorMessage"], Is.EqualTo("Invalid paper selection. Please try again."));
        import.VerifyNoOtherCalls();
    }

    [Test]
    public async Task SaveSelected_AlreadySavedPaper_IsSkippedWithoutImport()
    {
        CacheSearch().SavedExternalIds.Add("1234.5678");
        var controller = Controller();
        var result = await controller.SaveSelected("test-session", new List<string> { "arxiv:1234.5678" }, Token);
        Assert.That(result, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(controller.TempData["BulkImportSummary"], Does.Contain("1 previously saved"));
        import.VerifyNoOtherCalls();
    }
}
}

