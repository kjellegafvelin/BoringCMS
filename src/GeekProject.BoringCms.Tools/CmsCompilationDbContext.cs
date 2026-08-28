using Microsoft.EntityFrameworkCore;

namespace GeekProject.BoringCms.Tools;

public sealed class CmsCompilationDbContext(DbContextOptions<CmsCompilationDbContext> options) : DbContext(options)
{
    public DbSet<CompilationMetadata> Metadata => Set<CompilationMetadata>();
    public DbSet<CompiledBlogPost> BlogPosts => Set<CompiledBlogPost>();
    public DbSet<CompiledBlogTag> BlogTags => Set<CompiledBlogTag>();
    public DbSet<CompiledBlogPostTag> BlogPostTags => Set<CompiledBlogPostTag>();
    public DbSet<CompiledDocsNode> DocsNodes => Set<CompiledDocsNode>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CompilationMetadata>(entity =>
        {
            entity.ToTable("Meta");
            entity.HasKey(metadata => metadata.SchemaVersion);
            entity.Property(metadata => metadata.SchemaVersion).HasColumnName("SchemaVersion");
            entity.Property(metadata => metadata.CompiledAt).HasColumnName("CompiledAt").IsRequired();
        });

        modelBuilder.Entity<CompiledBlogPost>(entity =>
        {
            entity.ToTable("BlogPosts");
            entity.HasKey(post => post.Id);
            entity.Property(post => post.Id).ValueGeneratedOnAdd();
            entity.Property(post => post.SourcePath).IsRequired();
            entity.Property(post => post.Slug).IsRequired();
            entity.HasIndex(post => post.Slug).IsUnique();
            entity.Property(post => post.Title).IsRequired();
            entity.Property(post => post.Description).HasMaxLength(200).IsRequired();
            entity.Property(post => post.Html).IsRequired();
            entity.Property(post => post.IsDraft).IsRequired();
            entity.Property(post => post.PublishedAt).IsRequired();
            entity.Property(post => post.UpdatedAt).IsRequired();
        });

        modelBuilder.Entity<CompiledBlogTag>(entity =>
        {
            entity.ToTable("BlogTags");
            entity.HasKey(tag => tag.Id);
            entity.Property(tag => tag.Id).ValueGeneratedOnAdd();
            entity.Property(tag => tag.Name).IsRequired();
            entity.HasIndex(tag => tag.Name).IsUnique();
            entity.Property(tag => tag.DisplayName).IsRequired();
        });

        modelBuilder.Entity<CompiledBlogPostTag>(entity =>
        {
            entity.ToTable("BlogPostTags");
            entity.HasKey(link => new { link.BlogPostId, link.BlogTagId });
            entity.Property(link => link.Position).IsRequired();
            entity.HasOne(link => link.BlogPost)
                .WithMany(post => post.TagLinks)
                .HasForeignKey(link => link.BlogPostId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(link => link.BlogTag)
                .WithMany(tag => tag.PostLinks)
                .HasForeignKey(link => link.BlogTagId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CompiledDocsNode>(entity =>
        {
            entity.ToTable("DocsNodes");
            entity.HasKey(node => node.Id);
            entity.Property(node => node.Id).ValueGeneratedOnAdd();
            entity.Property(node => node.SourcePath).IsRequired();
            entity.Property(node => node.Slug).IsRequired();
            entity.Property(node => node.RelativePath).IsRequired();
            entity.HasIndex(node => node.RelativePath).IsUnique();
            entity.Property(node => node.Title).IsRequired();
            entity.Property(node => node.Description).HasMaxLength(200).IsRequired();
            entity.Property(node => node.Html).IsRequired();
            entity.Property(node => node.IsDraft).IsRequired();
            entity.Property(node => node.UpdatedAt).IsRequired();
            entity.HasOne(node => node.Parent)
                .WithMany(node => node.Children)
                .HasForeignKey(node => node.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public sealed class CompilationMetadata
{
    public int SchemaVersion { get; set; }
    public DateTime CompiledAt { get; set; }
}

public sealed class CompiledBlogPost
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
    public ICollection<CompiledBlogPostTag> TagLinks { get; } = new List<CompiledBlogPostTag>();
}

public sealed class CompiledBlogTag
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public ICollection<CompiledBlogPostTag> PostLinks { get; } = new List<CompiledBlogPostTag>();
}

public sealed class CompiledBlogPostTag
{
    public long BlogPostId { get; set; }
    public long BlogTagId { get; set; }
    public int Position { get; set; }
    public CompiledBlogPost BlogPost { get; set; } = null!;
    public CompiledBlogTag BlogTag { get; set; } = null!;
}

public sealed class CompiledDocsNode
{
    public long Id { get; set; }
    public string SourcePath { get; set; } = "";
    public long? ParentId { get; set; }
    public string Slug { get; set; } = "";
    public string RelativePath { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Html { get; set; } = "";
    public bool IsDraft { get; set; }
    public int? SortOrder { get; set; }
    public DateTime UpdatedAt { get; set; }
    public CompiledDocsNode? Parent { get; set; }
    public ICollection<CompiledDocsNode> Children { get; } = new List<CompiledDocsNode>();
}
