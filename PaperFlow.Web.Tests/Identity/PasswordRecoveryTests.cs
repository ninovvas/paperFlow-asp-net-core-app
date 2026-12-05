namespace PaperFlow.Web.Tests.Identity
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.AspNetCore.Identity.UI.Services;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.AspNetCore.Mvc.RazorPages;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Options;
    using Moq;
    using PaperFlow.Web.Areas.Identity.Pages.Account;


[TestFixture]
public class PasswordRecoveryTests
{
    private static Mock<UserManager<IdentityUser>> CreateManager()
    {
        var store = new Mock<IUserStore<IdentityUser>>();
        return new Mock<UserManager<IdentityUser>>(
            store.Object, Options.Create(new IdentityOptions()),
            new Mock<IPasswordHasher<IdentityUser>>().Object,
            Array.Empty<IUserValidator<IdentityUser>>(),
            Array.Empty<IPasswordValidator<IdentityUser>>(),
            new Mock<ILookupNormalizer>().Object,
            new IdentityErrorDescriber(),
            new Mock<IServiceProvider>().Object,
            new Mock<ILogger<UserManager<IdentityUser>>>().Object);
    }

    [Test]
    public async Task ForgotPassword_UnknownEmail_DoesNotSendMail_AndReturnsGenericConfirmation()
    {
        var manager = CreateManager();
        manager.Setup(x => x.FindByEmailAsync("missing@example.com")).ReturnsAsync((IdentityUser?)null);
        var email = new Mock<IEmailSender>();
        var page = new ForgotPasswordModel(manager.Object, email.Object)
        {
            Input = new ForgotPasswordModel.InputModel { Email = "missing@example.com" }
        };

        var result = await page.OnPostAsync();

        Assert.That(result, Is.TypeOf<RedirectToPageResult>());
        Assert.That(((RedirectToPageResult)result).PageName, Is.EqualTo("./ForgotPasswordConfirmation"));
        email.Verify(x => x.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Test]
    public void ResetPassword_MissingToken_ReturnsBadRequest()
    {
        var page = new ResetPasswordModel(CreateManager().Object);
        Assert.That(page.OnGet(), Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public void ResetPassword_MalformedToken_ReturnsBadRequest()
    {
        var page = new ResetPasswordModel(CreateManager().Object);
        Assert.That(page.OnGet("%%%"), Is.TypeOf<BadRequestObjectResult>());
    }

    [Test]
    public async Task ResetPassword_ValidToken_UpdatesPassword()
    {
        var user = new IdentityUser { Email = "test@example.com" };
        var manager = CreateManager();
        manager.Setup(x => x.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        manager.Setup(x => x.ResetPasswordAsync(user, "token", "NewStrongPassword123!"))
            .ReturnsAsync(IdentityResult.Success);
        var page = new ResetPasswordModel(manager.Object)
        {
            Input = new ResetPasswordModel.InputModel
            {
                Email = user.Email!,
                Password = "NewStrongPassword123!",
                ConfirmPassword = "NewStrongPassword123!",
                Code = "token"
            }
        };

        var result = await page.OnPostAsync();

        Assert.That(result, Is.TypeOf<RedirectToPageResult>());
        manager.Verify(x => x.ResetPasswordAsync(user, "token", "NewStrongPassword123!"), Times.Once);
    }

    [Test]
    public async Task ResetPassword_InvalidToken_DoesNotRedirectToSuccess()
    {
        var user = new IdentityUser { Email = "test@example.com" };
        var manager = CreateManager();
        manager.Setup(x => x.FindByEmailAsync(user.Email!)).ReturnsAsync(user);
        manager.Setup(x => x.ResetPasswordAsync(user, "invalid", "NewStrongPassword123!"))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Code = "InvalidToken", Description = "Invalid token." }));
        var page = new ResetPasswordModel(manager.Object)
        {
            Input = new ResetPasswordModel.InputModel
            {
                Email = user.Email!,
                Password = "NewStrongPassword123!",
                ConfirmPassword = "NewStrongPassword123!",
                Code = "invalid"
            }
        };

        var result = await page.OnPostAsync();

        Assert.That(result, Is.TypeOf<PageResult>());
        Assert.That(page.ModelState.IsValid, Is.False);
    }
}
}
