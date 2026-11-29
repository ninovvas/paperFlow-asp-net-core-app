namespace PaperFlow.Web.Tests.Controllers.General
{
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.AspNetCore.Mvc;
    using Moq;
    using NUnit.Framework;
    using PaperFlow.Web.Controllers;
    using PaperFlow.Web.Tests.Infrastructure;
    using PaperFlow.Web.ViewModels.Account;




    [TestFixture]
    public sealed class AccountControllerTests
    {
        private Mock<UserManager<IdentityUser>> users = null!;
        private Mock<SignInManager<IdentityUser>> signIn = null!;
        private IdentityUser testUser = null!;

        [SetUp]
        public void SetUp()
        {
            users = new Mock<UserManager<IdentityUser>>(
                Mock.Of<IUserStore<IdentityUser>>(), null!, null!, null!, null!, null!, null!, null!, null!);
            signIn = new Mock<SignInManager<IdentityUser>>(
                users.Object, Mock.Of<IHttpContextAccessor>(),
                Mock.Of<IUserClaimsPrincipalFactory<IdentityUser>>(),
                null!, null!, null!, null!);
            testUser = new IdentityUser { Id = "alice", Email = "alice@example.test", PhoneNumber = "123456" };
        }

        private AccountController Controller() => ControllerTestContext.Attach(
            new AccountController(users.Object, signIn.Object), "alice");

        [Test]
        public async Task ProfileGet_UserNotFound_Challenges()
        {
            users.Setup(m => m.GetUserAsync(It.IsAny<System.Security.Claims.ClaimsPrincipal>()))
                .ReturnsAsync((IdentityUser?)null);
            Assert.That(await Controller().Profile(), Is.InstanceOf<ChallengeResult>());
        }

        [Test]
        public async Task ProfileGet_UserExists_ReturnsProfileViewModel()
        {
            users.Setup(m => m.GetUserAsync(It.IsAny<System.Security.Claims.ClaimsPrincipal>()))
                .ReturnsAsync(testUser);
            var action = await Controller().Profile();
            Assert.That(action, Is.InstanceOf<ViewResult>());
            var viewModel = (ProfileViewModel)((ViewResult)action).Model!;
            Assert.Multiple(() =>
            {
                Assert.That(viewModel.Email, Is.EqualTo("alice@example.test"));
                Assert.That(viewModel.PhoneNumber, Is.EqualTo("123456"));
            });
        }

        [Test]
        public async Task ProfilePost_NoChangedPhone_DoesNotWrite()
        {
            users.Setup(m => m.GetUserAsync(It.IsAny<System.Security.Claims.ClaimsPrincipal>()))
                .ReturnsAsync(testUser);
            var controller = Controller();
            var action = await controller.Profile(new ProfileViewModel
            {
                Email = "tampered@example.test",
                PhoneNumber = " 123456 "
            });
            Assert.That(action, Is.InstanceOf<RedirectToActionResult>());
            Assert.That(controller.TempData["InfoMessage"], Is.Not.Null);
            users.Verify(m => m.SetPhoneNumberAsync(It.IsAny<IdentityUser>(), It.IsAny<string>()), Times.Never);
        }

        [Test]
        public async Task ProfilePost_InvalidModel_DoesNotWrite()
        {
            users.Setup(m => m.GetUserAsync(It.IsAny<System.Security.Claims.ClaimsPrincipal>()))
                .ReturnsAsync(testUser);
            var controller = Controller();
            controller.ModelState.AddModelError("PhoneNumber", "Invalid");
            var action = await controller.Profile(new ProfileViewModel { PhoneNumber = "?" });
            Assert.That(action, Is.InstanceOf<ViewResult>());
            users.Verify(m => m.SetPhoneNumberAsync(It.IsAny<IdentityUser>(), It.IsAny<string>()), Times.Never);
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task ProfilePost_SavePhone_HandlesIdentityResult(bool succeeded)
        {
            users.Setup(m => m.GetUserAsync(It.IsAny<System.Security.Claims.ClaimsPrincipal>()))
                .ReturnsAsync(testUser);
            users.Setup(m => m.SetPhoneNumberAsync(testUser, "789"))
                .ReturnsAsync(succeeded ? IdentityResult.Success :
                    IdentityResult.Failed(new IdentityError { Description = "Update failed" }));
            var controller = Controller();
            var action = await controller.Profile(new ProfileViewModel { PhoneNumber = "789" });
            Assert.That(action, succeeded ? Is.InstanceOf<RedirectToActionResult>() : Is.InstanceOf<ViewResult>());
            Assert.That(controller.ModelState.IsValid, Is.EqualTo(succeeded));
        }

        [Test]
        public async Task ChangePasswordGet_ExternalAccount_RedirectsToProfile()
        {
            users.Setup(m => m.GetUserAsync(It.IsAny<System.Security.Claims.ClaimsPrincipal>()))
                .ReturnsAsync(testUser);
            users.Setup(m => m.HasPasswordAsync(testUser)).ReturnsAsync(false);
            var action = await Controller().ChangePassword();
            Assert.That(action, Is.InstanceOf<RedirectToActionResult>());
        }

        [Test]
        public async Task ChangePasswordPost_InvalidModel_DoesNotChangePassword()
        {
            users.Setup(m => m.GetUserAsync(It.IsAny<System.Security.Claims.ClaimsPrincipal>()))
                .ReturnsAsync(testUser);
            users.Setup(m => m.HasPasswordAsync(testUser)).ReturnsAsync(true);
            var controller = Controller();
            controller.ModelState.AddModelError("NewPassword", "Required");
            var action = await controller.ChangePassword(new ChangePasswordViewModel());
            Assert.That(action, Is.InstanceOf<ViewResult>());
            users.Verify(m => m.ChangePasswordAsync(It.IsAny<IdentityUser>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }

        [Test]
        public async Task ChangePasswordPost_WrongOldPassword_ShowsSafeError()
        {
            users.Setup(m => m.GetUserAsync(It.IsAny<System.Security.Claims.ClaimsPrincipal>()))
                .ReturnsAsync(testUser);
            users.Setup(m => m.HasPasswordAsync(testUser)).ReturnsAsync(true);
            users.Setup(m => m.ChangePasswordAsync(testUser, "wrong", "StrongNewPassword1!"))
                .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Invalid password" }));
            var controller = Controller();
            var action = await controller.ChangePassword(new ChangePasswordViewModel
            {
                CurrentPassword = "wrong",
                NewPassword = "StrongNewPassword1!",
                ConfirmPassword = "StrongNewPassword1!"
            });
            Assert.That(action, Is.InstanceOf<ViewResult>());
            Assert.That(controller.ModelState.IsValid, Is.False);
            signIn.Verify(m => m.RefreshSignInAsync(It.IsAny<IdentityUser>()), Times.Never);
        }
    }
}

