using GeekProject.BoringCms.Tools;
using Microsoft.EntityFrameworkCore;

namespace GeekProject.BoringCms.Tools.Tests;

public sealed class CompilerTests
{
    [Theory]
    [InlineData("My First Post", "my-first-post")]
    [InlineData("C# Tips & Tricks", "csharp-tips-tricks")]
    [InlineData("Hello, World!", "hello-world")]
    public void SlugGenerator_creates_expected_slugs(string value, string expected)
    {
        Assert.Equal(expected, new SlugGenerator().Generate(value));
    }

    [Fact]
    public async Task Compiler_writes_blog_docs_dates_and_assets()
    {
        var root = Path.Combine(Path.GetTempPath(), "boringcms-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "content", "blog", "2026", "08", "14", "assets"));
        Directory.CreateDirectory(Path.Combine(root, "content", "docs", "guide"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(root, "content", "blog", "2026", "08", "14", "post.md"), """
                ---
                title: Test Post
                description: Authored summary
                tags:
                  - CMS
                  - DotNet
                  - cms
                ---
                Body with ![asset](assets/image.txt), [this post](content/blog/2026/08/14/post.md), and [installation](content/docs/guide/install.md#start).
                """, TestContext.Current.CancellationToken);
            Directory.CreateDirectory(Path.Combine(root, "content", "blog", "2026", "08", "15"));
            await File.WriteAllTextAsync(Path.Combine(root, "content", "blog", "2026", "08", "15", "other.md"), """
                ---
                title: Other Post
                tags: [cms, Extra]
                ---
                Other body.
                """, TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(root, "content", "blog", "2026", "08", "14", "assets", "image.txt"), "asset", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(root, "content", "docs", "index.md"), "---\ntitle: Docs\n---\nRoot", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(root, "content", "docs", "guide", "index.md"), "---\ntitle: Guide\n---\nGuide", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(root, "content", "docs", "guide", "install.md"), $"---\ntitle: Install\nslug: setup\norder: 10\n---\n{new string('a', 210)}", TestContext.Current.CancellationToken);

            await new CmsCompiler(new FrontMatterParser(), new SlugGenerator(), new MarkdownRenderer()).CompileAsync(new CmsCompilerOptions
            {
                ContentRoot = root,
                BlogPath = "/news",
                DocsPath = "/manual"
            }, TestContext.Current.CancellationToken);

            Assert.True(File.Exists(Path.Combine(root, "site.db")));
            Assert.True(File.Exists(Path.Combine(root, "wwwroot", "assets", "blog", "2026", "08", "14", "image.txt")));
            var dbOptions = new DbContextOptionsBuilder<CmsCompilationDbContext>()
                .UseSqlite($"Data Source={Path.Combine(root, "site.db")};Pooling=False")
                .Options;
            await using (var context = new CmsCompilationDbContext(dbOptions))
            {
                var blogPost = await context.BlogPosts
                    .Include(post => post.TagLinks)
                    .ThenInclude(link => link.BlogTag)
                    .SingleAsync(post => post.Slug == "post", TestContext.Current.CancellationToken);
                Assert.Equal("post", blogPost.Slug);
                Assert.Equal("Authored summary", blogPost.Description);
                Assert.Equal(new DateTime(2026, 8, 14, 0, 0, 0, DateTimeKind.Utc), blogPost.PublishedAt);
                Assert.Equal(["CMS", "DotNet"], blogPost.TagLinks.OrderBy(link => link.Position).Select(link => link.BlogTag.DisplayName));
                Assert.Equal(["CMS", "DotNet", "Extra"], await context.BlogTags.OrderBy(tag => tag.Name).Select(tag => tag.DisplayName).ToListAsync(TestContext.Current.CancellationToken));
                Assert.Equal(3, await context.Metadata.Select(metadata => metadata.SchemaVersion).SingleAsync(TestContext.Current.CancellationToken));
                Assert.Contains("/assets/blog/2026/08/14/image.txt", blogPost.Html);
                Assert.Contains("href=\"/news/post\"", blogPost.Html);
                Assert.Contains("href=\"/manual/guide/setup#start\"", blogPost.Html);
                Assert.Equal(3, await context.DocsNodes.CountAsync(TestContext.Current.CancellationToken));
                Assert.Equal("Root", (await context.DocsNodes.SingleAsync(node => node.Title == "Docs", TestContext.Current.CancellationToken)).Description);
                var generatedDescription = (await context.DocsNodes.SingleAsync(node => node.Title == "Install", TestContext.Current.CancellationToken)).Description;
                Assert.Equal(200, generatedDescription.Length);
                Assert.Equal($"{new string('a', 197)}...", generatedDescription);
                await context.Database.CloseConnectionAsync();
            }
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Theory]
    [InlineData("tags: cms")]
    [InlineData("tags:\n  - ' '")]
    public async Task Compiler_rejects_invalid_blog_tags(string tags)
    {
        var root = Path.Combine(Path.GetTempPath(), "boringcms-tests", Guid.NewGuid().ToString("N"));
        var blogPath = Path.Combine(root, "content", "blog", "2026", "08", "14");
        Directory.CreateDirectory(blogPath);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(blogPath, "post.md"), $"""
                ---
                title: Test Post
                {tags}
                ---
                Body.
                """, TestContext.Current.CancellationToken);

            await Assert.ThrowsAsync<InvalidDataException>(() => new CmsCompiler(new FrontMatterParser(), new SlugGenerator(), new MarkdownRenderer())
                .CompileAsync(new CmsCompilerOptions { ContentRoot = root, CompileDocs = false }, TestContext.Current.CancellationToken));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }
}
