namespace GeekProject.BoringCms.Blog;

public sealed class BlogPost
{
    public long Id { get; init; }
    public string SourcePath { get; init; } = "";
    public string Slug { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Html { get; init; } = "";
    public bool IsDraft { get; init; }
    public DateTime PublishedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = [];
}
