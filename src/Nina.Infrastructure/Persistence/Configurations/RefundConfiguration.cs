using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nina.Domain.Payments;
using Nina.Domain.Users;

namespace Nina.Infrastructure.Persistence.Configurations;

public sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("refunds", table =>
        {
            table.HasCheckConstraint("CK_refunds_amount_positive", "amount > 0");
        });

        builder.HasKey(refund => refund.Id)
            .HasName("pk_refunds");

        builder.Property(refund => refund.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(refund => refund.PaymentId)
            .HasColumnName("payment_id")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(refund => refund.Amount)
            .HasColumnName("amount")
            .HasColumnType("numeric(18,2)")
            .IsRequired();

        builder.Property(refund => refund.RefundedAt)
            .HasColumnName("refunded_at")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(refund => refund.Reason)
            .HasColumnName("reason")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(refund => refund.CreatedBy)
            .HasColumnName("created_by")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(refund => refund.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_refunds_created_by");

        builder.HasIndex(refund => refund.PaymentId)
            .HasDatabaseName("IX_refunds_payment_id");

        builder.HasIndex(refund => refund.RefundedAt)
            .HasDatabaseName("IX_refunds_refunded_at");

        builder.HasIndex(refund => refund.CreatedBy)
            .HasDatabaseName("IX_refunds_created_by");
    }
}
