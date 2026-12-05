namespace PaperFlow.Web.Areas.Identity.Pages.Account
{
    using System.ComponentModel.DataAnnotations;
    using System.Text;
    using System.Text.Encodings.Web;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.AspNetCore.Identity.UI.Services;
    using Microsoft.AspNetCore.Mvc;
    using Microsoft.AspNetCore.Mvc.RazorPages;
    using Microsoft.AspNetCore.WebUtilities;


[AllowAnonymous]
public class ForgotPasswordModel : PageModel
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IEmailSender _emailSender;

    public ForgotPasswordModel(UserManager<IdentityUser> userManager, IEmailSender emailSender)
    {
        _userManager = userManager;
        _emailSender = emailSender;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public sealed class InputModel
    {
        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var user = await _userManager.FindByEmailAsync(Input.Email);
        // Do not reveal if the address belongs to an account.
        // Email confirmation is NOT required for password recovery here because
        // IdentitySettings:SignIn:RequireConfirmedAccount is false in PaperFlow.
        if (user is not null)
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var url = Url.Page("/Account/ResetPassword", null,
                new { area = "Identity", code, email = user.Email }, Request.Scheme)
                ?? throw new InvalidOperationException("Unable to generate reset URL.");
            var safeUrl = HtmlEncoder.Default.Encode(url);
            await _emailSender.SendEmailAsync(user.Email!, "PaperFlow password reset",
                $"<p>We received a request to reset your PaperFlow password.</p>" +
                $"<p><a href=\"{safeUrl}\">Reset your password</a></p>" +
                "<p>If you did not request this, you may ignore this email.</p>");
        }
        return RedirectToPage("./ForgotPasswordConfirmation");
    }
}
}
