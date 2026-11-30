using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SkApiDotnetAspnet.Api.Data;

/// <summary>The items table (EF Core). Migrations live in Data/Migrations (the image's <c>migrate</c> command).</summary>
internal sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<ItemRow> Items => Set<ItemRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ItemRow>(item =>
        {
            item.ToTable("items");
            item.HasKey(i => i.Id);
            item.Property(i => i.Id).HasColumnName("id").UseIdentityAlwaysColumn();
            item.Property(i => i.Name).HasColumnName("name").IsRequired();
            item.HasIndex(i => i.Name).IsUnique();
            item.Property(i => i.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        });
    }
}

/// <summary>A row of the items table.</summary>
internal sealed class ItemRow
{
    public long Id { get; set; }

    public required string Name { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Lets <c>dotnet ef migrations add</c> build the context without a running app (it does not connect).</summary>
internal sealed class DesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=127.0.0.1;Database=design").Options);
}
