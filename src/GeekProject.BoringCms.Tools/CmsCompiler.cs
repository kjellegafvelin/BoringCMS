using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using GeekProject.BoringCms.Options;
using Microsoft.EntityFrameworkCore;

namespace GeekProject.BoringCms.Tools;

public sealed partial class CmsCompiler(
    IFrontMatterParser frontMatterParser,
    ISlugGenerator slugGenerator,
    IMarkdownRenderer markdownRenderer)
{
    private const int SchemaVersion = 3;

    public async Task CompileAsync(CmsCompilerOptions options, CancellationToken cancellationToken = default)
    {
        var databasePath = Path.GetFullPath(Path.Combine(options.ContentRoot, options.OutputDatabasePath));
        var ownsDatabase = false;
        try
        {
            await CompileCoreAsync(options, () => ownsDatabase = true, cancellationToken);
        }
        catch (Exception exception)
        {
            if (ownsDatabase)
            {
                try
                {
                    File.Delete(databasePath);
                }
                catch (Exception cleanupException) when (cleanupException is IOException or UnauthorizedAccessException)
                {
                    throw new CmsCompilationException("BCG003",
                        $"{exception.Message} Could not remove incomplete database '{databasePath}': {cleanupException.Message}. Remove it before rebuilding.", exception,
                        exception is CmsCompilationException diagnostic ? diagnostic.FilePath : databasePath);
                }
            }

            if (exception is IOException or UnauthorizedAccessException)
            {
                throw new CmsCompilationException("BCG003", $"Cannot compile content or write output: {exception.Message}", exception);
            }

            if (exception is Microsoft.Data.Sqlite.SqliteException sqlite && sqlite.SqliteErrorCode is 3 or 8 or 10 or 13 or 14)
            {
                throw new CmsCompilationException("BCG003", $"Cannot write database: {exception.Message}", exception, databasePath);
            }

            throw;
        }
    }

    private async Task CompileCoreAsync(CmsCompilerOptions options, Action databaseCreating, CancellationToken cancellationToken)
    {
        var contentRoot = Path.GetFullPath(options.ContentRoot);
        var databasePath = Path.GetFullPath(Path.Combine(contentRoot, options.OutputDatabasePath));
        var wwwrootPath = Path.GetFullPath(Path.Combine(contentRoot, options.WwwrootPath));
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        Directory.CreateDirectory(wwwrootPath);
        var generatedAssetsPath = Path.Combine(wwwrootPath, "assets");
        if (Directory.Exists(generatedAssetsPath))
        {
            Directory.Delete(generatedAssetsPath, true);
        }

        if (File.Exists(databasePath))
        {
            File.Delete(databasePath);
        }

        databaseCreating();
        var optionsBuilder = new DbContextOptionsBuilder<CmsCompilationDbContext>()
            .UseSqlite($"Data Source={databasePath};Pooling=False");
        await using var context = new CmsCompilationDbContext(optionsBuilder.Options);
        await context.Database.EnsureCreatedAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.Metadata.Add(new CompilationMetadata { SchemaVersion = SchemaVersion, CompiledAt = DateTime.UtcNow });

        if (options.CompileBlog)
        {
            await CompileBlogAsync(context, contentRoot, wwwrootPath, options, cancellationToken);
        }

        if (options.CompileDocs)
        {
            await CompileDocsAsync(context, contentRoot, wwwrootPath, options, cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task CompileBlogAsync(CmsCompilationDbContext context, string contentRoot, string wwwrootPath, CmsCompilerOptions options, CancellationToken cancellationToken)
    {
        var blogRoot = Path.Combine(contentRoot, "content", "blog");
        if (!Directory.Exists(blogRoot))
        {
            return;
        }

        var slugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var tagsByName = new Dictionary<string, CompiledBlogTag>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(blogRoot, "*.md", SearchOption.AllDirectories).OrderBy(path => path))
        {
            var relativeSourcePath = RelativePath(contentRoot, file);
            var document = await ReadDocumentAsync(file, cancellationToken);
            var title = RequiredString(document, "title", file);
            var slug = OptionalString(document, "slug") ?? slugGenerator.Generate(Path.GetFileNameWithoutExtension(file));
            if (string.IsNullOrWhiteSpace(slug) || !slugs.Add(slug))
            {
                throw new CmsCompilationException("BCG002", $"Duplicate or invalid blog slug '{slug}'.", filePath: file);
            }

            var html = RenderWithAssets(document.Body, file, contentRoot, wwwrootPath, options);
            var publishedAt = GetPublishedAt(file, blogRoot);
            var updatedAt = GetLastModified(file, contentRoot);
            var post = new CompiledBlogPost
            {
                SourcePath = relativeSourcePath,
                Slug = slug,
                Title = title,
                Description = GetDescription(document, html, file),
                Html = html,
                IsDraft = OptionalBool(document, "draft"),
                PublishedAt = publishedAt,
                UpdatedAt = updatedAt
            };
            foreach (var (tagName, position) in OptionalTags(document, file).Select((tag, index) => (tag, index)))
            {
                var normalizedName = tagName.ToUpperInvariant();
                if (!tagsByName.TryGetValue(normalizedName, out var tag))
                {
                    tag = new CompiledBlogTag { Name = normalizedName, DisplayName = tagName };
                    tagsByName.Add(normalizedName, tag);
                    context.BlogTags.Add(tag);
                }

                post.TagLinks.Add(new CompiledBlogPostTag { BlogPost = post, BlogTag = tag, Position = position });
            }

            context.BlogPosts.Add(post);
        }
    }

    private async Task CompileDocsAsync(CmsCompilationDbContext context, string contentRoot, string wwwrootPath, CmsCompilerOptions options, CancellationToken cancellationToken)
    {
        var docsRoot = Path.Combine(contentRoot, "content", "docs");
        if (!Directory.Exists(docsRoot))
        {
            return;
        }

        var records = new List<DocRecord>();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(docsRoot, "*.md", SearchOption.AllDirectories).OrderBy(path => path))
        {
            var relativeFile = Path.GetRelativePath(docsRoot, file).Replace('\\', '/');
            var document = await ReadDocumentAsync(file, cancellationToken);
            var directory = Path.GetDirectoryName(relativeFile)?.Replace('\\', '/') ?? "";
            var filename = Path.GetFileNameWithoutExtension(relativeFile);
            var isIndex = filename.Equals("index", StringComparison.OrdinalIgnoreCase);
            var slug = OptionalString(document, "slug") ?? slugGenerator.Generate(isIndex ? Path.GetFileName(directory) : filename);
            var relativePath = string.IsNullOrEmpty(directory) || !isIndex ? JoinPath(directory, slug) : directory;
            if (!paths.Add(relativePath))
            {
                throw new CmsCompilationException("BCG002", $"Duplicate docs path '{relativePath}'.", filePath: file);
            }

            var html = RenderWithAssets(document.Body, file, contentRoot, wwwrootPath, options);
            records.Add(new DocRecord(relativePath, directory, relativeFile, file, RequiredString(document, "title", file),
                GetDescription(document, html, file), html, OptionalBool(document, "draft"), OptionalInt(document, "order"), GetLastModified(file, contentRoot)));
        }

        var nodes = new Dictionary<string, CompiledDocsNode>(StringComparer.OrdinalIgnoreCase);
        foreach (var record in records.OrderBy(record => Depth(record.RelativePath)).ThenBy(record => record.RelativePath))
        {
            var parentPath = ParentPath(record.RelativePath);
            CompiledDocsNode? parent = parentPath is not null && nodes.TryGetValue(parentPath, out var parentNode) ? parentNode : null;
            if (parentPath is not null && parent is null)
            {
                throw new CmsCompilationException("BCG002", $"Docs node '{record.RelativePath}' has missing parent '{parentPath}'.", filePath: record.File);
            }

            var node = new CompiledDocsNode
            {
                SourcePath = RelativePath(contentRoot, record.File),
                Parent = parent,
                Slug = Path.GetFileName(record.RelativePath),
                RelativePath = record.RelativePath,
                Title = record.Title,
                Description = record.Description,
                Html = record.Html,
                IsDraft = record.IsDraft,
                SortOrder = record.SortOrder,
                UpdatedAt = record.UpdatedAt
            };
            context.DocsNodes.Add(node);
            nodes[record.RelativePath] = node;
        }
    }

    private string RenderWithAssets(string markdown, string markdownFile, string contentRoot, string wwwrootPath, CmsCompilerOptions options)
    {
        try
        {
            return RenderWithAssetsCore(markdown, markdownFile, contentRoot, wwwrootPath, options);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CmsCompilationException("BCG003", $"Cannot copy content assets: {exception.Message}", exception, markdownFile);
        }
    }

    private string RenderWithAssetsCore(string markdown, string markdownFile, string contentRoot, string wwwrootPath, CmsCompilerOptions options)
    {
        var directory = Path.GetDirectoryName(markdownFile)!;
        var sourceAssets = Path.Combine(directory, "assets");
        if (!Directory.Exists(sourceAssets))
        {
            return Render(markdown, contentRoot, options);
        }

        var contentDirectory = Path.Combine(contentRoot, "content");
        var relativeDirectory = Path.GetRelativePath(contentDirectory, directory).Replace('\\', '/');
        var targetRoot = Path.Combine(wwwrootPath, "assets", relativeDirectory.Replace('/', Path.DirectorySeparatorChar));
        foreach (var asset in Directory.EnumerateFiles(sourceAssets, "*", SearchOption.AllDirectories))
        {
            var relativeAsset = Path.GetRelativePath(sourceAssets, asset);
            var target = Path.Combine(targetRoot, relativeAsset);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(asset, target, true);
        }

        var assetPrefix = "/assets/" + relativeDirectory.Trim('/') + "/";
        markdown = Regex.Replace(markdown, "(?<![A-Za-z0-9_])(?:\\./)?assets/", assetPrefix.Replace("$", "$$"));
        return Render(markdown, contentRoot, options);
    }

    private string Render(string markdown, string contentRoot, CmsCompilerOptions options) =>
        markdownRenderer.Render(markdown, url => ResolveContentUrl(url, contentRoot, options));

    private string ResolveContentUrl(string url, string contentRoot, CmsCompilerOptions options)
    {
        if (!url.StartsWith("content/", StringComparison.OrdinalIgnoreCase))
        {
            return url;
        }

        var suffixIndex = url.IndexOfAny(['?', '#']);
        var sourcePath = suffixIndex < 0 ? url : url[..suffixIndex];
        var suffix = suffixIndex < 0 ? "" : url[suffixIndex..];
        var normalizedSourcePath = sourcePath.Replace('/', Path.DirectorySeparatorChar);
        var file = Path.GetFullPath(Path.Combine(contentRoot, normalizedSourcePath));
        if (!File.Exists(file) || !Path.GetExtension(file).Equals(".md", StringComparison.OrdinalIgnoreCase))
        {
            return url;
        }

        var document = ReadDocument(file);
        var filename = Path.GetFileNameWithoutExtension(file);
        var slug = OptionalString(document, "slug") ?? slugGenerator.Generate(filename);
        var relativePath = sourcePath["content/".Length..];

        if (relativePath.StartsWith("blog/", StringComparison.OrdinalIgnoreCase))
        {
            return JoinRoute(options.BlogPath, slug) + suffix;
        }

        if (relativePath.StartsWith("docs/", StringComparison.OrdinalIgnoreCase))
        {
            var docsRelativePath = relativePath["docs/".Length..];
            var directory = Path.GetDirectoryName(docsRelativePath)?.Replace('\\', '/') ?? "";
            var pagePath = filename.Equals("index", StringComparison.OrdinalIgnoreCase) ? directory : JoinPath(directory, slug);
            return JoinRoute(options.DocsPath, pagePath) + suffix;
        }

        return url;
    }

    private static string JoinRoute(string prefix, string path)
    {
        var normalizedPrefix = PathOptions.NormalizeRoute(prefix);
        return string.IsNullOrEmpty(path) ? normalizedPrefix : normalizedPrefix.TrimEnd('/') + "/" + path.Trim('/');
    }

    private static string RequiredString(MarkdownDocument document, string name, string file)
    {
        var value = OptionalString(document, name);
        return string.IsNullOrWhiteSpace(value) ? throw new CmsCompilationException("BCG002", $"Front matter field '{name}' is required.", filePath: file) : value;
    }

    private static string? OptionalString(MarkdownDocument document, string name)
    {
        if (!document.FrontMatter.TryGetValue(name, out var value)) return null;
        return value is string text ? text : throw InvalidField(name, "a string");
    }

    private static bool OptionalBool(MarkdownDocument document, string name)
    {
        if (!document.FrontMatter.TryGetValue(name, out var value)) return false;
        return value is bool boolean ? boolean : value is string text && bool.TryParse(text, out var result)
            ? result : throw InvalidField(name, "true or false");
    }

    private static int? OptionalInt(MarkdownDocument document, string name)
    {
        if (!document.FrontMatter.TryGetValue(name, out var value)) return null;
        return value is int number ? number : value is string text && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result)
            ? result : throw InvalidField(name, "a 32-bit integer");
    }

    private static CmsCompilationException InvalidField(string name, string expected) =>
        new("BCG002", $"Front matter field '{name}' must be {expected}.");

    private async Task<MarkdownDocument> ReadDocumentAsync(string file, CancellationToken cancellationToken)
    {
        try
        {
            return ParseDocument(await File.ReadAllTextAsync(file, cancellationToken), file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CmsCompilationException("BCG003", $"Cannot read Markdown: {exception.Message}", exception, file);
        }
    }

    private MarkdownDocument ReadDocument(string file)
    {
        try
        {
            return ParseDocument(File.ReadAllText(file), file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CmsCompilationException("BCG003", $"Cannot read Markdown: {exception.Message}", exception, file);
        }
    }

    private MarkdownDocument ParseDocument(string source, string file)
    {
        try
        {
            var document = frontMatterParser.Parse(source);
            RequiredString(document, "title", file);
            if (OptionalString(document, "slug") is { } slug && string.IsNullOrWhiteSpace(slug))
            {
                throw InvalidField("slug", "a nonblank string");
            }

            GetDescription(document, "", file);
            OptionalBool(document, "draft");
            OptionalInt(document, "order");
            OptionalTags(document, file);
            return document;
        }
        catch (CmsCompilationException exception)
        {
            throw exception.WithFile(file);
        }
        catch (InvalidDataException exception)
        {
            throw new CmsCompilationException("BCG002", exception.Message, exception, file);
        }
    }

    private static IReadOnlyList<string> OptionalTags(MarkdownDocument document, string file)
    {
        if (!document.FrontMatter.TryGetValue("tags", out var value) || value is null)
        {
            return [];
        }

        if (value is string || value is not IEnumerable<object?> values)
        {
            throw new CmsCompilationException("BCG002", "Front matter field 'tags' must be a YAML sequence.", filePath: file);
        }

        var tags = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in values)
        {
            var tag = (item as string)?.Trim();
            if (string.IsNullOrWhiteSpace(tag))
            {
                throw new CmsCompilationException("BCG002", "Front matter field 'tags' must contain nonblank strings.", filePath: file);
            }

            if (seen.Add(tag))
            {
                tags.Add(tag);
            }
        }

        return tags;
    }

    private static string GetDescription(MarkdownDocument document, string html, string file)
    {
        var description = OptionalString(document, "description");
        if (!string.IsNullOrWhiteSpace(description))
        {
            return description.Length <= 200
                ? description
                : throw new CmsCompilationException("BCG002", "Front matter field 'description' must be 200 characters or fewer.", filePath: file);
        }

        var paragraphMatch = FindParagraphTag().Match(html);
        var source = paragraphMatch.Success ? paragraphMatch.Groups[1].Value : html;
        var text = StripHtmlTags().Replace(source, " ");
        text = NormalizeWhitespace().Replace(WebUtility.HtmlDecode(text), " ").Trim();

        return text.Length <= 200 ? text : $"{text[..197].TrimEnd()}...";
    }

    private static DateTime GetPublishedAt(string file, string blogRoot)
    {
        var relative = Path.GetRelativePath(blogRoot, file).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (relative.Length < 4 ||
            !int.TryParse(relative[0], NumberStyles.None, CultureInfo.InvariantCulture, out var year) ||
            !int.TryParse(relative[1], NumberStyles.None, CultureInfo.InvariantCulture, out var month) ||
            !int.TryParse(relative[2], NumberStyles.None, CultureInfo.InvariantCulture, out var day))
        {
            throw new CmsCompilationException("BCG002", "Blog file must be under content/blog/<yyyy>/<MM>/<dd>/.", filePath: file);
        }

        try
        {
            return new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Utc);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            throw new CmsCompilationException("BCG002", "Blog file must be under content/blog/<yyyy>/<MM>/<dd>/.", exception, file);
        }
    }

    private static DateTime GetLastModified(string file, string workingDirectory)
    {
        try
        {
            var relative = RelativePath(workingDirectory, file);
            using var process = Process.Start(new ProcessStartInfo("git", $"log -1 --format=%cI -- \"{relative}\"")
            {
                WorkingDirectory = workingDirectory, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true
            });
            if (process is not null)
            {
                var output = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();
                if (process.ExitCode == 0 && DateTimeOffset.TryParse(output, out var date))
                {
                    return date.UtcDateTime;
                }
            }
        }
        catch (Exception)
        {
        }

        return File.GetLastWriteTimeUtc(file);
    }

    private static string RelativePath(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');
    private static string JoinPath(string left, string right) => string.IsNullOrEmpty(left) ? right : left + "/" + right;
    private static string? ParentPath(string path) => path.LastIndexOf('/') is var index && index >= 0 ? path[..index] : null;
    private static int Depth(string path) => string.IsNullOrEmpty(path) ? 0 : path.Count(character => character == '/') + 1;

    [GeneratedRegex("<p\\b[^>]*>(.*?)</p>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex FindParagraphTag();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex StripHtmlTags();

    [GeneratedRegex("\\s+")]
    private static partial Regex NormalizeWhitespace();

    private sealed record DocRecord(string RelativePath, string Directory, string RelativeFile, string File, string Title, string Description, string Html, bool IsDraft, int? SortOrder, DateTime UpdatedAt);
}
