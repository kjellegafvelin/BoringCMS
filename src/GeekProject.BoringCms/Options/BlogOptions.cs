namespace GeekProject.BoringCms.Options;

public sealed class BlogOptions
{
    public string Path { get; set; } = "/blog";
    public int DefaultPageSize { get; set; } = 10;
    public int MaxPageSize { get; set; } = 100;
}
