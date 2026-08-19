using GeekProject.BoringCms.Docs;

namespace GeekProject.BoringCms.Sample.ViewModels;

public sealed class DocsPageViewModel
{
    public string Title { get; init; } = "";
    public string Html { get; init; } = "";
    public string Url { get; init; } = "";
    public bool IsDraft { get; init; }
    public DateTime UpdatedAt { get; init; }
    public DocsNavigation Navigation { get; init; } = new();
}