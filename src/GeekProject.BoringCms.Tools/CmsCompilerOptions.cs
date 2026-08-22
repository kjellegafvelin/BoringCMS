namespace GeekProject.BoringCms.Tools;

public sealed class CmsCompilerOptions
{
    public string ContentRoot { get; set; } = Directory.GetCurrentDirectory();
    public string OutputDatabasePath { get; set; } = "site.db";
    public string WwwrootPath { get; set; } = "wwwroot";
    public string BlogPath { get; set; } = "/blog";
    public string DocsPath { get; set; } = "/docs";
    public bool CompileBlog { get; set; } = true;
    public bool CompileDocs { get; set; } = true;
}
