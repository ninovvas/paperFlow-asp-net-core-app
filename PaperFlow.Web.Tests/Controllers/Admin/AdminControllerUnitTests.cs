namespace PaperFlow.Web.Tests.Controllers.Admin
{
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.AspNetCore.Mvc.ViewFeatures;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging.Abstractions;
    using Microsoft.Extensions.Options;
    using Moq;
    using NUnit.Framework;
    using PaperFlow.Common.Constants;
    using PaperFlow.Services.Interfaces.Admin;
    using PaperFlow.Services.Models.Admin;
    using PaperFlow.Web.Areas.Admin.Controllers;
    using System.Security.Claims;
    using System.Timers;




[TestFixture]
public sealed class AdminControllerUnitTests
{
    private static readonly CancellationToken Token = CancellationToken.None;

    private static T AttachHttpContext<T>(T controller, string? userId = "admin-123") where T : Controller
    {
        var context = new DefaultHttpContext();
        if (userId != null)
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId),
                 new Claim(ClaimTypes.Role, RoleConstants.Administrator)],
                authenticationType: "UnitTest"));
        }

        controller.ControllerContext = new ControllerContext { HttpContext = context };
        controller.TempData = new TempDataDictionary(context, Mock.Of<ITempDataProvider>());
        return controller;
    }

    private static UserManager<IdentityUser> CreateUserManager() => new(
        Mock.Of<IUserStore<IdentityUser>>(),
        Options.Create(new IdentityOptions()),
        new PasswordHasher<IdentityUser>(),
        Array.Empty<IUserValidator<IdentityUser>>(),
        Array.Empty<IPasswordValidator<IdentityUser>>(),
        new UpperInvariantLookupNormalizer(),
        new IdentityErrorDescriber(),
        new ServiceCollection().BuildServiceProvider(),
        NullLogger<UserManager<IdentityUser>>.Instance);

    [Test]
    [Property("Requirement", "REQ-ADMIN-DASH-01")]
    public async Task Dashboard_Index_ReturnsServiceModel()
    {
        var dto = new AdminDashboardDto { TotalUsers = 8, TotalPapers = 11 };
        var service = new Mock<IAdminDashboardService>(MockBehavior.Strict);
        service.Setup(s => s.GetDashboardAsync(Token)).ReturnsAsync(dto);
        var controller = AttachHttpContext(new DashboardController(service.Object));

        var action = await controller.Index(Token);

        Assert.That(action, Is.InstanceOf<ViewResult>());
        Assert.That(((ViewResult)action).Model, Is.SameAs(dto));
        service.VerifyAll();
    }

    [Test]
    [Property("Requirement", "REQ-ADMIN-USERS-01")]
    public async Task Users_Index_ForwardsSearchAndPage_ReturnsModel()
    {
        var dto = new AdminUsersPageDto { Search = "alice", Page = 2, PageSize = 20, TotalCount = 21 };
        var service = new Mock<IAdminUserService>(MockBehavior.Strict);
        service.Setup(s => s.GetUsersAsync("alice", 2, Token)).ReturnsAsync(dto);
        using var manager = CreateUserManager();
        var controller = AttachHttpContext(new UsersController(service.Object, manager));

        var action = await controller.Index("alice", 2, Token);

        Assert.That(action, Is.InstanceOf<ViewResult>());
        Assert.That(((ViewResult)action).Model, Is.SameAs(dto));
        service.VerifyAll();
    }

    [Test]
    [Property("Requirement", "REQ-ADMIN-USERS-02")]
    public async Task Users_SetRole_WithoutAuthenticatedUser_ChallengesAndDoesNotCallService()
    {
        var service = new Mock<IAdminUserService>(MockBehavior.Strict);
        using var manager = CreateUserManager();
        var controller = AttachHttpContext(new UsersController(service.Object, manager), userId: null);

        var action = await controller.SetRole("target", "User", null, 1, Token);

        Assert.That(action, Is.InstanceOf<ChallengeResult>());
        service.Verify(s => s.SetRoleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestCase(AdminRoleChangeResult.Success, "AdminSuccess", "User role updated successfully.")]
    [TestCase(AdminRoleChangeResult.NotFound, "AdminError", "The selected user was not found.")]
    [TestCase(AdminRoleChangeResult.InvalidRole, "AdminError", "The selected role is not supported.")]
    [TestCase(AdminRoleChangeResult.SelfDemotionForbidden, "AdminError", "You cannot remove your own Administrator role.")]
    [TestCase(AdminRoleChangeResult.LastAdministratorForbidden, "AdminError", "At least one administrator must remain.")]
    [TestCase(AdminRoleChangeResult.IdentityError, "AdminError", "Could not update the role. Check the application log and try again.")]
    [Property("Requirement", "REQ-ADMIN-USERS-03")]
    public async Task Users_SetRole_ReturnsExpectedMessageAndPreservesSearch(
        AdminRoleChangeResult result, string tempDataKey, string expectedMessage)
    {
        var service = new Mock<IAdminUserService>(MockBehavior.Strict);
        service.Setup(s => s.SetRoleAsync("target-456", "User", "admin-123", Token))
            .ReturnsAsync(result);
        using var manager = CreateUserManager();
        var controller = AttachHttpContext(new UsersController(service.Object, manager));

        var action = await controller.SetRole("target-456", "User", "alice", 3, Token);

        Assert.That(action, Is.InstanceOf<RedirectToActionResult>());
        var redirect = (RedirectToActionResult)action;
        Assert.Multiple(() =>
        {
            Assert.That(redirect.ActionName, Is.EqualTo(nameof(UsersController.Index)));
            Assert.That(redirect.RouteValues?["search"], Is.EqualTo("alice"));
            Assert.That(redirect.RouteValues?["page"], Is.EqualTo(3));
            Assert.That(controller.TempData[tempDataKey], Is.EqualTo(expectedMessage));
        });
        service.VerifyAll();
    }

    [Test]
    [Property("Requirement", "REQ-ADMIN-SOURCES-01")]
    public async Task Sources_Index_ReturnsServiceModel()
    {
        IReadOnlyList<AdminResearchSourceDto> sources =
        [new AdminResearchSourceDto { ProviderId = "crossref", Name = "Crossref", IsEnabled = true }];
        var service = new Mock<IResearchSourceManagementService>(MockBehavior.Strict);
        service.Setup(s => s.GetSourcesAsync(Token)).ReturnsAsync(sources);
        var controller = AttachHttpContext(new ResearchSourcesController(service.Object));

        var action = await controller.Index(Token);

        Assert.That(action, Is.InstanceOf<ViewResult>());
        Assert.That(((ViewResult)action).Model, Is.SameAs(sources));
        service.VerifyAll();
    }

    [TestCase(true, true, "Research source crossref was enabled.", "AdminSuccess")]
    [TestCase(true, false, "Research source crossref was disabled.", "AdminSuccess")]
    [TestCase(false, true, "Unknown research source. No settings were changed.", "AdminError")]
    [Property("Requirement", "REQ-ADMIN-SOURCES-02")]
    public async Task Sources_SetEnabled_ReportsOutcome(
        bool found, bool enabled, string message, string key)
    {
        var service = new Mock<IResearchSourceManagementService>(MockBehavior.Strict);
        service.Setup(s => s.SetEnabledAsync("crossref", enabled, Token)).ReturnsAsync(found);
        var controller = AttachHttpContext(new ResearchSourcesController(service.Object));

        var action = await controller.SetEnabled("crossref", enabled, Token);

        Assert.That(action, Is.InstanceOf<RedirectToActionResult>());
        Assert.Multiple(() =>
        {
            Assert.That(((RedirectToActionResult)action).ActionName,
                Is.EqualTo(nameof(ResearchSourcesController.Index)));
            Assert.That(controller.TempData[key], Is.EqualTo(message));
        });
        service.VerifyAll();
    }

    [TestCase(typeof(DashboardController))]
    [TestCase(typeof(UsersController))]
    [TestCase(typeof(ResearchSourcesController))]
    [Property("Requirement", "REQ-ADMIN-AUTH-01")]
    public void AdminControllers_RequireAdministratorRole(Type controllerType)
    {
        var area = (AreaAttribute?)Attribute.GetCustomAttribute(controllerType, typeof(AreaAttribute));
        var authorize = (AuthorizeAttribute?)Attribute.GetCustomAttribute(controllerType, typeof(AuthorizeAttribute));
        Assert.Multiple(() =>
        {
            Assert.That(area?.RouteValue, Is.EqualTo("Admin"));
            Assert.That(authorize?.Roles, Is.EqualTo(RoleConstants.Administrator));
        });
    }

    [TestCase(typeof(UsersController), nameof(UsersController.SetRole))]
    [TestCase(typeof(ResearchSourcesController), nameof(ResearchSourcesController.SetEnabled))]
    [Property("Requirement", "REQ-ADMIN-CSRF-01")]
    public void AdminWriteActions_RequirePostAndAntiforgery(Type controllerType, string method)
    {
        var action = controllerType.GetMethod(method);
        Assert.That(action, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(Attribute.IsDefined(action!, typeof(HttpPostAttribute)), Is.True);
            Assert.That(Attribute.IsDefined(action!, typeof(ValidateAntiForgeryTokenAttribute)), Is.True);
        });
    }
}
}

