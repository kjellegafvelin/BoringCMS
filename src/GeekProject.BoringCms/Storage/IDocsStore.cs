using GeekProject.BoringCms.Docs;

namespace GeekProject.BoringCms.Storage;

public interface IDocsStore
{
    Task<DocsNode?> GetNodeAsync(string path, CancellationToken cancellationToken = default);
    Task<DocsNavigation> GetNavigationAsync(CancellationToken cancellationToken = default);
}
