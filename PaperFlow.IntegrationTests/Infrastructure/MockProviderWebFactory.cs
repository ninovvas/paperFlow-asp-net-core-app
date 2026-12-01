namespace PaperFlow.IntegrationTests.Infrastructure
{
    using Microsoft.AspNetCore.Authentication;
    using Microsoft.AspNetCore.Hosting;
    using Microsoft.AspNetCore.Mvc.Testing;
    using Microsoft.AspNetCore.TestHost;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Infrastructure;
    using Microsoft.EntityFrameworkCore.Diagnostics;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.DependencyInjection.Extensions;
    using PaperFlow.Data;
    using PaperFlow.Services.Interfaces.Search;
    using PaperFlow.Services.Interfaces.Papers;


/// <summary>
/// Self contained test host that substitutes only the external research providers,
/// while retaining real routing, antiforgery, authentication, controllers and cache.
/// InMemory stores are unique per factory instance. No network APIs or SQL Server used.
/// </summary>
public sealed class MockProviderWebFactory : WebApplicationFactory<Program>
{
    private readonly string databaseName = $"paperflow-provider-http-{Guid.NewGuid():N}";
    private readonly IPaperSearchService search;
    private readonly IPaperImportService import;
    private readonly IPaperSavedStatusService saved;

    public MockProviderWebFactory(IPaperSearchService search, IPaperImportService import,
        IPaperSavedStatusService saved)
    {
        this.search = search;
        this.import = import;
        this.saved = saved;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Server=127.0.0.1,1;Database=PaperFlowTestNeverConnect;" +
                    "User Id=invalid;Password=invalid;Encrypt=False;Connect Timeout=1",
                ["AdminSeed:Enabled"] = "false"
            }));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<PowerFlowDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<IDbContextOptionsConfiguration<PowerFlowDbContext>>();
            services.AddDbContext<PowerFlowDbContext>(options =>
            {
                options.UseInMemoryDatabase(databaseName);
                options.ConfigureWarnings(warnings =>
                    warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning));
            });

            services.RemoveAll<IPaperSearchService>();
            services.RemoveAll<IPaperImportService>();
            services.RemoveAll<IPaperSavedStatusService>();
            services.AddSingleton(search);
            services.AddSingleton(import);
            services.AddSingleton(saved);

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

