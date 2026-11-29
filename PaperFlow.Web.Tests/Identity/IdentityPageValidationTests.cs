namespace PaperFlow.Web.Tests.Identity
{
    using System.ComponentModel.DataAnnotations;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.AspNetCore.Mvc;
    using NUnit.Framework;
    using PaperFlow.Web.Areas.Identity.Pages.Account;


[TestFixture]
public sealed class IdentityPageValidationTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), errors, true);
        return errors;
    }

    [Test]
    [Property("Requirement", "REQ-IDENTITY-REG-VALIDATION")]
    public void Register_ValidInput_Validates()
    {
        var input = new RegisterModel.InputModel
        {
            Email = "alice@example.test",
            Password = "SecurePass123!",
            ConfirmPassword = "SecurePass123!"
        };
        Assert.That(Validate(input), Is.Empty);
    }

    [TestCase("not-an-email")]
    [TestCase("missing-at-sign.example.test")]
    public void Register_InvalidEmail_IsRejected(string email)
    {
        var input = new RegisterModel.InputModel
        {
            Email = email,
            Password = "SecurePass123!",
            ConfirmPassword = "SecurePass123!"
        };
        Assert.That(Validate(input), Is.Not.Empty);
    }

    [Test]
    public void Register_PasswordConfirmationMismatch_IsRejected()
    {
        var input = new RegisterModel.InputModel
        {
            Email = "alice@example.test",
            Password = "SecurePass123!",
            ConfirmPassword = "OtherPass123!"
        };
        Assert.That(Validate(input), Is.Not.Empty);
    }

    [Test]
    public void Register_TooShortPassword_IsRejectedByFormValidation()
    {
        var input = new RegisterModel.InputModel
        {
            Email = "alice@example.test",
            Password = "a",
            ConfirmPassword = "a"
        };
        Assert.That(Validate(input), Is.Not.Empty);
    }

    [Test]
    public void Register_PublicInput_DoesNotExposeRoleSelection()
    {
        var properties = typeof(RegisterModel.InputModel).GetProperties().Select(p => p.Name).ToArray();
        Assert.That(properties, Does.Not.Contain("Role"));
        Assert.That(properties, Does.Not.Contain("IsAdministrator"));
    }

    [Test]
    public void IdentityPages_AreRazorPageModels()
    {
        Assert.That(typeof(RegisterModel).IsSubclassOf(typeof(Microsoft.AspNetCore.Mvc.RazorPages.PageModel)), Is.True);
        Assert.That(typeof(LoginModel).IsSubclassOf(typeof(Microsoft.AspNetCore.Mvc.RazorPages.PageModel)), Is.True);
    }

    [Test]
    public void RoleConstants_SeparateRegularUsersFromAdministrators()
    {
        Assert.That(PaperFlow.Common.Constants.RoleConstants.User, Is.Not.EqualTo(PaperFlow.Common.Constants.RoleConstants.Administrator));
    }
    [Test]
    public void Login_ValidEmailAndPassword_PassFormValidation()
    {
        var input = new LoginModel.InputModel { Email = "alice@example.test", Password = "StrongPass123!" };
        Assert.That(Validate(input), Is.Empty);
    }

    [Test]
    public void Login_InvalidEmail_IsRejected()
    {
        var input = new LoginModel.InputModel { Email = "invalid", Password = "StrongPass123!" };
        Assert.That(Validate(input), Is.Not.Empty);
    }

    [Test]
    public void Login_EmptyPassword_IsRejected()
    {
        var input = new LoginModel.InputModel { Email = "alice@example.test", Password = string.Empty };
        Assert.That(Validate(input), Is.Not.Empty);
    }
}
}
