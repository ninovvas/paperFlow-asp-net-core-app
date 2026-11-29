namespace PaperFlow.Web.Tests.Controllers.Papers
{

    using Microsoft.AspNetCore.Mvc;
    using Moq;
    using NUnit.Framework;
    using PaperFlow.Services.Interfaces.Reading;
    using PaperFlow.Services.Models.Reading;
    using PaperFlow.Web.Controllers;
    using PaperFlow.Web.Tests.Infrastructure;
    using PaperFlow.Web.ViewModels.Papers;

    [TestFixture]
    public sealed class PaperReadingControllerTests
    {
        private const int Id = 17;
        private static readonly CancellationToken Token = CancellationToken.None;

        private static PaperReadingDto Existing() => new()
        {
            PaperId = Id,
            Title = "Original trusted title",
            Status = "Reading",
            CurrentPage = 2,
            TotalPages = 20
        };
        private static PaperReadingEditViewModel Input() => new()
        {
            PaperId = Id,
            Title = "User supplied title",
            Status = "Reading",
            CurrentPage = 3,
            TotalPages = 20
        };

        [Test]
        public async Task EditGet_UnknownPaper_ReturnsNotFound()
        {
            var service = new Mock<IPaperReadingService>(MockBehavior.Strict);
            service.Setup(s => s.GetAsync(Id, "alice", Token)).ReturnsAsync((PaperReadingDto?)null);
            var controller = ControllerTestContext.Attach(new PaperReadingController(service.Object));

            Assert.That(await controller.Edit(Id, Token), Is.InstanceOf<NotFoundResult>());
            service.VerifyAll();
        }

        [Test]
        public async Task EditGet_OwnPaper_MapsDtoToViewModel()
        {
            var service = new Mock<IPaperReadingService>(MockBehavior.Strict);
            service.Setup(s => s.GetAsync(Id, "alice", Token)).ReturnsAsync(Existing());
            var controller = ControllerTestContext.Attach(new PaperReadingController(service.Object));

            var action = await controller.Edit(Id, Token);

            Assert.That(action, Is.InstanceOf<ViewResult>());
            Assert.That(((ViewResult)action).Model, Is.InstanceOf<PaperReadingEditViewModel>());
            Assert.That(((PaperReadingEditViewModel)((ViewResult)action).Model!).Title, Is.EqualTo("Original trusted title"));
            service.VerifyAll();
        }

        [Test]
        [Property("Requirement", "REQ-SEC-ID-TAMPERING")]
        public async Task EditPost_MismatchedRouteAndBodyIds_ReturnsBadRequest()
        {
            var service = new Mock<IPaperReadingService>(MockBehavior.Strict);
            var controller = ControllerTestContext.Attach(new PaperReadingController(service.Object));

            Assert.That(await controller.Edit(123, Input(), Token), Is.InstanceOf<BadRequestResult>());
            service.VerifyNoOtherCalls();
        }

        [Test]
        public async Task EditPost_UnknownPaper_ReturnsNotFoundWithoutUpdate()
        {
            var service = new Mock<IPaperReadingService>(MockBehavior.Strict);
            service.Setup(s => s.GetAsync(Id, "alice", Token)).ReturnsAsync((PaperReadingDto?)null);
            var controller = ControllerTestContext.Attach(new PaperReadingController(service.Object));

            Assert.That(await controller.Edit(Id, Input(), Token), Is.InstanceOf<NotFoundResult>());
            service.VerifyAll();
        }

        [Test]
        public async Task EditPost_InvalidModelState_DoesNotUpdateAndRestoresTrustedTitle()
        {
            var service = new Mock<IPaperReadingService>(MockBehavior.Strict);
            service.Setup(s => s.GetAsync(Id, "alice", Token)).ReturnsAsync(Existing());
            var controller = ControllerTestContext.Attach(new PaperReadingController(service.Object));
            controller.ModelState.AddModelError("CurrentPage", "Invalid page");
            var input = Input();

            var action = await controller.Edit(Id, input, Token);

            Assert.That(action, Is.InstanceOf<ViewResult>());
            Assert.That(input.Title, Is.EqualTo("Original trusted title"));
            service.VerifyAll();
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task EditPost_UpdateOutcome_ProducesExpectedResult(bool saved)
        {
            var service = new Mock<IPaperReadingService>(MockBehavior.Strict);
            service.Setup(s => s.GetAsync(Id, "alice", Token)).ReturnsAsync(Existing());
            service.Setup(s => s.UpdateAsync(It.Is<PaperReadingDto>(x => x.PaperId == Id && x.Status == "Reading" && x.CurrentPage == 3 && x.TotalPages == 20 && x.Title == string.Empty), "alice", Token))
                .ReturnsAsync(saved);
            var controller = ControllerTestContext.Attach(new PaperReadingController(service.Object));

            var action = await controller.Edit(Id, Input(), Token);

            Assert.That(action, saved ? Is.InstanceOf<RedirectToActionResult>() : Is.InstanceOf<NotFoundResult>());
            if (saved) Assert.That(controller.TempData["SuccessMessage"], Is.Not.Null);
            service.VerifyAll();
        }

        [Test]
        public async Task EditPost_ServiceThrowsArgumentException_ReturnsValidationError()
        {
            var service = new Mock<IPaperReadingService>(MockBehavior.Strict);
            service.Setup(s => s.GetAsync(Id, "alice", Token)).ReturnsAsync(Existing());
            service.Setup(s => s.UpdateAsync(It.IsAny<PaperReadingDto>(), "alice", Token))
                .ThrowsAsync(new ArgumentException("Invalid reading progress"));
            var controller = ControllerTestContext.Attach(new PaperReadingController(service.Object));

            var action = await controller.Edit(Id, Input(), Token);

            Assert.That(action, Is.InstanceOf<ViewResult>());
            Assert.That(controller.ModelState.IsValid, Is.False);
            service.VerifyAll();
        }

        [Test]
        public async Task EditPost_DbUpdateException_ReturnsSafeValidationError()
        {
            var service = new Mock<IPaperReadingService>(MockBehavior.Strict);
            service.Setup(s => s.GetAsync(Id, "alice", Token)).ReturnsAsync(Existing());
            service.Setup(s => s.UpdateAsync(It.IsAny<PaperReadingDto>(), "alice", Token))
                .ThrowsAsync(new Microsoft.EntityFrameworkCore.DbUpdateException("Simulated SQL detail"));
            var controller = ControllerTestContext.Attach(new PaperReadingController(service.Object));

            var action = await controller.Edit(Id, Input(), Token);

            Assert.That(action, Is.InstanceOf<ViewResult>());
            Assert.That(controller.ModelState.IsValid, Is.False);
            Assert.That(controller.ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage),
                Does.Contain("Unable to save the reading information."));
        }
    }
}

