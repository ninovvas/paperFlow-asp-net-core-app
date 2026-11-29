namespace PaperFlow.Web.Tests.Controllers.Papers
{
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.Extensions.Logging.Abstractions;
    using Moq;
    using NUnit.Framework;
    using PaperFlow.Services.Interfaces.Papers;
    using PaperFlow.Services.Models.Papers;
    using PaperFlow.Web.Controllers;
    using PaperFlow.Web.Tests.Infrastructure;


[TestFixture]
public sealed class PaperDetailsControllerTests
{
    private static readonly CancellationToken Token = CancellationToken.None;

    [Test]
    [Property("Requirement", "REQ-WEB-PAPER-DETAILS-AUTH")]
    public async Task Details_WithoutIdentity_ChallengesWithoutQueryingService()
    {
        var service = new Mock<IPaperDetailsService>(MockBehavior.Strict);
        var controller = ControllerTestContext.Attach(
            new PaperDetailsController(service.Object, NullLogger<PaperDetailsController>.Instance), null);

        var action = await controller.Details(42, Token);

        Assert.That(action, Is.InstanceOf<ChallengeResult>());
        service.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Details_AbsentOrOtherUsersPaper_ReturnsNotFound()
    {
        var service = new Mock<IPaperDetailsService>(MockBehavior.Strict);
        service.Setup(s => s.GetByIdAsync(42, "alice", Token)).ReturnsAsync((PaperDetailsDto?)null);
        var controller = ControllerTestContext.Attach(
            new PaperDetailsController(service.Object, NullLogger<PaperDetailsController>.Instance));

        var action = await controller.Details(42, Token);

        Assert.That(action, Is.InstanceOf<NotFoundResult>());
        service.VerifyAll();
    }

    [Test]
    public async Task Details_OwnPaper_ReturnsExpectedExplicitViewAndModel()
    {
        var paper = new PaperDetailsDto { Id = 42, Title = "Owned paper" };
        var service = new Mock<IPaperDetailsService>(MockBehavior.Strict);
        service.Setup(s => s.GetByIdAsync(42, "alice", Token)).ReturnsAsync(paper);
        var controller = ControllerTestContext.Attach(
            new PaperDetailsController(service.Object, NullLogger<PaperDetailsController>.Instance));

        var action = await controller.Details(42, Token);

        Assert.That(action, Is.InstanceOf<ViewResult>());
        var view = (ViewResult)action;
        Assert.Multiple(() =>
        {
            Assert.That(view.ViewName, Is.EqualTo("~/Views/Papers/Details.cshtml"));
            Assert.That(view.Model, Is.SameAs(paper));
        });
        service.VerifyAll();
    }
}
}

