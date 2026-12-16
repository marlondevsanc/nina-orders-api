using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nina.Domain.Clients;
using Nina.Domain.Orders;
using Nina.Domain.Users;

namespace Nina.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders", table =>
        {
            table.HasCheckConstraint("CK_orders_order_number_format", "order_number ~ '^ORD-[0-9]{4}-[0-9]{6}$'");
            table.HasCheckConstraint("CK_orders_total_non_negative", "total >= 0");
            table.HasCheckConstraint(
                "CK_orders_status",
                "status IN ('Pendiente','Confirmado','EnPreparacion','EnReparto','Entregado','Cancelado')");
            table.HasCheckConstraint(
                "CK_orders_payment_status",
                "payment_status IN ('SinPago','Parcial','Pagado','Excedente')");
        });

        builder.HasKey(order => order.Id)
            .HasName("pk_orders");

        builder.Property(order => order.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(order => order.OrderNumber)
            .HasColumnName("order_number")
            .HasMaxLength(15)
            .IsRequired();

        builder.Property(order => order.ClientId)
            .HasColumnName("client_id")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(order => order.ClientNameSnapshot)
            .HasColumnName("client_name_snapshot")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(order => order.ClientPhoneSnapshot)
            .HasColumnName("client_phone_snapshot")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(order => order.DeliveryAddressSnapshot)
            .HasColumnName("delivery_address_snapshot")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(order => order.RegisteredAt)
            .HasColumnName("registered_at")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(order => order.ScheduledDeliveryAt)
            .HasColumnName("scheduled_delivery_at")
            .HasColumnType("timestamptz");

        builder.Property(order => order.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasColumnType("text")
            .IsRequired();

        builder.Property(order => order.PaymentStatus)
            .HasColumnName("payment_status")
            .HasConversion<string>()
            .HasColumnType("text")
            .IsRequired();

        builder.Property(order => order.Total)
            .HasColumnName("total")
            .HasColumnType("numeric(18,2)")
            .IsRequired();

        builder.Property(order => order.CreatedBy)
            .HasColumnName("created_by")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired();

        builder.Property(order => order.RowVersion)
            .HasColumnName("row_version")
            .HasColumnType("integer")
            .HasDefaultValue(0)
            .ValueGeneratedNever()
            .IsConcurrencyToken()
            .IsRequired();

        builder.HasOne<Client>()
            .WithMany()
            .HasForeignKey(order => order.ClientId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_orders_client");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(order => order.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_orders_created_by");

        builder.HasMany(order => order.Lines)
            .WithOne()
            .HasForeignKey(line => line.OrderId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_order_lines_order");

        builder.Navigation(order => order.Lines)
            .HasField("_lines")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(order => order.StatusHistory)
            .WithOne()
            .HasForeignKey(entry => entry.OrderId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_order_status_history_order");

        builder.Navigation(order => order.StatusHistory)
            .HasField("_statusHistory")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(order => order.OrderNumber)
            .IsUnique()
            .HasDatabaseName("UX_orders_order_number");

        builder.HasIndex(order => order.RegisteredAt)
            .IsDescending()
            .HasDatabaseName("IX_orders_registered_at");

        builder.HasIndex(order => order.ScheduledDeliveryAt)
            .HasDatabaseName("IX_orders_scheduled_delivery_at");

        builder.HasIndex(order => order.ClientId)
            .HasDatabaseName("IX_orders_client_id");

        builder.HasIndex(order => order.CreatedBy)
            .HasDatabaseName("IX_orders_created_by");

        builder.HasIndex(order => order.Status)
            .HasDatabaseName("IX_orders_status");

        builder.HasIndex(order => order.PaymentStatus)
            .HasDatabaseName("IX_orders_payment_status");
    }
}
