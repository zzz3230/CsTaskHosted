using CsTaskHosted.DbIntegration;
using Npgsql;
using NUnit.Framework;
using Testcontainers.PostgreSql;

namespace CsTaskHosted.IntegrationTests;

[SetUpFixture]
public class PostgresFixture
{
    private static readonly PostgreSqlContainer Container =
        new PostgreSqlBuilder("postgres:18-alpine").Build();

    public static NpgsqlDataSource DataSource { get; private set; } = null!;

    [OneTimeSetUp]
    public async Task Start()
    {
        await Container.StartAsync();
        DataSource = NpgsqlDataSource.Create(Container.GetConnectionString());
        await DatabaseSchema.ApplyAsync(DataSource, CancellationToken.None);
    }

    [OneTimeTearDown]
    public async Task Stop()
    {
        await DataSource.DisposeAsync();
        await Container.DisposeAsync();
    }
}
