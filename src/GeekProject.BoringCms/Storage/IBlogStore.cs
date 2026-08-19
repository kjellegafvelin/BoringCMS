using GeekProject.BoringCms.Blog;

namespace GeekProject.BoringCms.Storage;

public interface IBlogStore
{
    Task<BlogPost?> GetPostAsync(string slug, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BlogPost>> GetPostsAsync(CancellationToken cancellationToken = default);
    Task<BlogPostPage> GetPostsPageAsync(int page, int pageSize, CancellationToken cancellationToken = default);
}
