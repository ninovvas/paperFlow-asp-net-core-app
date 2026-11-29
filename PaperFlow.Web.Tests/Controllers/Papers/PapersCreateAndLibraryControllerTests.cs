namespace PaperFlow.Web.Tests.Controllers.Papers
{
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using PaperFlow.Data;
using PaperFlow.Data.Models;
using PaperFlow.Web.Controllers;
using PaperFlow.Web.Tests.Infrastructure;
using PaperFlow.Web.ViewModels.Papers;

[TestFixture]
public sealed class PapersCreateAndLibraryControllerTests
{
    private PowerFlowDbContext db = null!;
    private static readonly CancellationToken Token = CancellationToken.None;

    [SetUp]
    public void SetUp()
    {
        db = new PowerFlowDbContext(new DbContextOptionsBuilder<PowerFlowDbContext>()
            .UseInMemoryDatabase($"papers-create-{Guid.NewGuid():N}").Options);
    }

    [TearDown]
    public void TearDown() => db.Dispose();

    private PapersController Controller() => ControllerTestContext.Attach(new PapersController(db));
    private static PaperCreateViewModel ValidInput(string title = "New robotics research") => new() { Title = title };

    [Test]
    public void CreateGet_ReturnsNewModel()
    {
        var action = Controller().Create();
        Assert.That(action, Is.InstanceOf<ViewResult>());
        Assert.That(((ViewResult)action).Model, Is.InstanceOf<PaperCreateViewModel>());
    }

    [Test]
    public async Task CreatePost_InvalidModelState_DoesNotSave()
    {
        var controller = Controller();
        controller.ModelState.AddModelError("Title", "Required");
        Assert.That(await controller.Create(ValidInput(), Token), Is.InstanceOf<ViewResult>());
        Assert.That(await db.Papers.CountAsync(), Is.Zero);
    }

    [Test]
    public async Task CreatePost_ValidMetadata_CreatesOnlyForCurrentUser()
    {
        var controller = Controller();
        var action = await controller.Create(new PaperCreateViewModel
        {
            Title = "  Navigation research  ",
            Authors = "Alice, Bob, alice",
            Categories = "Robotics, AI",
            Doi = "10.1234/nav"
        }, Token);

        Assert.That(action, Is.InstanceOf<RedirectToActionResult>());
        var paper = await db.Papers.Include(p => p.PaperAuthors).Include(p => p.PaperCategories).SingleAsync();
        Assert.Multiple(() =>
        {
            Assert.That(paper.UserId, Is.EqualTo("alice"));
            Assert.That(paper.Title, Is.EqualTo("Navigation research"));
            Assert.That(paper.PaperAuthors.Count, Is.EqualTo(2));
            Assert.That(paper.PaperCategories.Count, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task CreatePost_DuplicateTitleForSameUser_IsRejected()
    {
        db.Papers.Add(new Paper { UserId = "alice", Title = "New robotics research" });
        await db.SaveChangesAsync();
        var controller = Controller();
        Assert.That(await controller.Create(ValidInput(), Token), Is.InstanceOf<ViewResult>());
        Assert.That(controller.ModelState.IsValid, Is.False);
        Assert.That(await db.Papers.CountAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task CreatePost_SameTitleForDifferentUser_IsAllowed()
    {
        db.Papers.Add(new Paper { UserId = "bob", Title = "New robotics research" });
        await db.SaveChangesAsync();
        var action = await Controller().Create(ValidInput(), Token);
        Assert.That(action, Is.InstanceOf<RedirectToActionResult>());
        Assert.That(await db.Papers.CountAsync(p => p.UserId == "alice"), Is.EqualTo(1));
    }

    [Test]
    public async Task LibraryIndex_ShowsOnlyCurrentUsersPapers()
    {
        db.Papers.AddRange(
            new Paper { UserId = "alice", Title = "Alice paper" },
            new Paper { UserId = "bob", Title = "Private Bob paper" });
        await db.SaveChangesAsync();

        var action = await Controller().Index(new PaperLibraryQuery(), Token);

        Assert.That(action, Is.InstanceOf<ViewResult>());
        var model = (PaperLibraryViewModel)((ViewResult)action).Model!;
        Assert.That(model.TotalPapers, Is.EqualTo(1));
        Assert.That(model.Papers.Select(p => p.Title), Is.EqualTo(new[] { "Alice paper" }));
    }

    [Test]
    public async Task LibraryIndex_SearchCannotIncludeOtherUsersPapers()
    {
        db.Papers.AddRange(
            new Paper { UserId = "alice", Title = "Alice personal paper" },
            new Paper { UserId = "bob", Title = "Protected robotics paper" });
        await db.SaveChangesAsync();

        var action = await Controller().Index(new PaperLibraryQuery { Search = "robotics" }, Token);

        var model = (PaperLibraryViewModel)((ViewResult)action).Model!;
        Assert.That(model.FilteredCount, Is.Zero);
    }
}
}

