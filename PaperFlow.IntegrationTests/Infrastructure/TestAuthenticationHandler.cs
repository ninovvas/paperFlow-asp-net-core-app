namespace PaperFlow.IntegrationTests.Infrastructure
{
    using System.Security.Claims;
    using System.Text.Encodings.Web;
    using Microsoft.AspNetCore.Authentication;
    using Microsoft.Extensions.Logging;
    using Microsoft.Extensions.Options;


    /// <summary>Only registered in WebApplicationFactory, never in the production app.</summary>
    public sealed class TestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public new const string Scheme = "PaperFlow.IntegrationTest";
        public const string RoleHeader = "X-PaperFlow-Test-Role";

        public TestAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(RoleHeader, out var requestedRole))
                return Task.FromResult(AuthenticateResult.NoResult());

            string role = requestedRole.ToString();
            if (role is not ("Administrator" or "User"))
                return Task.FromResult(AuthenticateResult.Fail("Unknown test role."));

            string id = role == "Administrator" ? "test-admin" : "test-user";
            var claims = new[]
            {
            new Claim(ClaimTypes.NameIdentifier, id),
            new Claim(ClaimTypes.Name, $"{id}@paperflow.test"),
            new Claim(ClaimTypes.Role, role)
        };
            var identity = new ClaimsIdentity(claims, Scheme);
            var principal = new ClaimsPrincipal(identity);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(principal, Scheme)));
        }
    }
}


