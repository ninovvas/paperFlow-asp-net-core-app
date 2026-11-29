namespace PaperFlow.Web.Tests.Controllers.General
{
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Mvc;
    using Moq;
    using NUnit.Framework;
    using PaperFlow.Services.Interfaces.Statistics;
    using PaperFlow.Services.Models.Statistics;
    using PaperFlow.Web.Controllers;
    using PaperFlow.Web.Tests.Infrastructure;




    [TestFixture]
    public sealed class BasicControllerTests
    {
        private static readonly CancellationToken Token = CancellationToken.None;

        [Test]
        public void Home_AnonymousIndex_ReturnsLandingView()
        {
            var controller = ControllerTestContext.Attach(new HomeController(), null);
            Assert.That(((ViewResult)controller.Index()).ViewName, Is.EqualTo("Landing"));
        }

        [Test]
        public void Home_AuthenticatedIndex_RedirectsToDashboard()
        {
            var controller = ControllerTestContext.Attach(new HomeController());
            Assert.That(((RedirectToActionResult)controller.Index()).ActionName, Is.EqualTo("Dashboard"));
        }

        [Test]
        public void Home_Dashboard_ReturnsIndexView()
        {
            Assert.That(((ViewResult)new HomeController().Dashboard()).ViewName, Is.EqualTo("Index"));
        }

        [Test]
        public void About_Index_ReturnsView()
        {
            Assert.That(new AboutController().Index(), Is.InstanceOf<ViewResult>());
        }

        [Test]
        public void ResearchSources_Index_ReturnsView()
        {
            Assert.That(new PaperFlow.Web.Controllers.ResearchSourcesController().Index(), Is.InstanceOf<ViewResult>());
        }

        [Test]
        public async Task Statistics_WithoutUser_ReturnsChallenge()
        {
            var service = new Mock<IStatisticsService>(MockBehavior.Strict);
            var controller = ControllerTestContext.Attach(new StatisticsController(service.Object), null);
            Assert.That(await controller.Index(Token), Is.InstanceOf<ChallengeResult>());
            service.VerifyNoOtherCalls();
        }

        [Test]
        public async Task Statistics_Authenticated_UsesOnlyAuthenticatedUserId()
        {
            var service = new Mock<IStatisticsService>(MockBehavior.Strict);
            var dto = new StatisticsDashboardDto();
            service.Setup(s => s.GetDashboardAsync("alice", Token)).ReturnsAsync(dto);
            var controller = ControllerTestContext.Attach(new StatisticsController(service.Object));
            var action = await controller.Index(Token);
            Assert.That(((ViewResult)action).Model, Is.SameAs(dto));
            service.VerifyAll();
        }

        [TestCase(400, "HttpError")]
        [TestCase(403, "HttpError")]
        [TestCase(404, "NotFound")]
        [TestCase(500, "ServerError")]
        [TestCase(503, "HttpError")]
        public void Error_StatusCode_ReturnsCorrectViewAndHttpStatus(int statusCode, string expectedView)
        {
            var controller = ControllerTestContext.Attach(new ErrorController(), null);
            var action = controller.StatusCodePage(statusCode);
            Assert.That(action, Is.InstanceOf<ViewResult>());
            Assert.That(((ViewResult)action).ViewName, Is.EqualTo(expectedView));
            Assert.That(controller.Response.StatusCode, Is.EqualTo(statusCode));
        }

        [TestCase(200)]
        [TestCase(399)]
        [TestCase(600)]
        public void Error_NonErrorStatus_ReturnsNotFound(int code)
        {
            var controller = ControllerTestContext.Attach(new ErrorController(), null);
            Assert.That(controller.StatusCodePage(code), Is.InstanceOf<NotFoundResult>());
        }

        [Test]
        public void Error_ServerError_Returns500()
        {
            var controller = ControllerTestContext.Attach(new ErrorController(), null);
            Assert.That(((ViewResult)controller.ServerError()).ViewName, Is.EqualTo("ServerError"));
            Assert.That(controller.Response.StatusCode, Is.EqualTo(StatusCodes.Status500InternalServerError));
        }
    }

}

