using Microsoft.EntityFrameworkCore;

public class UrlDb : DbContext
{
    public UrlDb(DbContextOptions<UrlDb> options)
        : base (options) { }

    public DbSet<Url> Urls => Set<Url>();
    public DbSet<ClickEvent> ClickEvents => Set<ClickEvent>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Url>().HasIndex(u => u.Code).IsUnique();
        b.Entity<Url>().HasIndex(u => u.Address).IsUnique();
    }
}