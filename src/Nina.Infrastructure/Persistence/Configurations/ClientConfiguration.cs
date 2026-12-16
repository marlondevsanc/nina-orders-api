using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nina.Domain.Clients;

namespace Nina.Infrastructure.Persistence.Configurations;

public sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
    public void Configure(EntityTypeBuilder<Client> builder)
    {
        builder.ToTable("clients");

        builder.HasKey(client => client.Id)
            .HasName("pk_clients");

        builder.Property(client => client.Id)
            .HasColumnName("id")
            .HasColumnType("uuid")
            .ValueGeneratedNever();

        builder.Property(client => client.Name)
            .HasColumnName("name")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(client => client.Phone)
            .HasColumnName("phone")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(client => client.Address)
            .HasColumnName("address")
            .HasColumnType("text");

        builder.Property(client => client.Notes)
            .HasColumnName("notes")
            .HasColumnType("text");

        builder.Property(client => client.IsActive)
            .HasColumnName("is_active")
            .HasColumnType("boolean")
            .IsRequired();

        builder.HasIndex(client => client.Name)
            .HasDatabaseName("IX_clients_name");

        builder.HasIndex(client => client.Phone)
            .HasDatabaseName("IX_clients_phone");
    }
}
