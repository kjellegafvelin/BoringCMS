using Microsoft.EntityFrameworkCore;

namespace GeekProject.BoringCms.Storage;

internal sealed class BlogDbContext(DbContextOptions<BlogDbContext> options) : DbContext(options)
{
    public DbSet<BlogPostEntity> BlogPosts => Set<BlogPostEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var blogPosts = modelBuilder.Entity<BlogPostEntity>();
        blogPosts.ToTable("BlogPosts");
        blogPosts.HasKey(post => post.Id);
        blogPosts.Property(post => post.Id).HasColumnName("Id");
        blogPosts.Property(post => post.SourcePath).HasColumnName("SourcePath").IsRequired();
        blogPosts.Property(post => post.Slug).HasColumnName("Slug").IsRequired();
        blogPosts.Property(post => post.Title).HasColumnName("Title").IsRequired();
        blogPosts.Property(post => post.Description).HasColumnName("Description").HasMaxLength(200).IsRequired();
        blogPosts.Property(post => post.Html).HasColumnName("Html").IsRequired();
        blogPosts.Property(post => post.IsDraft).HasColumnName("IsDraft").IsRequired();
        blogPosts.Property(post => post.PublishedAt).HasColumnName("PublishedAt").IsRequired();
        blogPosts.Property(post => post.UpdatedAt).HasColumnName("UpdatedAt").IsRequired();
    }
}

internal sealed class BlogPostEntity
{
    public long Id { get; set; }
    public string SourcePath { get; set; } = "";
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Html { get; set; } = "";
    public bool IsDraft { get; set; }
    public DateTime PublishedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
