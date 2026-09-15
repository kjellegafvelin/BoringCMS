using GeekProject.BoringCms.Tools;
using Microsoft.EntityFrameworkCore;

namespace GeekProject.BoringCms.Tools.Tests;

public sealed class CompilerTests
{
    [Theory]
    [InlineData("---\ntitle: Test\ndraft: maybe\n---", "BCG002")]
    [InlineData("---\ntitle: Test\norder: abc\n---", "BCG002")]
    [InlineData("---\ntitle: []\n---", "BCG002")]
    [InlineData("---\ntitle: Test\nTitle: Other\n---", "BCG002")]
    [InlineData("---\ntitle: Test\nslug: null\n---", "BCG002")]
    [InlineData("---\ntitle: Test\norder: 2147483648\n---", "BCG002")]
    [InlineData("---\ntitle: Test\ntags: [null]\n---", "BCG002")]
    [InlineData("---\ntitle: Test", "BCG002")]
    [InlineData("---\ntitle: Test\n\tdraft: false\n---", "BCG001")]
    public async Task Compiler_reports_file_and_removes_failed_database(string source, string code)
    {
        var root = Path.Combine(Path.GetTempPath(), "boringcms-tests", Guid.NewGuid().ToString("N"));
        var directory = Path.Combine(root, "content", "docs");
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, "index.md");
        try
        {
            await File.WriteAllTextAsync(file, source, TestContext.Current.CancellationToken);
            var compiler = new CmsCompiler(new FrontMatterParser(), new SlugGenerator(), new MarkdownRenderer());
            var exception = await Assert.ThrowsAsync<CmsCompilationException>(() => compiler.CompileAsync(
                new CmsCompilerOptions { ContentRoot = root }, TestContext.Current.CancellationToken));
            Assert.Equal(code, exception.Code);
            Assert.Equal(file, exception.FilePath);
            Assert.False(File.Exists(Path.Combine(root, "site.db")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Compiler_attributes_linked_yaml_to_target()
    {
        var root = Path.Combine(Path.GetTempPath(), "boringcms-tests", Guid.NewGuid().ToString("N"));
        var directory = Path.Combine(root, "content", "docs");
        Directory.CreateDirectory(directory);
        var target = Path.Combine(directory, "z.md");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "index.md"), "---\ntitle: Docs\n---\n[link](content/docs/z.md)", TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(target, "---\ntitle: Test\n\tdraft: false\n---", TestContext.Current.CancellationToken);
            var exception = await Assert.ThrowsAsync<CmsCompilationException>(() => new CmsCompiler(new FrontMatterParser(), new SlugGenerator(), new MarkdownRenderer())
                .CompileAsync(new CmsCompilerOptions { ContentRoot = root }, TestContext.Current.CancellationToken));
            Assert.Equal(target, exception.FilePath);
            Assert.Equal(3, exception.Line);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Formatter_preserves_literal_path_and_flattens_message()
    {
        var path = Path.Combine(Path.GetTempPath(), "docs (test)", "caf\u00e9.md");
        var exception = new CmsCompilationException("BCG001", "Bad YAML\r\nMore\ttext", filePath: path, line: 3, column: 1);
        Assert.Equal($"{path}(3,1): error BCG001: Bad YAML  More text", CmsDiagnosticFormatter.Format(exception));
        Assert.Equal($"{path}: error BCG002: Invalid metadata", CmsDiagnosticFormatter.Format(
            new CmsCompilationException("BCG002", "Invalid metadata", filePath: path)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("draft: false\norder: 10")]
    [InlineData("draft: 'true'\norder: '10'")]
    public async Task Compiler_accepts_valid_metadata_defaults_and_scalars(string metadata)
    {
        var root = Path.Combine(Path.GetTempPath(), "boringcms-tests", Guid.NewGuid().ToString("N"));
        var directory = Path.Combine(root, "content", "docs");
        Directory.CreateDirectory(directory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "index.md"), $"---\ntitle: Docs\n{metadata}\n---\nBody", TestContext.Current.CancellationToken);
            await new CmsCompiler(new FrontMatterParser(), new SlugGenerator(), new MarkdownRenderer())
                .CompileAsync(new CmsCompilerOptions { ContentRoot = root }, TestContext.Current.CancellationToken);
            Assert.True(File.Exists(Path.Combine(root, "site.db")));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData("---\ntitle: \"Test\"\n\tdraft: false\n---", 3, 1)]
    [InlineData("\uFEFF---\n\ntitle: @bad\n---", 3, 9)]
    public void Parser_reports_other_syntax_locations(string source, long line, long column)
    {
        var exception = Assert.Throws<CmsCompilationException>(() => new FrontMatterParser().Parse(source));
        Assert.Equal(line, exception.Line);
        Assert.Equal(column, exception.Column);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void Parser_reports_yaml_source_location(string newline)
    {
        var source = string.Join(newline, "---", "title: Test", "\tdraft: false", "---", "Body");
        var exception = Assert.Throws<CmsCompilationException>(() => new FrontMatterParser().Parse(source));
        Assert.Equal("BCG001", exception.Code);
        Assert.Equal(3, exception.Line);
        Assert.Equal(1, exception.Column);
        Assert.Contains("tab", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(exception.InnerException);
    }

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

            await Assert.ThrowsAsync<CmsCompilationException>(() => new CmsCompiler(new FrontMatterParser(), new SlugGenerator(), new MarkdownRenderer())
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
