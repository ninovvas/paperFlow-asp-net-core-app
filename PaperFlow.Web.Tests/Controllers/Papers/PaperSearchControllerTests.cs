namespace PaperFlow.Web.Tests.Controllers.Papers
{

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;
using PaperFlow.Services.Interfaces.Papers;
using PaperFlow.Services.Interfaces.Search;
using PaperFlow.Web.Controllers;
using PaperFlow.Web.Tests.Infrastructure;
using PaperFlow.Web.ViewModels.Papers;

[TestFixture]
public sealed class PaperSearchControllerTests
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

    private PaperSearchController Controller(string? userId = "alice") => ControllerTestContext.Attach(
        new PaperSearchController(search.Object, import.Object, saved.Object,
            cache, NullLogger<PaperSearchController>.Instance), userId);

    [Test]
    public async Task Index_InitialRequest_OnlyShowsEnabledProviders()
    {
        search.Setup(s => s.GetEnabledProviderIdsAsync(Token))
            .ReturnsAsync(new List<string> { "crossref" });
        var model = new PaperSearchViewModel { SelectedSources = ["arxiv"] };
        var controller = Controller();

        var action = await controller.Index(model, false, null, Token);

        Assert.That(action, Is.InstanceOf<ViewResult>());
        Assert.That(model.SelectedSources, Is.EqualTo(new[] { "crossref" }));
        Assert.That(model.AvailableSources, Is.EqualTo(new[] { "crossref" }));
        search.VerifyAll();
    }

    [Test]
    public async Task Index_NoEnabledProviders_LeavesProviderSelectionEmpty()
    {
        search.Setup(s => s.GetEnabledProviderIdsAsync(Token))
            .ReturnsAsync(new List<string>());
        var model = new PaperSearchViewModel();

        var action = await Controller().Index(model, false, null, Token);

        Assert.That(action, Is.InstanceOf<ViewResult>());
        Assert.That(model.SelectedSources, Is.Empty);
        search.VerifyAll();
    }

    [Test]
    public async Task Index_SearchWithNoSelectedProvider_RejectsBeforeExternalApi()
    {
        search.Setup(s => s.GetEnabledProviderIdsAsync(Token))
            .ReturnsAsync(new List<string> { "crossref" });
        var model = new PaperSearchViewModel { SelectedSources = [] };
        var controller = Controller();

        var action = await controller.Index(model, true, null, Token);

        Assert.That(action, Is.InstanceOf<ViewResult>());
        Assert.That(controller.ModelState.IsValid, Is.False);
        search.VerifyAll();
    }

    [Test]
    public async Task Index_RestoreUnknownSearchId_RedirectsWithoutCallingProvider()
    {
        var controller = Controller();
        var action = await controller.Index(new PaperSearchViewModel(), false, "missing-token", Token);
        Assert.That(action, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(controller.TempData["InfoMessage"], Is.Not.Null);
        search.VerifyNoOtherCalls();
    }

    [Test]
    [Property("Requirement", "REQ-SEC-SEARCH-TAMPERING")]
    public async Task Save_ExpiredSearch_AjaxReturnsBadRequestWithoutImport()
    {
        var controller = Controller();
        controller.Request.Headers["X-Requested-With"] = "XMLHttpRequest";

        var action = await controller.Save("crossref", "10.1000/fake", "unknown", Token);

        Assert.That(action, Is.InstanceOf<BadRequestObjectResult>());
        import.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Save_ExpiredSearch_NonAjaxRedirects()
    {
        var controller = Controller();
        var action = await controller.Save("crossref", "10.1000/fake", "unknown", Token);
        Assert.That(action, Is.InstanceOf<RedirectToActionResult>());
        import.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Save_WithoutUser_ChallengesBeforeImport()
    {
        var controller = Controller(null);
        Assert.That(await controller.Save("arxiv", "1", null, Token), Is.InstanceOf<ChallengeResult>());
        import.VerifyNoOtherCalls();
    }

    [Test]
    public async Task SaveSelected_WithoutSearchSession_RejectsSelection()
    {
        var controller = Controller();
        var action = await controller.SaveSelected(null, ["arxiv:fake"], Token);
        Assert.That(action, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(controller.TempData["ErrorMessage"], Is.Not.Null);
        import.VerifyNoOtherCalls();
    }

    [Test]
    public async Task SaveSelected_WithoutUser_Challenges()
    {
        var controller = Controller(null);
        Assert.That(await controller.SaveSelected(null, null, Token), Is.InstanceOf<ChallengeResult>());
        import.VerifyNoOtherCalls();
    }
}
}

