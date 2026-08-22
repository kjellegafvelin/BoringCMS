using GeekProject.BoringCms.Docs;
using GeekProject.BoringCms.Options;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace GeekProject.BoringCms.Storage;

internal sealed class SqliteDocsStore(SqliteConnectionFactory connectionFactory, IOptions<BoringCmsOptions> options, IOptions<DocsOptions> docsOptions, IHostEnvironment environment) : IDocsStore
{
    private bool IncludeDrafts => options.Value.IncludeDrafts && environment.IsDevelopment();

    public async Task<DocsNode?> GetNodeAsync(string path, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, SourcePath, ParentId, Slug, RelativePath, Title, Description, Html, IsDraft, SortOrder, UpdatedAt
            FROM DocsNodes
            WHERE RelativePath = $path AND ($includeDrafts = 1 OR IsDraft = 0)
            LIMIT 1
            """;
        command.Parameters.AddWithValue("$path", PathOptions.NormalizeRelative(path));
        command.Parameters.AddWithValue("$includeDrafts", IncludeDrafts ? 1 : 0);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadNode(reader) : null;
    }

    public async Task<DocsNavigation> GetNavigationAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT RelativePath, Title, IsDraft, SortOrder
            FROM DocsNodes
            WHERE $includeDrafts = 1 OR IsDraft = 0
            ORDER BY COALESCE(SortOrder, 2147483647), Title
            """;
        command.Parameters.AddWithValue("$includeDrafts", IncludeDrafts ? 1 : 0);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var nodes = new List<(string Path, string Title, bool Draft, int? Order)>();
        while (await reader.ReadAsync(cancellationToken))
        {
            nodes.Add((reader.GetString(0), reader.GetString(1), reader.GetBoolean(2), reader.IsDBNull(3) ? null : reader.GetInt32(3)));
        }

        var items = nodes.Select(node => CreateNavigationItem(node.Path, node.Title, node.Draft, nodes, docsOptions.Value.Path)).ToList();
        return new DocsNavigation { Items = items.Where(item => item.ParentPath is null).Select(item => item.ToPublic()).ToList() };
    }

    private static NavigationItem CreateNavigationItem(string path, string title, bool draft, IReadOnlyList<(string Path, string Title, bool Draft, int? Order)> nodes, string docsPath)
    {
        var children = nodes.Where(node => ParentPath(node.Path) == path)
            .OrderBy(node => node.Order ?? int.MaxValue).ThenBy(node => node.Title)
            .Select(node => CreateNavigationItem(node.Path, node.Title, node.Draft, nodes, docsPath)).ToList();
        return new NavigationItem(path, title, draft, PathOptions.NormalizeRoute(docsPath) + (string.IsNullOrEmpty(path) ? "" : "/" + path), children, ParentPath(path));
    }

    private static string? ParentPath(string path)
    {
        var index = path.LastIndexOf('/');
        return index < 0 ? null : path[..index];
    }

    private static DocsNode ReadNode(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt64(0), SourcePath = reader.GetString(1), ParentId = reader.IsDBNull(2) ? null : reader.GetInt64(2),
        Slug = reader.GetString(3), RelativePath = reader.GetString(4), Title = reader.GetString(5), Description = reader.GetString(6), Html = reader.GetString(7),
        IsDraft = reader.GetBoolean(8), SortOrder = reader.IsDBNull(9) ? null : reader.GetInt32(9),
        UpdatedAt = DateTime.Parse(reader.GetString(10), null, System.Globalization.DateTimeStyles.RoundtripKind)
    };
}
