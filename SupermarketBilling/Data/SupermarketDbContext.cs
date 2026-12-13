using Microsoft.EntityFrameworkCore;
using SupermarketBilling.Models;

namespace SupermarketBilling.Data;

public class SupermarketDbContext : DbContext
{
    public SupermarketDbContext(DbContextOptions<SupermarketDbContext> options)
        : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Bill> Bills => Set<Bill>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var product = modelBuilder.Entity<Product>();

        product.ToTable("Products", "dbo");
        product.HasKey(p => p.ProductID);
        product.Property(p => p.PurchasePrice).HasPrecision(10, 2);
        product.Property(p => p.SellingPrice).HasPrecision(10, 2);
        product.Property(p => p.GSTPercent).HasPrecision(5, 2);
        var bill = modelBuilder.Entity<Bill>();
        bill.ToTable("Bills", "dbo");
        bill.HasKey(b => b.BillID);
        bill.Property(b => b.CreatedAt).HasColumnType("datetime2(0)");
        bill.Property(b => b.Subtotal).HasPrecision(19, 2);
        bill.Property(b => b.GSTAmount).HasPrecision(19, 2);
        bill.Property(b => b.GrandTotal).HasPrecision(19, 2);

        bill.HasMany(b => b.Items)
            .WithOne()
            .HasForeignKey(item => item.BillID);

        var billItem = modelBuilder.Entity<BillItem>();
        billItem.ToTable("BillItems", "dbo");
        billItem.HasKey(item => item.BillItemID);
        billItem.Property(item => item.UnitPrice).HasPrecision(10, 2);
        billItem.Property(item => item.GSTPercent).HasPrecision(5, 2);
        billItem.Property(item => item.GSTAmount).HasPrecision(19, 2);
        billItem.Property(item => item.LineTotal).HasPrecision(19, 2);

        var category = modelBuilder.Entity<Category>();
        category.ToTable("Categories", "dbo");
        category.HasKey(c => c.CategoryID);
    }
}