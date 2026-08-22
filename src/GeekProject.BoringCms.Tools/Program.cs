namespace GeekProject.BoringCms.Tools;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var options = new CmsCompilerOptions();
        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--content-root": options.ContentRoot = args[++index]; break;
                case "--database": options.OutputDatabasePath = args[++index]; break;
                case "--wwwroot": options.WwwrootPath = args[++index]; break;
                case "--blog-path": options.BlogPath = args[++index]; break;
                case "--docs-path": options.DocsPath = args[++index]; break;
                case "--blog-only": options.CompileDocs = false; break;
                case "--docs-only": options.CompileBlog = false; break;
                default: throw new ArgumentException($"Unknown argument '{args[index]}'.");
            }
        }

        var compiler = new CmsCompiler(new FrontMatterParser(), new SlugGenerator(), new MarkdownRenderer());
        await compiler.CompileAsync(options);
        return 0;
    }
}
