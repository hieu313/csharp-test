using Microsoft.EntityFrameworkCore;
using UserManagementAPI.Models;

namespace UserManagementAPI.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users { get; set; }

    // map đúng snake_case columns trong data/user_management/schema.sql
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("Users");
            e.Property(u => u.Id).HasColumnName("id");
            e.Property(u => u.Name).HasColumnName("name").HasMaxLength(255);
            e.Property(u => u.Email).HasColumnName("email").HasMaxLength(255).IsUnicode(false);
            e.Property(u => u.OrderCount).HasColumnName("order_count").HasDefaultValue(0);
            e.HasIndex(u => u.Email).IsUnique();
        });
    }
}
