namespace PaperFlow.Web.Infrastructure.Email
{
    using System.Net;
    using System.Net.Mail;
    using Microsoft.AspNetCore.Identity.UI.Services;


/// <summary>Sends ASP.NET Identity account emails using configurable SMTP.</summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;

    public SmtpEmailSender(IConfiguration configuration, IHostEnvironment environment)
    {
        _configuration = configuration;
        _environment = environment;
    }

    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        var host = _configuration["Email:Smtp:Host"];
        var from = _configuration["Email:FromAddress"];
        var fromName = _configuration["Email:FromName"] ?? "PaperFlow";
        var username = _configuration["Email:Smtp:Username"];
        var password = _configuration["Email:Smtp:Password"];
        var secure = _configuration.GetValue<bool>("Email:Smtp:EnableSsl");
        var port = _configuration.GetValue<int?>("Email:Smtp:Port") ?? 587;

        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from) || port is < 1 or > 65535)
            throw new InvalidOperationException("Email sending is not configured. Configure Email:FromAddress and Email:Smtp settings.");
        if (!_environment.IsDevelopment() && !secure)
            throw new InvalidOperationException("SMTP TLS is required outside Development.");
        if (string.IsNullOrWhiteSpace(username) != string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Configure both SMTP username and password, or neither.");

        using var message = new MailMessage
        {
            From = new MailAddress(from, fromName),
            Subject = subject,
            Body = htmlMessage,
            IsBodyHtml = true
        };
        message.To.Add(new MailAddress(email));

        using var smtp = new SmtpClient(host, port)
        {
            EnableSsl = secure,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false
        };
        if (!string.IsNullOrWhiteSpace(username))
            smtp.Credentials = new NetworkCredential(username, password);

        await smtp.SendMailAsync(message);
    }
}
}
