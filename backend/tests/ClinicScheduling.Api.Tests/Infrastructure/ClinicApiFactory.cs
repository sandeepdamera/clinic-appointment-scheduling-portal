using ClinicScheduling.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ClinicScheduling.Api.Tests.Infrastructure;

/// <summary>Hosts the real API in memory against its own SQL Server database.</summary>
public class ClinicApiFactory(string connectionString, params IInterceptor[] interceptors) : WebApplicationFactory<Program>
{
    public const string TestSigningKey = "integration-test-signing-key-0123456789abcdef";

    public string ConnectionString { get; } = connectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Clinic", ConnectionString);
        builder.UseSetting("Jwt:SigningKey", TestSigningKey);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Database:SeedDemoData", "false");

        // Expected unique-index violations are logged by EF Core at Error level; keep test output readable.
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "None");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command", "None");

        builder.ConfigureTestServices(services =>
        {
            if (interceptors.Length == 0) return;

            services.RemoveAll<DbContextOptions<ClinicDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.AddDbContext<ClinicDbContext>(o => o.UseSqlServer(ConnectionString).AddInterceptors(interceptors));
        });
    }

    public ClinicDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<ClinicDbContext>().UseSqlServer(ConnectionString).Options);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try
            {
                using var db = CreateDbContext();
                db.Database.EnsureDeleted();
            }
            catch
            {
                // Best effort: the container is thrown away at the end of the run anyway.
            }
        }
        base.Dispose(disposing);
    }
}
