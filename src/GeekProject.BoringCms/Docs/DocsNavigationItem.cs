namespace GeekProject.BoringCms.Docs;

public sealed class DocsNavigationItem
{
    public string Title { get; init; } = "";
    public string RelativePath { get; init; } = "";
    public string Url { get; init; } = "";
    public bool IsDraft { get; init; }
    public IReadOnlyList<DocsNavigationItem> Children { get; init; } = [];
}
