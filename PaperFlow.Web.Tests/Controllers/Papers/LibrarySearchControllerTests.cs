namespace PaperFlow.Web.Tests.Controllers.Papers
{ 

using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;
using PaperFlow.Data;
using PaperFlow.Data.Models;
using PaperFlow.Web.Controllers;

[TestFixture]
public sealed class LibrarySearchControllerTests
{
    private PowerFlowDbContext db = null!;

    [SetUp]
    public void SetUp()
    {
        db = new PowerFlowDbContext(new DbContextOptionsBuilder<PowerFlowDbContext>()
            .UseInMemoryDatabase($"library-search-{Guid.NewGuid():N}").Options);
        db.Papers.AddRange(
            new Paper { UserId = "alice", Title = "Mobile robotics", Abstract = "autonomous navigation" },
            new Paper { UserId = "bob", Title = "Mobile robotics - private", Abstract = "autonomous navigation" });
        db.SaveChanges();
    }

    [TearDown]
    public void TearDown() => db.Dispose();

    private LibrarySearchController Controller(string? userId = "alice")
    {
        var http = new DefaultHttpContext();
        if (userId != null)
            http.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId)], "Test"));
        return new LibrarySearchController(db)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            Url = Mock.Of<IUrlHelper>()
        };
    }

    [Test]
    public async Task Suggest_Anonymous_ReturnsUnauthorized()
    {
        Assert.That(await Controller(null).Suggest("robot", CancellationToken.None), Is.InstanceOf<UnauthorizedResult>());
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("x")]
    public async Task Suggest_TooShort_ReturnsEmptySuccess(string? query)
    {
        Assert.That(await Controller().Suggest(query, CancellationToken.None), Is.InstanceOf<OkObjectResult>());
    }

    [Test]
    public async Task Suggest_OverlyLongQuery_ReturnsBadRequest()
    {
        Assert.That(await Controller().Suggest(new string('x', 201), CancellationToken.None),
            Is.InstanceOf<BadRequestObjectResult>());
    }

    [Test]
    public async Task Suggest_PaperFromOtherUser_DoesNotLeakPrivateTitle()
    {
        var action = await Controller().Suggest("robotics", CancellationToken.None);
        Assert.That(action, Is.InstanceOf<OkObjectResult>());
        var payload = ((OkObjectResult)action).Value!;
        var json = System.Text.Json.JsonSerializer.Serialize(payload);
        Assert.That(json, Does.Contain("Mobile robotics"));
        Assert.That(json, Does.Not.Contain("private"));
    }
}
}
