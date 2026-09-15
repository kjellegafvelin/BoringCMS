namespace GeekProject.BoringCms.Tools;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        var verbose = args.Contains("--verbose", StringComparer.Ordinal);
        try
        {
            return await RunAsync(args);
        }
        catch (Exception exception)
        {
            var diagnostic = exception as CmsCompilationException ??
                new CmsCompilationException("BCG999", "Unexpected compiler failure. Run with --verbose for details.", exception);
            Console.Error.WriteLine(CmsDiagnosticFormatter.Format(diagnostic));
            if (verbose)
            {
                var details = System.Text.Json.JsonSerializer.Serialize(exception.ToString());
                Console.Out.WriteLine("BoringCms details: " + details.Replace(":", "\\u003A", StringComparison.Ordinal));
            }

            return diagnostic.Code == "BCG004" ? 2 : 1;
        }
    }

    private static async Task<int> RunAsync(string[] args)
    {
        var options = new CmsCompilerOptions();
        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--content-root": options.ContentRoot = Value(args, ref index); break;
                case "--database": options.OutputDatabasePath = Value(args, ref index); break;
                case "--wwwroot": options.WwwrootPath = Value(args, ref index); break;
                case "--blog-path": options.BlogPath = Value(args, ref index); break;
                case "--docs-path": options.DocsPath = Value(args, ref index); break;
                case "--blog-only": options.CompileDocs = false; break;
                case "--docs-only": options.CompileBlog = false; break;
                case "--verbose": break;
                default: throw new CmsCompilationException("BCG004", $"Unknown argument '{args[index]}'.");
            }
        }

        try
        {
            options.ContentRoot = Path.GetFullPath(options.ContentRoot);
            Path.GetFullPath(Path.Combine(options.ContentRoot, options.OutputDatabasePath));
            Path.GetFullPath(Path.Combine(options.ContentRoot, options.WwwrootPath));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new CmsCompilationException("BCG004", $"Invalid compiler path: {exception.Message}", exception);
        }

        var compiler = new CmsCompiler(new FrontMatterParser(), new SlugGenerator(), new MarkdownRenderer());
        await compiler.CompileAsync(options);
        return 0;
    }

    private static string Value(string[] args, ref int index)
    {
        var option = args[index];
        if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]) || args[index + 1].StartsWith("--", StringComparison.Ordinal))
        {
            throw new CmsCompilationException("BCG004", $"Argument '{option}' requires a value.");
        }

        return args[++index];
    }
}
