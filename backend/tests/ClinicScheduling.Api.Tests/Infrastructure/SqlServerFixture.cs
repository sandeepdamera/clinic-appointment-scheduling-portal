using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace ClinicScheduling.Api.Tests.Infrastructure;

/// <summary>
/// Provides a real SQL Server for the integration tests. The double-booking guarantee lives in a
/// SQL Server filtered unique index, so an in-memory provider or SQLite would not prove anything.
///
/// By default a throwaway SQL Server 2022 container is started with Testcontainers (Docker required).
/// Set TEST_SQLSERVER_CONNECTION to reuse an existing server instead (each test class gets its own database).
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private MsSqlContainer? _container;
    private string _baseConnectionString = string.Empty;

    public async Task InitializeAsync()
    {
        var external = Environment.GetEnvironmentVariable("TEST_SQLSERVER_CONNECTION");
        if (!string.IsNullOrWhiteSpace(external))
        {
            _baseConnectionString = external;
            return;
        }

        _container = new MsSqlBuilder()
            .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
            .Build();
        await _container.StartAsync();
        _baseConnectionString = _container.GetConnectionString();
    }

    /// <summary>Connection string for a fresh, uniquely named database on the shared server.</summary>
    public string CreateDatabaseConnectionString()
    {
        var builder = new SqlConnectionStringBuilder(_baseConnectionString)
        {
            InitialCatalog = $"ClinicTests_{Guid.NewGuid():N}",
            TrustServerCertificate = true,
            MaxPoolSize = 200
        };
        return builder.ConnectionString;
    }

    public async Task DisposeAsync()
    {
        if (_container is not null) await _container.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SQL Server";
}
