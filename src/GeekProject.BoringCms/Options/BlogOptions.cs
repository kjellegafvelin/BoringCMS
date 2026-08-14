namespace GeekProject.BoringCms.Options;

public sealed class BlogOptions
{
    public string Path { get; set; } = "/blog";
    public bool UseDefaultViews { get; set; } = true;
}
