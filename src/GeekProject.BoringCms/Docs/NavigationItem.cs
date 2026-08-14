namespace GeekProject.BoringCms.Docs;

internal sealed record NavigationItem(string Path, string Title, bool Draft, string Url, IReadOnlyList<NavigationItem> Children, string? ParentPath)
{
    public DocsNavigationItem ToPublic() => new() { Title = Title, RelativePath = Path, Url = Url, IsDraft = Draft, Children = Children.Select(child => child.ToPublic()).ToList() };
}
