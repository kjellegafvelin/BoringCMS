namespace GeekProject.BoringCms.Docs;

public sealed class DocsNode
{
    public long Id { get; init; }
    public string SourcePath { get; init; } = "";
    public long? ParentId { get; init; }
    public string Slug { get; init; } = "";
    public string RelativePath { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Html { get; init; } = "";
    public bool IsDraft { get; init; }
    public int? SortOrder { get; init; }
    public DateTime UpdatedAt { get; init; }
}
