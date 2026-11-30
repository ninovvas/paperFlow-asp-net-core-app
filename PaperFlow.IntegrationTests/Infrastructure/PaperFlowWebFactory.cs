namespace PaperFlow.IntegrationTests.Infrastructure
{
    using Microsoft.AspNetCore.Authentication;
    using Microsoft.AspNetCore.Hosting;
    using Microsoft.AspNetCore.Mvc.Testing;
    using Microsoft.AspNetCore.TestHost;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Infrastructure;
    using Microsoft.EntityFrameworkCore.Diagnostics;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection.Extensions;
    using PaperFlow.Data;

    public sealed class PaperFlowWebFactory : WebApplicationFactory<Program>
    {
        private readonly string databaseName = $"paperflow-http-tests-{Guid.NewGuid():N}";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            // Never provision a real admin account from local secrets in the test host.
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    // Program.cs reads this during service registration, before
                    // ConfigureTestServices can replace SQL Server with InMemory.
                    // Deliberately unusable: never points to a developer database.
                    ["ConnectionStrings:DefaultConnection"] =
                        "Server=127.0.0.1,1;Database=PaperFlowTestsNeverConnect;" +
                        "User Id=invalid;Password=invalid;Encrypt=False;Connect Timeout=1",
                    ["AdminSeed:Enabled"] = "false"
                }));
            builder.ConfigureTestServices(services =>
            {

                // configuration callbacks before introducing the isolated InMemory provider.
                services.RemoveAll<DbContextOptions<PowerFlowDbContext>>();
                services.RemoveAll<DbContextOptions>();
                services.RemoveAll<IDbContextOptionsConfiguration<PowerFlowDbContext>>();
                services.AddDbContext<PowerFlowDbContext>(options =>
                {
                    options.UseInMemoryDatabase(databaseName);

                    // Only in the isolated test host. InMemory does not
                    // implement real transactions: never use this in production.
                    options.ConfigureWarnings(warnings =>
                        warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning));
                });

                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthenticationHandler.Scheme;
                    options.DefaultChallengeScheme = TestAuthenticationHandler.Scheme;
                    options.DefaultForbidScheme = TestAuthenticationHandler.Scheme;
                }).AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                    TestAuthenticationHandler.Scheme, _ => { });
            });
        }

        public HttpClient CreateNonRedirectingClient() => CreateClient(
            new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("https://localhost")
            });
    }
}

