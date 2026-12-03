using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SmartStock.Models;

namespace SmartStock.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        public DbSet<Category> Categories => Set<Category>();
        public DbSet<Supplier> Suppliers => Set<Supplier>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<Sale> Sales => Set<Sale>();
        public DbSet<SaleItem> SaleItems => Set<SaleItem>();
        public DbSet<Purchase> Purchases => Set<Purchase>();
        public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<Category>(e =>
            {
                e.HasIndex(c => c.Name).IsUnique();
            });

            builder.Entity<Supplier>(e =>
            {
                e.HasIndex(s => s.Name).IsUnique();
            });

            builder.Entity<Product>(e =>
            {
                e.HasIndex(p => p.Sku).IsUnique();
                e.HasOne(p => p.Category)
                    .WithMany(c => c.Products)
                    .HasForeignKey(p => p.CategoryId)
                    .OnDelete(DeleteBehavior.Restrict);
                e.HasOne(p => p.Supplier)
                    .WithMany(s => s.Products)
                    .HasForeignKey(p => p.SupplierId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            builder.Entity<Sale>(e =>
            {
                e.HasIndex(s => s.InvoiceNumber).IsUnique();

                // Derived display values are never persisted.
                e.Ignore(s => s.ChangeDue);
            });

            builder.Entity<SaleItem>(e =>
            {
                e.HasOne(i => i.Sale)
                    .WithMany(s => s.Items)
                    .HasForeignKey(i => i.SaleId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(i => i.Product)
                    .WithMany()
                    .HasForeignKey(i => i.ProductId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Line values are computed from quantity, price and cost.
                e.Ignore(i => i.LineTotal);
                e.Ignore(i => i.LineCost);
                e.Ignore(i => i.LineProfit);
            });

            builder.Entity<Purchase>(e =>
            {
                e.HasIndex(p => p.PurchaseNumber).IsUnique();
                e.HasOne(p => p.Supplier)
                    .WithMany()
                    .HasForeignKey(p => p.SupplierId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            builder.Entity<PurchaseItem>(e =>
            {
                e.HasOne(i => i.Purchase)
                    .WithMany(p => p.Items)
                    .HasForeignKey(i => i.PurchaseId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(i => i.Product)
                    .WithMany()
                    .HasForeignKey(i => i.ProductId)
                    .OnDelete(DeleteBehavior.Restrict);

                e.Ignore(i => i.LineTotal);
            });
        }
    }
}
