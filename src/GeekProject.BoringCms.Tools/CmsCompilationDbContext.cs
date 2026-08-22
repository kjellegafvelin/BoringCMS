using Microsoft.EntityFrameworkCore;

namespace GeekProject.BoringCms.Tools;

public sealed class CmsCompilationDbContext(DbContextOptions<CmsCompilationDbContext> options) : DbContext(options)
{
    public DbSet<CompilationMetadata> Metadata => Set<CompilationMetadata>();
    public DbSet<CompiledBlogPost> BlogPosts => Set<CompiledBlogPost>();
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
