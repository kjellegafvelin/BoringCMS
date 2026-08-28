using GeekProject.BoringCms.Extensions;
using GeekProject.BoringCms.Options;
using GeekProject.BoringCms.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GeekProject.BoringCms.Tests;

public sealed class BlogPagingTests
{
    [Fact]
    public async Task GetPostsPageAsync_filters_orders_and_counts_visible_posts()
    {
        var root = CreateRoot();
        IHost? host = null;
        try
        {
            await CreateDatabaseAsync(root);
            host = CreateHost(root, includeDrafts: false, environmentName: Environments.Production);
            var store = host.Services.GetRequiredService<IBlogStore>();

            var firstPage = await store.GetPostsPageAsync(1, 2, TestContext.Current.CancellationToken);
            var secondPage = await store.GetPostsPageAsync(2, 2, TestContext.Current.CancellationToken);

            Assert.Equal(3, firstPage.TotalCount);
            Assert.Equal(2, firstPage.TotalPages);
            Assert.Equal(["newest", "same-date-a"], firstPage.Posts.Select(post => post.Slug));
            Assert.Equal("Newest description", firstPage.Posts[0].Description);
            Assert.Equal(["same-date-b"], secondPage.Posts.Select(post => post.Slug));

            var outOfRangePage = await store.GetPostsPageAsync(int.MaxValue, 2, TestContext.Current.CancellationToken);
            Assert.Empty(outOfRangePage.Posts);
        }
        finally
        {
            host?.Dispose();
            SqliteConnection.ClearAllPools();
            DeleteRoot(root);
        }
    }

    [Fact]
    public async Task GetPostsPageAsync_includes_drafts_only_in_development_when_enabled()
    {
        var root = CreateRoot();
        IHost? host = null;
        try
        {
            await CreateDatabaseAsync(root);
            host = CreateHost(root, includeDrafts: true, environmentName: Environments.Development);
            var store = host.Services.GetRequiredService<IBlogStore>();

            var result = await store.GetPostsPageAsync(1, 10, TestContext.Current.CancellationToken);

            Assert.Equal(4, result.TotalCount);
            Assert.Contains(result.Posts, post => post.Slug == "draft");
        }
        finally
        {
            host?.Dispose();
            SqliteConnection.ClearAllPools();
            DeleteRoot(root);
        }
    }

    [Fact]
    public async Task GetPostsByTagsAsync_matches_any_tag_orders_limits_and_projects_tags()
    {
        var root = CreateRoot();
        IHost? host = null;
        try
        {
            await CreateDatabaseAsync(root);
            host = CreateHost(root, includeDrafts: false, environmentName: Environments.Production);
            var store = host.Services.GetRequiredService<IBlogStore>();

            var posts = await store.GetPostsByTagsAsync([" BORINGcms ", "markdown", "boringcms"], 3, TestContext.Current.CancellationToken);

            Assert.Equal(["newest", "same-date-a", "same-date-b"], posts.Select(post => post.Slug));
            Assert.Equal(["boringcms", "dotnet"], posts[0].Tags);
            Assert.Equal(["boringcms", "markdown"], posts[1].Tags);
            Assert.Equal(["markdown"], posts[2].Tags);

            var limited = await store.GetPostsByTagsAsync(["boringcms", "markdown"], 2, TestContext.Current.CancellationToken);
            Assert.Equal(["newest", "same-date-a"], limited.Select(post => post.Slug));
        }
        finally
        {
            host?.Dispose();
            SqliteConnection.ClearAllPools();
            DeleteRoot(root);
        }
    }

    [Fact]
    public async Task GetAllTagsAsync_lists_tags_from_visible_posts()
    {
        var root = CreateRoot();
        IHost? host = null;
        try
        {
            await CreateDatabaseAsync(root);
            host = CreateHost(root, includeDrafts: false, environmentName: Environments.Production);
            var store = host.Services.GetRequiredService<IBlogStore>();

            Assert.Equal(["boringcms", "dotnet", "markdown"], await store.GetAllTagsAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            host?.Dispose();
            SqliteConnection.ClearAllPools();
            DeleteRoot(root);
        }
    }

    [Fact]
    public async Task Tag_queries_include_development_drafts_but_not_future_posts()
    {
        var root = CreateRoot();
        IHost? host = null;
        try
        {
            await CreateDatabaseAsync(root);
            host = CreateHost(root, includeDrafts: true, environmentName: Environments.Development);
            var store = host.Services.GetRequiredService<IBlogStore>();

            Assert.Equal(["draft"], (await store.GetPostsByTagsAsync(["preview"], 10, TestContext.Current.CancellationToken)).Select(post => post.Slug));
            Assert.Empty(await store.GetPostsByTagsAsync(["scheduled"], 10, TestContext.Current.CancellationToken));
            Assert.Equal(["boringcms", "dotnet", "markdown", "preview"], await store.GetAllTagsAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            host?.Dispose();
            SqliteConnection.ClearAllPools();
            DeleteRoot(root);
        }
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task GetPostsPageAsync_rejects_invalid_paging_values(int page, int pageSize)
    {
        var root = CreateRoot();
        IHost? host = null;
        try
        {
            await CreateDatabaseAsync(root);
            host = CreateHost(root, includeDrafts: false, environmentName: Environments.Production);
            var store = host.Services.GetRequiredService<IBlogStore>();

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => store.GetPostsPageAsync(page, pageSize, TestContext.Current.CancellationToken));
        }
        finally
        {
            host?.Dispose();
            SqliteConnection.ClearAllPools();
            DeleteRoot(root);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task GetPostsByTagsAsync_rejects_invalid_counts(int count)
    {
        var root = CreateRoot();
        IHost? host = null;
        try
        {
            await CreateDatabaseAsync(root);
            host = CreateHost(root, includeDrafts: false, environmentName: Environments.Production);
            var store = host.Services.GetRequiredService<IBlogStore>();

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => store.GetPostsByTagsAsync(["boringcms"], count, TestContext.Current.CancellationToken));
            await Assert.ThrowsAsync<ArgumentException>(() => store.GetPostsByTagsAsync([], 1, TestContext.Current.CancellationToken));
        }
        finally
        {
            host?.Dispose();
            SqliteConnection.ClearAllPools();
            DeleteRoot(root);
        }
    }

    private static IHost CreateHost(string root, bool includeDrafts, string environmentName) =>
        Host.CreateDefaultBuilder()
            .UseContentRoot(root)
            .UseEnvironment(environmentName)
            .ConfigureServices(services => services
                .AddBoringCms(options =>
                {
                    options.DatabasePath = "site.db";
                    options.IncludeDrafts = includeDrafts;
                })
                .AddBlog())
            .Build();

    private static async Task CreateDatabaseAsync(string root)
    {
        await using var connection = new SqliteConnection($"Data Source={Path.Combine(root, "site.db")};Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE Meta (SchemaVersion INTEGER NOT NULL);
            INSERT INTO Meta (SchemaVersion) VALUES (3);
            CREATE TABLE BlogPosts (
                Id INTEGER PRIMARY KEY,
                SourcePath TEXT NOT NULL,
                Slug TEXT NOT NULL,
                Title TEXT NOT NULL,
                Description TEXT NOT NULL,
                Html TEXT NOT NULL,
                IsDraft INTEGER NOT NULL,
                PublishedAt TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL
            );
            CREATE TABLE BlogTags (
                Id INTEGER PRIMARY KEY,
                Name TEXT NOT NULL,
                DisplayName TEXT NOT NULL
            );
            CREATE UNIQUE INDEX IX_BlogTags_Name ON BlogTags (Name);
            CREATE TABLE BlogPostTags (
                BlogPostId INTEGER NOT NULL,
                BlogTagId INTEGER NOT NULL,
                Position INTEGER NOT NULL,
                PRIMARY KEY (BlogPostId, BlogTagId)
            );
            INSERT INTO BlogTags VALUES
                (1, 'BORINGCMS', 'boringcms'),
                (2, 'DOTNET', 'dotnet'),
                (3, 'MARKDOWN', 'markdown'),
                (4, 'PREVIEW', 'preview'),
                (5, 'SCHEDULED', 'scheduled');
            INSERT INTO BlogPosts VALUES
                (1, 'newest.md', 'newest', 'Newest', 'Newest description', '<p>Newest</p>', 0, '2026-08-18T00:00:00.0000000Z', '2026-08-18T00:00:00.0000000Z'),
                (2, 'same-date-a.md', 'same-date-a', 'Same Date A', 'A description', '<p>A</p>', 0, '2026-08-17T00:00:00.0000000Z', '2026-08-17T00:00:00.0000000Z'),
                (3, 'same-date-b.md', 'same-date-b', 'Same Date B', 'B description', '<p>B</p>', 0, '2026-08-17T00:00:00.0000000Z', '2026-08-17T00:00:00.0000000Z'),
                (4, 'future.md', 'future', 'Future', 'Future description', '<p>Future</p>', 0, '2099-01-01T00:00:00.0000000Z', '2099-01-01T00:00:00.0000000Z'),
                (5, 'draft.md', 'draft', 'Draft', 'Draft description', '<p>Draft</p>', 1, '2026-08-16T00:00:00.0000000Z', '2026-08-16T00:00:00.0000000Z');
            INSERT INTO BlogPostTags VALUES
                (1, 1, 0), (1, 2, 1),
                (2, 1, 0), (2, 3, 1),
                (3, 3, 0),
                (4, 5, 0),
                (5, 1, 0), (5, 4, 1);
            """;
        await command.ExecuteNonQueryAsync();
    }

    private static string CreateRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "boringcms-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private static void DeleteRoot(string root)
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }
}