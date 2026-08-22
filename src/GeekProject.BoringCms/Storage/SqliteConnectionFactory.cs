using GeekProject.BoringCms.Options;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace GeekProject.BoringCms.Storage;

internal sealed class SqliteConnectionFactory
{
    private const int ExpectedSchemaVersion = 2;
    private readonly string connectionString;
    private readonly SemaphoreSlim validationLock = new(1, 1);
    private bool validated;

    public SqliteConnectionFactory(IOptions<BoringCmsOptions> options, IHostEnvironment environment)
    {
        var databasePath = options.Value.DatabasePath;
        if (!Path.IsPathFullyQualified(databasePath))
        {
            databasePath = Path.Combine(environment.ContentRootPath, databasePath);
        }

        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Cache = SqliteCacheMode.Shared,
            Pooling = true
        }.ToString();
    }

    public string ConnectionString => connectionString;

    public async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await ValidateSchemaAsync(connection, cancellationToken);
        return connection;
    }

    private async Task ValidateSchemaAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        if (validated) return;
        await validationLock.WaitAsync(cancellationToken);
        try
        {
            if (validated) return;
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT SchemaVersion FROM Meta LIMIT 1";
            var version = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
            if (version != ExpectedSchemaVersion)
            {
                throw new InvalidOperationException($"Unsupported BoringCMS database schema version {version}; expected {ExpectedSchemaVersion}.");
            }
            validated = true;
        }
        finally
        {
            validationLock.Release();
        }
    }
}
