using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nina.Domain.Orders;
using Nina.Domain.Products;

namespace Nina.Infrastructure.Persistence.Configurations;

public sealed class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> builder)
    {
        builder.ToTable("order_lines", table =>
        {
            table.HasCheckConstraint("CK_order_lines_quantity_positive", "quantity > 0");
            table.HasCheckConstraint("CK_order_lines_unit_price_non_negative", "unit_price >= 0");
            table.HasCheckConstraint("CK_order_lines_subtotal_non_negative", "subtotal >= 0");
        });

        builder.HasKey(line => line.Id)
            .HasName("pk_order_lines");

        builder.Property(line => line.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(line => line.OrderId)
            .HasColumnName("order_id")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(line => line.ProductId)
            .HasColumnName("product_id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(line => line.ProductName)
            .HasColumnName("product_name")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(line => line.UnitPrice)
            .HasColumnName("unit_price")
            .HasColumnType("numeric(18,2)")
            .IsRequired();

        builder.Property(line => line.Quantity)
            .HasColumnName("quantity")
            .HasColumnType("integer")
            .IsRequired();

        builder.Property(line => line.Subtotal)
            .HasColumnName("subtotal")
            .HasColumnType("numeric(18,2)")
            .IsRequired();

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(line => line.ProductId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_order_lines_product");

        builder.HasIndex(line => line.OrderId)
            .HasDatabaseName("IX_order_lines_order_id");

        builder.HasIndex(line => line.ProductId)
            .HasDatabaseName("IX_order_lines_product_id");
    }
}
