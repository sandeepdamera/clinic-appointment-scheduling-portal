namespace ClinicScheduling.Api.Tests.Infrastructure;

[Collection(SqlServerCollection.Name)]
public abstract class IntegrationTestBase(SqlServerFixture sql) : IAsyncLifetime
{
    protected SqlServerFixture Sql { get; } = sql;
    protected ClinicApiFactory Factory { get; private set; } = null!;

    public virtual Task InitializeAsync()
    {
        Factory = new ClinicApiFactory(Sql.CreateDatabaseConnectionString());
        _ = Factory.Server; // boot the host so migrations + staff seed run before the test body
        return Task.CompletedTask;
    }

    public virtual async Task DisposeAsync() => await Factory.DisposeAsync();
}
