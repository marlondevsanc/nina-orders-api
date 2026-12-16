using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Nina.Domain.Users;

namespace Nina.Infrastructure.Persistence.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments", table =>
        {
            table.HasCheckConstraint("CK_payments_amount_positive", "amount > 0");
            table.HasCheckConstraint(
                "CK_payments_method",
                "payment_method IN ('Efectivo','Transferencia','Tarjeta')");
            table.HasCheckConstraint("CK_payments_refunded_total_non_negative", "refunded_total >= 0");
            table.HasCheckConstraint("CK_payments_refunded_total_not_exceed_amount", "refunded_total <= amount");
            table.HasCheckConstraint("CK_payments_void_without_refunds", "refunded_total = 0 OR NOT is_voided");
            table.HasCheckConstraint(
                "CK_payments_void_traceability",
                "(is_voided = false AND voided_at IS NULL AND voided_by IS NULL AND void_reason IS NULL) " +
                "OR (is_voided = true AND voided_at IS NOT NULL AND voided_by IS NOT NULL AND void_reason IS NOT NULL)");
        });

        builder.HasKey(payment => payment.Id)
            .HasName("pk_payments");

        builder.Property(payment => payment.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(payment => payment.OrderId)
            .HasColumnName("order_id")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(payment => payment.Amount)
            .HasColumnName("amount")
            .HasColumnType("numeric(18,2)")
            .IsRequired();

        builder.Property(payment => payment.Method)
            .HasColumnName("payment_method")
            .HasConversion<string>()
            .HasColumnType("text")
            .IsRequired();

        builder.Property(payment => payment.PaidAt)
            .HasColumnName("paid_at")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(payment => payment.IsVoided)
            .HasColumnName("is_voided")
            .HasColumnType("boolean")
            .IsRequired();

        builder.Property(payment => payment.Reference)
            .HasColumnName("reference")
            .HasColumnType("text");

        builder.Property(payment => payment.VoidReason)
            .HasColumnName("void_reason")
            .HasColumnType("text");

        builder.Property(payment => payment.VoidedAt)
            .HasColumnName("voided_at")
            .HasColumnType("timestamptz");

        builder.Property(payment => payment.VoidedBy)
            .HasColumnName("voided_by")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(payment => payment.RefundedTotal)
            .HasColumnName("refunded_total")
            .HasColumnType("numeric(18,2)")
            .IsRequired();

        builder.Property(payment => payment.CreatedBy)
            .HasColumnName("created_by")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(payment => payment.RowVersion)
            .HasColumnName("row_version")
            .HasColumnType("integer")
            .HasDefaultValue(0)
            .ValueGeneratedNever()
            .IsConcurrencyToken()
            .IsRequired();

        builder.HasOne<Order>()
            .WithMany()
            .HasForeignKey(payment => payment.OrderId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_payments_order");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(payment => payment.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_payments_created_by");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(payment => payment.VoidedBy)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_payments_voided_by");

        builder.HasMany(payment => payment.Refunds)
            .WithOne()
            .HasForeignKey(refund => refund.PaymentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_refunds_payment");

        builder.Navigation(payment => payment.Refunds)
            .HasField("_refunds")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(payment => payment.OrderId)
            .HasDatabaseName("IX_payments_order_id");

        builder.HasIndex(payment => payment.PaidAt)
            .HasDatabaseName("IX_payments_paid_at");

        builder.HasIndex(payment => payment.Method)
            .HasDatabaseName("IX_payments_payment_method");

        builder.HasIndex(payment => payment.CreatedBy)
            .HasDatabaseName("IX_payments_created_by");

        builder.HasIndex(payment => payment.VoidedBy)
            .HasDatabaseName("IX_payments_voided_by");
    }
}
