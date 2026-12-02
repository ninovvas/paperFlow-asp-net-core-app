namespace PaperFlow.Web.Tests.Controllers.Papers
{
    using Microsoft.Extensions.Caching.Memory;
    using Microsoft.Extensions.Logging.Abstractions;
    using Moq;
    using NUnit.Framework;
    using PaperFlow.Services.Interfaces.Papers;
    using PaperFlow.Services.Interfaces.Search;
    using PaperFlow.Services.Models.Papers;
    using PaperFlow.Services.Models.Search;
    using PaperFlow.Web.Controllers;
    using PaperFlow.Web.Notifications;
    using PaperFlow.Web.Tests.Infrastructure;
    using PaperFlow.Web.ViewModels.Papers;


[TestFixture]
public sealed class PaperImportNotificationControllerTests
{
    private Mock<IPaperSearchService> search = null!;
    private Mock<IPaperImportService> imports = null!;
    private Mock<IPaperSavedStatusService> statuses = null!;
    private Mock<IPaperImportNotifier> notifier = null!;
    private IMemoryCache cache = null!;

    [SetUp]
    public void SetUp()
    {
        search = new Mock<IPaperSearchService>(MockBehavior.Strict);
        imports = new Mock<IPaperImportService>(MockBehavior.Strict);
        statuses = new Mock<IPaperSavedStatusService>(MockBehavior.Strict);
        notifier = new Mock<IPaperImportNotifier>(MockBehavior.Strict);
        cache = new MemoryCache(new MemoryCacheOptions());
    }

    [TearDown]
    public void TearDown() => cache.Dispose();

    private PaperSearchController CreateController(string userId = "alice") =>
        ControllerTestContext.Attach(new PaperSearchController(
            search.Object, imports.Object, statuses.Object, cache,
            NullLogger<PaperSearchController>.Instance, notifier.Object), userId);

    private void Cache(string id, params (string source, string externalId)[] papers)
    {
        cache.Set($"PaperFlow:Search:alice:{id}", new PaperSearchViewModel
        {
            SearchId = id,
            SelectedSources = ["arxiv", "crossref", "openalex"],
            Results = papers.Select(p => new PaperSearchResult
            {
                SourceName = p.source,
                ExternalId = p.externalId,
                Title = "Test " + p.externalId
            }).ToList(),
            HasSearched = true
        });
    }

    [Test]
    public async Task Save_NewPaper_NotifiesCorrectUserExactlyOnce()
    {
        Cache("single", ("arxiv", "a1"));
        imports.Setup(x => x.ImportFromArxivAsync("a1", "alice", CancellationToken.None))
            .ReturnsAsync(PaperImportResult.Imported(1));
        notifier.Setup(x => x.ImportedAsync("alice", 1, CancellationToken.None))
            .Returns(Task.CompletedTask);

        await CreateController().Save("arxiv", "a1", "single", CancellationToken.None);

        notifier.Verify(x => x.ImportedAsync("alice", 1, CancellationToken.None), Times.Once);
        imports.VerifyAll();
        notifier.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Save_DuplicatePaper_DoesNotNotify()
    {
        Cache("duplicate", ("crossref", "doi1"));
        imports.Setup(x => x.ImportFromCrossrefAsync("doi1", "alice", CancellationToken.None))
            .ReturnsAsync(PaperImportResult.Duplicate(2));

        await CreateController().Save("crossref", "doi1", "duplicate", CancellationToken.None);

        notifier.VerifyNoOtherCalls();
        imports.VerifyAll();
    }

    [Test]
    public async Task Save_ProviderNotFound_DoesNotNotify()
    {
        Cache("missing", ("openalex", "W123"));
        imports.Setup(x => x.ImportFromOpenAlexAsync("W123", "alice", CancellationToken.None))
            .ReturnsAsync(PaperImportResult.NotFound());

        await CreateController().Save("openalex", "W123", "missing", CancellationToken.None);

        notifier.VerifyNoOtherCalls();
        imports.VerifyAll();
    }

    [Test]
    public async Task Save_InvalidSearchId_NeverImportsOrNotifies()
    {
        await CreateController().Save("arxiv", "a1", "expired", CancellationToken.None);

        imports.VerifyNoOtherCalls();
        notifier.VerifyNoOtherCalls();
    }

    [Test]
    public async Task SaveSelected_MixedResults_NotifiesOnlyNewlyImportedCount()
    {
        Cache("bulk", ("arxiv", "new"), ("crossref", "exists"), ("openalex", "bad"));
        imports.Setup(x => x.ImportFromArxivAsync("new", "alice", CancellationToken.None))
            .ReturnsAsync(PaperImportResult.Imported(3));
        imports.Setup(x => x.ImportFromCrossrefAsync("exists", "alice", CancellationToken.None))
            .ReturnsAsync(PaperImportResult.Duplicate(4));
        imports.Setup(x => x.ImportFromOpenAlexAsync("bad", "alice", CancellationToken.None))
            .ReturnsAsync(PaperImportResult.NotFound());
        notifier.Setup(x => x.ImportedAsync("alice", 1, CancellationToken.None))
            .Returns(Task.CompletedTask);

        await CreateController().SaveSelected("bulk",
            ["arxiv:new", "crossref:exists", "openalex:bad"], CancellationToken.None);

        notifier.Verify(x => x.ImportedAsync("alice", 1, CancellationToken.None), Times.Once);
        notifier.VerifyNoOtherCalls();
        imports.VerifyAll();
    }

    [Test]
    public async Task SaveSelected_OnlyDuplicates_DoesNotNotify()
    {
        Cache("bulk-duplicates", ("arxiv", "exists"));
        imports.Setup(x => x.ImportFromArxivAsync("exists", "alice", CancellationToken.None))
            .ReturnsAsync(PaperImportResult.Duplicate(4));

        await CreateController().SaveSelected("bulk-duplicates",
            ["arxiv:exists"], CancellationToken.None);

        notifier.VerifyNoOtherCalls();
        imports.VerifyAll();
    }
}
}
