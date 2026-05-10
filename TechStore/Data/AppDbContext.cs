using Microsoft.EntityFrameworkCore;
using TechStore.Models;

namespace TechStore.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        // ── DbSets ────────────────────────────────────────────────────────────
        public DbSet<Category>               Categories               { get; set; }
        public DbSet<Product>                Products                 { get; set; }
        public DbSet<TechStore.Models.Attribute> Attributes           { get; set; }
        public DbSet<ProductAttributeValue>  ProductAttributeValues   { get; set; }
        public DbSet<CompatibilityRule>      CompatibilityRules       { get; set; }
        public DbSet<Customer>               Customers                { get; set; }
        public DbSet<Order>                  Orders                   { get; set; }
        public DbSet<OrderItem>              OrderItems               { get; set; }
        public DbSet<StockMovement>          StockMovements           { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ── Category: self-referencing ────────────────────────────────────
            modelBuilder.Entity<Category>(e =>
            {
                e.HasKey(c => c.CategoryId);

                e.HasOne(c => c.ParentCategory)
                 .WithMany(c => c.SubCategories)
                 .HasForeignKey(c => c.ParentCategoryId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // ── Product ───────────────────────────────────────────────────────
            modelBuilder.Entity<Product>(e =>
            {
                e.HasKey(p => p.ProductId);

                e.Property(p => p.SKU).HasMaxLength(50);
                e.HasIndex(p => p.SKU).IsUnique();

                e.Property(p => p.CostPrice).HasColumnType("decimal(18,2)");
                e.Property(p => p.SalePrice).HasColumnType("decimal(18,2)");

                e.HasOne(p => p.Category)
                 .WithMany(c => c.Products)
                 .HasForeignKey(p => p.CategoryId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // ── Attribute ─────────────────────────────────────────────────────
            // EF Core'un Attribute sınıfıyla çakışmaması için tablo adını açıkça belirt
            modelBuilder.Entity<TechStore.Models.Attribute>(e =>
            {
                e.ToTable("Attributes");
                e.HasKey(a => a.AttributeId);

                e.HasOne(a => a.Category)
                 .WithMany(c => c.Attributes)
                 .HasForeignKey(a => a.CategoryId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // ── ProductAttributeValue ─────────────────────────────────────────
            modelBuilder.Entity<ProductAttributeValue>(e =>
            {
                e.HasKey(v => v.ValueId);

                e.HasOne(v => v.Product)
                 .WithMany(p => p.AttributeValues)
                 .HasForeignKey(v => v.ProductId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(v => v.Attribute)
                 .WithMany(a => a.ProductAttributeValues)
                 .HasForeignKey(v => v.AttributeId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // ── CompatibilityRule ─────────────────────────────────────────────
            modelBuilder.Entity<CompatibilityRule>(e =>
            {
                e.HasKey(r => r.RuleId);

                e.HasOne(r => r.SourceCategory)
                 .WithMany()
                 .HasForeignKey(r => r.SourceCategoryId)
                 .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(r => r.TargetCategory)
                 .WithMany()
                 .HasForeignKey(r => r.TargetCategoryId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // ── Customer ──────────────────────────────────────────────────────
            modelBuilder.Entity<Customer>(e =>
            {
                e.HasKey(c => c.CustomerId);
            });

            // ── Order ─────────────────────────────────────────────────────────
            modelBuilder.Entity<Order>(e =>
            {
                e.HasKey(o => o.OrderId);

                e.Property(o => o.TotalPrice).HasColumnType("decimal(18,2)");

                e.HasOne(o => o.Customer)
                 .WithMany(c => c.Orders)
                 .HasForeignKey(o => o.CustomerId)
                 .OnDelete(DeleteBehavior.SetNull);
            });

            // ── OrderItem ─────────────────────────────────────────────────────
            modelBuilder.Entity<OrderItem>(e =>
            {
                e.HasKey(oi => oi.OrderItemId);

                e.Property(oi => oi.UnitPrice).HasColumnType("decimal(18,2)");

                e.HasOne(oi => oi.Order)
                 .WithMany(o => o.OrderItems)
                 .HasForeignKey(oi => oi.OrderId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(oi => oi.Product)
                 .WithMany(p => p.OrderItems)
                 .HasForeignKey(oi => oi.ProductId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // ── StockMovement ─────────────────────────────────────────────────
            modelBuilder.Entity<StockMovement>(e =>
            {
                e.HasKey(m => m.MovementId);

                e.HasOne(m => m.Product)
                 .WithMany(p => p.StockMovements)
                 .HasForeignKey(m => m.ProductId)
                 .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}
