namespace PaperFlow.Data.Extensions
{
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;

    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddApplicationDbContext(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configuration);

            // Configure SQL Server only when EF Core resolves the DbContext options.
            // WebApplicationFactory can replace the registration in ConfigureTestServices
            // before the connection string is needed.
            services.AddDbContext<PowerFlowDbContext>(options =>
            {
                string connectionString = configuration
                    .GetConnectionString("DefaultConnection")
                    ?? throw new InvalidOperationException(
                        "Connection string 'DefaultConnection' not found.");

                options.UseSqlServer(connectionString);
            });

            return services;
        }
    }
}
