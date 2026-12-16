using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nina.Domain.Orders;
using Nina.Domain.Users;

namespace Nina.Infrastructure.Persistence.Configurations;

public sealed class OrderStatusHistoryEntryConfiguration : IEntityTypeConfiguration<OrderStatusHistoryEntry>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistoryEntry> builder)
    {
        builder.ToTable("order_status_history", table =>
        {
            table.HasCheckConstraint(
                "CK_order_status_history_from_status",
                "from_status IN ('Pendiente','Confirmado','EnPreparacion','EnReparto','Entregado','Cancelado')");
            table.HasCheckConstraint(
                "CK_order_status_history_to_status",
                "to_status IN ('Pendiente','Confirmado','EnPreparacion','EnReparto','Entregado','Cancelado')");
        });

        builder.HasKey(entry => entry.Id)
            .HasName("pk_order_status_history");

        builder.Property(entry => entry.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(entry => entry.OrderId)
            .HasColumnName("order_id")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(entry => entry.FromStatus)
            .HasColumnName("from_status")
            .HasConversion<string>()
            .HasColumnType("text")
            .IsRequired();

        builder.Property(entry => entry.ToStatus)
            .HasColumnName("to_status")
            .HasConversion<string>()
            .HasColumnType("text")
            .IsRequired();

        builder.Property(entry => entry.ChangedAt)
            .HasColumnName("changed_at")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(entry => entry.ChangedBy)
            .HasColumnName("changed_by")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(entry => entry.Reason)
            .HasColumnName("reason")
            .HasColumnType("text");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(entry => entry.ChangedBy)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_order_status_history_changed_by");

        builder.HasIndex(entry => new { entry.OrderId, entry.ChangedAt })
            .HasDatabaseName("IX_order_status_history_order_id_changed_at");

        builder.HasIndex(entry => entry.ChangedBy)
            .HasDatabaseName("IX_order_status_history_changed_by");
    }
}
