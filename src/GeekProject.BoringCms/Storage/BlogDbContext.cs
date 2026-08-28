using Microsoft.EntityFrameworkCore;

namespace GeekProject.BoringCms.Storage;

internal sealed class BlogDbContext(DbContextOptions<BlogDbContext> options) : DbContext(options)
{
    public DbSet<BlogPostEntity> BlogPosts => Set<BlogPostEntity>();
    public DbSet<BlogTagEntity> BlogTags => Set<BlogTagEntity>();
    public DbSet<BlogPostTagEntity> BlogPostTags => Set<BlogPostTagEntity>();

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

        var blogTags = modelBuilder.Entity<BlogTagEntity>();
        blogTags.ToTable("BlogTags");
        blogTags.HasKey(tag => tag.Id);
        blogTags.Property(tag => tag.Id).HasColumnName("Id");
        blogTags.Property(tag => tag.Name).HasColumnName("Name").IsRequired();
        blogTags.HasIndex(tag => tag.Name).IsUnique();
        blogTags.Property(tag => tag.DisplayName).HasColumnName("DisplayName").IsRequired();

        var blogPostTags = modelBuilder.Entity<BlogPostTagEntity>();
        blogPostTags.ToTable("BlogPostTags");
        blogPostTags.HasKey(link => new { link.BlogPostId, link.BlogTagId });
        blogPostTags.Property(link => link.Position).HasColumnName("Position").IsRequired();
        blogPostTags.HasOne(link => link.BlogPost)
            .WithMany(post => post.TagLinks)
            .HasForeignKey(link => link.BlogPostId)
            .OnDelete(DeleteBehavior.Cascade);
        blogPostTags.HasOne(link => link.BlogTag)
            .WithMany(tag => tag.PostLinks)
            .HasForeignKey(link => link.BlogTagId)
            .OnDelete(DeleteBehavior.Cascade);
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
    public ICollection<BlogPostTagEntity> TagLinks { get; } = new List<BlogPostTagEntity>();
}

internal sealed class BlogTagEntity
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public ICollection<BlogPostTagEntity> PostLinks { get; } = new List<BlogPostTagEntity>();
}

internal sealed class BlogPostTagEntity
{
    public long BlogPostId { get; set; }
    public long BlogTagId { get; set; }
    public int Position { get; set; }
    public BlogPostEntity BlogPost { get; set; } = null!;
    public BlogTagEntity BlogTag { get; set; } = null!;
}
