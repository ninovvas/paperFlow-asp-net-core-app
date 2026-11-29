namespace PaperFlow.Web.Tests.Controllers.Papers
{

    using Microsoft.AspNetCore.Mvc;
    using Microsoft.EntityFrameworkCore;
    using Moq;
    using NUnit.Framework;
    using PaperFlow.Data;
    using PaperFlow.Services.Interfaces.Papers;
    using PaperFlow.Services.Models.Papers;
    using PaperFlow.Web.Controllers;
    using PaperFlow.Web.Tests.Infrastructure;
    using PaperFlow.Web.ViewModels.Papers;

    [TestFixture]
    public sealed class PapersEditDeleteControllerTests
    {
        private static readonly CancellationToken Token = CancellationToken.None;
        private PowerFlowDbContext context = null!;

        [SetUp]
        public void SetUp()
        {
            var options = new DbContextOptionsBuilder<PowerFlowDbContext>()
                .UseInMemoryDatabase($"papers-controller-{Guid.NewGuid():N}").Options;
            context = new PowerFlowDbContext(options);
        }

        [TearDown]
        public void TearDown() => context.Dispose();

        private PapersController Controller(string? userId = "alice") =>
            ControllerTestContext.Attach(new PapersController(context), userId);

        private static PaperEditDto Existing() => new() { Id = 10, Title = "Existing paper" };
        private static PaperEditViewModel Input() => new() { Id = 10, Title = "Updated paper" };

        [Test]
        public async Task EditGet_Unauthenticated_Challenges()
        {
            var service = new Mock<IPaperEditService>(MockBehavior.Strict);
            Assert.That(await Controller(null).Edit(10, service.Object, Token), Is.InstanceOf<ChallengeResult>());
            service.VerifyNoOtherCalls();
        }

        [Test]
        public async Task EditGet_NotFound_Returns404()
        {
            var service = new Mock<IPaperEditService>(MockBehavior.Strict);
            service.Setup(s => s.GetAsync(10, "alice", Token)).ReturnsAsync((PaperEditDto?)null);
            Assert.That(await Controller().Edit(10, service.Object, Token), Is.InstanceOf<NotFoundResult>());
            service.VerifyAll();
        }

        [Test]
        public async Task EditGet_OwnPaper_ReturnsMappedViewModel()
        {
            var service = new Mock<IPaperEditService>(MockBehavior.Strict);
            service.Setup(s => s.GetAsync(10, "alice", Token)).ReturnsAsync(Existing());
            var action = await Controller().Edit(10, service.Object, Token);
            Assert.That(action, Is.InstanceOf<ViewResult>());
            Assert.That(((ViewResult)action).Model, Is.InstanceOf<PaperEditViewModel>());
            service.VerifyAll();
        }

        [Test]
        public async Task EditPost_TamperedId_Returns400()
        {
            var service = new Mock<IPaperEditService>(MockBehavior.Strict);
            Assert.That(await Controller().Edit(999, Input(), service.Object, Token), Is.InstanceOf<BadRequestResult>());
            service.VerifyNoOtherCalls();
        }

        [Test]
        public async Task EditPost_UnknownPaper_Returns404()
        {
            var service = new Mock<IPaperEditService>(MockBehavior.Strict);
            service.Setup(s => s.GetAsync(10, "alice", Token)).ReturnsAsync((PaperEditDto?)null);
            Assert.That(await Controller().Edit(10, Input(), service.Object, Token), Is.InstanceOf<NotFoundResult>());
        }

        [Test]
        public async Task EditPost_InvalidModel_DoesNotCallUpdate()
        {
            var service = new Mock<IPaperEditService>(MockBehavior.Strict);
            service.Setup(s => s.GetAsync(10, "alice", Token)).ReturnsAsync(Existing());
            var controller = Controller();
            controller.ModelState.AddModelError("Title", "Required");
            Assert.That(await controller.Edit(10, Input(), service.Object, Token), Is.InstanceOf<ViewResult>());
            service.Verify(s => s.UpdateAsync(It.IsAny<PaperEditDto>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestCase(PaperEditStatus.Success, "SuccessMessage")]
        [TestCase(PaperEditStatus.NotFound, null)]
        [TestCase(PaperEditStatus.DuplicateDoi, "Doi")]
        [TestCase(PaperEditStatus.DuplicateTitle, "Title")]
        [TestCase(PaperEditStatus.ValidationFailed, "")]
        public async Task EditPost_MapsServiceStatusesToExpectedActions(PaperEditStatus status, string? key)
        {
            var service = new Mock<IPaperEditService>(MockBehavior.Strict);
            service.Setup(s => s.GetAsync(10, "alice", Token)).ReturnsAsync(Existing());
            service.Setup(s => s.UpdateAsync(It.IsAny<PaperEditDto>(), "alice", Token))
                .ReturnsAsync(new PaperEditResult(status, "Service response"));
            var controller = Controller();

            var action = await controller.Edit(10, Input(), service.Object, Token);

            if (status == PaperEditStatus.Success)
            {
                Assert.That(action, Is.InstanceOf<RedirectToActionResult>());
                Assert.That(controller.TempData["SuccessMessage"], Is.EqualTo("Service response"));
            }
            else if (status == PaperEditStatus.NotFound)
                Assert.That(action, Is.InstanceOf<NotFoundResult>());
            else
            {
                Assert.That(action, Is.InstanceOf<ViewResult>());
                Assert.That(controller.ModelState.IsValid, Is.False);
                Assert.That(controller.ModelState.ContainsKey(key!), Is.True);
            }
            service.VerifyAll();
        }

        [Test]
        public async Task Delete_WithoutUser_Challenges()
        {
            var service = new Mock<IPaperDeleteService>(MockBehavior.Strict);
            Assert.That(await Controller(null).Delete(10, service.Object, Token), Is.InstanceOf<ChallengeResult>());
            service.VerifyNoOtherCalls();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Delete_UsesAuthenticatedUserAndReturnsExpectedResult(bool deleted)
        {
            var service = new Mock<IPaperDeleteService>(MockBehavior.Strict);
            service.Setup(s => s.DeleteAsync(10, "alice", Token)).ReturnsAsync(deleted);
            var controller = Controller();
            var action = await controller.Delete(10, service.Object, Token);
            Assert.That(action, deleted ? Is.InstanceOf<RedirectToActionResult>() : Is.InstanceOf<NotFoundResult>());
            service.VerifyAll();
        }

        [Test]
        public async Task DeleteAllGet_DisplaysCountForAuthenticatedUser()
        {
            var service = new Mock<IPaperDeleteService>(MockBehavior.Strict);
            service.Setup(s => s.CountAsync("alice", Token)).ReturnsAsync(7);
            var controller = Controller();
            var action = await controller.DeleteAll(service.Object, Token);
            Assert.That(action, Is.InstanceOf<ViewResult>());
            Assert.That(controller.ViewBag.PaperCount, Is.EqualTo(7));
            service.VerifyAll();
        }

        [TestCase(null)]
        [TestCase("delete all")]
        [TestCase("DELETE ALL ")]
        public async Task DeleteAllPost_WithoutExactConfirmation_DoesNotDelete(string? confirmation)
        {
            var service = new Mock<IPaperDeleteService>(MockBehavior.Strict);
            service.Setup(s => s.CountAsync("alice", Token)).ReturnsAsync(3);
            var controller = Controller();
            var action = await controller.DeleteAll(confirmation, service.Object, Token);
            Assert.That(action, Is.InstanceOf<ViewResult>());
            Assert.That(controller.ModelState.IsValid, Is.False);
            service.Verify(s => s.DeleteAllAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task DeleteAllPost_ExactConfirmation_DelegatesToService()
        {
            var service = new Mock<IPaperDeleteService>(MockBehavior.Strict);
            service.Setup(s => s.DeleteAllAsync("alice", Token)).ReturnsAsync(3);
            var controller = Controller();
            var action = await controller.DeleteAll("DELETE ALL", service.Object, Token);
            Assert.That(action, Is.InstanceOf<RedirectToActionResult>());
            Assert.That(controller.TempData["SuccessMessage"], Is.EqualTo("3 paper(s) deleted successfully."));
            service.VerifyAll();
        }
    }
}

