using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Nina.Domain.Clients;
using Nina.Domain.Common;
using Nina.Domain.Orders;
using Nina.Domain.Payments;
using Nina.Domain.Products;
using Nina.Domain.Users;
using Nina.Infrastructure.Persistence;
using Nina.Infrastructure.Persistence.Converters;
using Shouldly;

namespace Nina.InfrastructureTests.Persistence;

public class NinaDbContextModelTests
{
    private sealed record ExpectedColumn(
        Type Entity,
        string Property,
        string Column,
        string StoreType,
        bool Required,
        int? MaxLength = null);

    private sealed record ExpectedForeignKey(
        string Name,
        Type Dependent,
        Type Principal,
        string Property,
        bool Required);

    private sealed record ExpectedIndex(
        Type Entity,
        string Name,
        string[] Properties,
        bool Unique = false,
        bool Descending = false);

    private static readonly ExpectedColumn[] Columns =
    [
        new(typeof(Client), nameof(Client.Id), "id", "uuid", true),
        new(typeof(Client), nameof(Client.Name), "name", "text", true),
        new(typeof(Client), nameof(Client.Phone), "phone", "text", true),
        new(typeof(Client), nameof(Client.Address), "address", "text", false),
        new(typeof(Client), nameof(Client.Notes), "notes", "text", false),
        new(typeof(Client), nameof(Client.IsActive), "is_active", "boolean", true),

        new(typeof(Product), nameof(Product.Id), "id", "uuid", true),
        new(typeof(Product), nameof(Product.Name), "name", "text", true),
        new(typeof(Product), nameof(Product.Description), "description", "text", false),
        new(typeof(Product), nameof(Product.UnitPrice), "unit_price", "numeric(18,2)", true),
        new(typeof(Product), nameof(Product.IsActive), "is_active", "boolean", true),

        new(typeof(Order), nameof(Order.Id), "id", "uuid", true),
        new(typeof(Order), nameof(Order.OrderNumber), "order_number", "character varying(15)", true, 15),
        new(typeof(Order), nameof(Order.ClientId), "client_id", "uuid", true),
        new(typeof(Order), nameof(Order.ClientNameSnapshot), "client_name_snapshot", "text", true),
        new(typeof(Order), nameof(Order.ClientPhoneSnapshot), "client_phone_snapshot", "text", true),
        new(typeof(Order), nameof(Order.DeliveryAddressSnapshot), "delivery_address_snapshot", "text", true),
        new(typeof(Order), nameof(Order.RegisteredAt), "registered_at", "timestamptz", true),
        new(typeof(Order), nameof(Order.ScheduledDeliveryAt), "scheduled_delivery_at", "timestamptz", false),
        new(typeof(Order), nameof(Order.Status), "status", "text", true),
        new(typeof(Order), nameof(Order.PaymentStatus), "payment_status", "text", true),
        new(typeof(Order), nameof(Order.Total), "total", "numeric(18,2)", true),
        new(typeof(Order), nameof(Order.CreatedBy), "created_by", "uuid", true),
        new(typeof(Order), nameof(Order.RowVersion), "row_version", "integer", true),

        new(typeof(OrderLine), nameof(OrderLine.Id), "id", "uuid", true),
        new(typeof(OrderLine), nameof(OrderLine.OrderId), "order_id", "uuid", true),
        new(typeof(OrderLine), nameof(OrderLine.ProductId), "product_id", "uuid", false),
        new(typeof(OrderLine), nameof(OrderLine.ProductName), "product_name", "text", true),
        new(typeof(OrderLine), nameof(OrderLine.UnitPrice), "unit_price", "numeric(18,2)", true),
        new(typeof(OrderLine), nameof(OrderLine.Quantity), "quantity", "integer", true),
        new(typeof(OrderLine), nameof(OrderLine.Subtotal), "subtotal", "numeric(18,2)", true),

        new(typeof(OrderStatusHistoryEntry), nameof(OrderStatusHistoryEntry.Id), "id", "uuid", true),
        new(typeof(OrderStatusHistoryEntry), nameof(OrderStatusHistoryEntry.OrderId), "order_id", "uuid", true),
        new(typeof(OrderStatusHistoryEntry), nameof(OrderStatusHistoryEntry.FromStatus), "from_status", "text", true),
        new(typeof(OrderStatusHistoryEntry), nameof(OrderStatusHistoryEntry.ToStatus), "to_status", "text", true),
        new(typeof(OrderStatusHistoryEntry), nameof(OrderStatusHistoryEntry.ChangedAt), "changed_at", "timestamptz", true),
        new(typeof(OrderStatusHistoryEntry), nameof(OrderStatusHistoryEntry.ChangedBy), "changed_by", "uuid", true),
        new(typeof(OrderStatusHistoryEntry), nameof(OrderStatusHistoryEntry.Reason), "reason", "text", false),

        new(typeof(Payment), nameof(Payment.Id), "id", "uuid", true),
        new(typeof(Payment), nameof(Payment.OrderId), "order_id", "uuid", true),
        new(typeof(Payment), nameof(Payment.Amount), "amount", "numeric(18,2)", true),
        new(typeof(Payment), nameof(Payment.Method), "payment_method", "text", true),
        new(typeof(Payment), nameof(Payment.PaidAt), "paid_at", "timestamptz", true),
        new(typeof(Payment), nameof(Payment.IsVoided), "is_voided", "boolean", true),
        new(typeof(Payment), nameof(Payment.Reference), "reference", "text", false),
        new(typeof(Payment), nameof(Payment.VoidReason), "void_reason", "text", false),
        new(typeof(Payment), nameof(Payment.VoidedAt), "voided_at", "timestamptz", false),
        new(typeof(Payment), nameof(Payment.VoidedBy), "voided_by", "uuid", false),
        new(typeof(Payment), nameof(Payment.RefundedTotal), "refunded_total", "numeric(18,2)", true),
        new(typeof(Payment), nameof(Payment.CreatedBy), "created_by", "uuid", true),
        new(typeof(Payment), nameof(Payment.RowVersion), "row_version", "integer", true),

        new(typeof(Refund), nameof(Refund.Id), "id", "uuid", true),
        new(typeof(Refund), nameof(Refund.PaymentId), "payment_id", "uuid", true),
        new(typeof(Refund), nameof(Refund.Amount), "amount", "numeric(18,2)", true),
        new(typeof(Refund), nameof(Refund.RefundedAt), "refunded_at", "timestamptz", true),
        new(typeof(Refund), nameof(Refund.Reason), "reason", "text", true),
        new(typeof(Refund), nameof(Refund.CreatedBy), "created_by", "uuid", true),

        new(typeof(User), nameof(User.Id), "id", "uuid", true),
        new(typeof(User), nameof(User.Name), "name", "text", true),
        new(typeof(User), nameof(User.Username), "username", "text", true),
        new(typeof(User), nameof(User.PasswordHash), "password_hash", "text", true),
        new(typeof(User), nameof(User.Role), "role", "text", true),
        new(typeof(User), nameof(User.IsActive), "is_active", "boolean", true),
    ];

    private static readonly ExpectedForeignKey[] ForeignKeys =
    [
        new("fk_order_lines_order", typeof(OrderLine), typeof(Order), nameof(OrderLine.OrderId), true),
        new("fk_order_lines_product", typeof(OrderLine), typeof(Product), nameof(OrderLine.ProductId), false),
        new("fk_order_status_history_changed_by", typeof(OrderStatusHistoryEntry), typeof(User), nameof(OrderStatusHistoryEntry.ChangedBy), true),
        new("fk_order_status_history_order", typeof(OrderStatusHistoryEntry), typeof(Order), nameof(OrderStatusHistoryEntry.OrderId), true),
        new("fk_orders_client", typeof(Order), typeof(Client), nameof(Order.ClientId), true),
        new("fk_orders_created_by", typeof(Order), typeof(User), nameof(Order.CreatedBy), true),
        new("fk_payments_created_by", typeof(Payment), typeof(User), nameof(Payment.CreatedBy), true),
        new("fk_payments_order", typeof(Payment), typeof(Order), nameof(Payment.OrderId), true),
        new("fk_payments_voided_by", typeof(Payment), typeof(User), nameof(Payment.VoidedBy), false),
        new("fk_refunds_created_by", typeof(Refund), typeof(User), nameof(Refund.CreatedBy), true),
        new("fk_refunds_payment", typeof(Refund), typeof(Payment), nameof(Refund.PaymentId), true),
    ];

    private static readonly ExpectedIndex[] Indexes =
    [
        new(typeof(Client), "IX_clients_name", [nameof(Client.Name)]),
        new(typeof(Client), "IX_clients_phone", [nameof(Client.Phone)]),
        new(typeof(Product), "IX_products_name", [nameof(Product.Name)]),
        new(typeof(Order), "UX_orders_order_number", [nameof(Order.OrderNumber)], Unique: true),
        new(typeof(Order), "IX_orders_registered_at", [nameof(Order.RegisteredAt)], Descending: true),
        new(typeof(Order), "IX_orders_scheduled_delivery_at", [nameof(Order.ScheduledDeliveryAt)]),
        new(typeof(Order), "IX_orders_client_id", [nameof(Order.ClientId)]),
        new(typeof(Order), "IX_orders_created_by", [nameof(Order.CreatedBy)]),
        new(typeof(Order), "IX_orders_status", [nameof(Order.Status)]),
        new(typeof(Order), "IX_orders_payment_status", [nameof(Order.PaymentStatus)]),
        new(typeof(OrderLine), "IX_order_lines_order_id", [nameof(OrderLine.OrderId)]),
        new(typeof(OrderLine), "IX_order_lines_product_id", [nameof(OrderLine.ProductId)]),
        new(typeof(OrderStatusHistoryEntry), "IX_order_status_history_order_id_changed_at", [nameof(OrderStatusHistoryEntry.OrderId), nameof(OrderStatusHistoryEntry.ChangedAt)]),
        new(typeof(OrderStatusHistoryEntry), "IX_order_status_history_changed_by", [nameof(OrderStatusHistoryEntry.ChangedBy)]),
        new(typeof(Payment), "IX_payments_order_id", [nameof(Payment.OrderId)]),
        new(typeof(Payment), "IX_payments_paid_at", [nameof(Payment.PaidAt)]),
        new(typeof(Payment), "IX_payments_payment_method", [nameof(Payment.Method)]),
        new(typeof(Payment), "IX_payments_created_by", [nameof(Payment.CreatedBy)]),
        new(typeof(Payment), "IX_payments_voided_by", [nameof(Payment.VoidedBy)]),
        new(typeof(Refund), "IX_refunds_payment_id", [nameof(Refund.PaymentId)]),
        new(typeof(Refund), "IX_refunds_refunded_at", [nameof(Refund.RefundedAt)]),
        new(typeof(Refund), "IX_refunds_created_by", [nameof(Refund.CreatedBy)]),
        new(typeof(User), "UX_users_username", [nameof(User.Username)], Unique: true),
    ];

    [Fact]
    public void Model_can_be_built_without_opening_a_database_connection_and_exposes_eight_sets()
    {
        using var context = PersistenceTestModel.CreateContext();

        context.Model.GetEntityTypes().Count().ShouldBe(8);
        PersistenceTestModel.DesignTimeModel(context).GetEntityTypes().Count().ShouldBe(8);

        context.Clients.EntityType.ClrType.ShouldBe(typeof(Client));
        context.Products.EntityType.ClrType.ShouldBe(typeof(Product));
        context.Orders.EntityType.ClrType.ShouldBe(typeof(Order));
        context.OrderLines.EntityType.ClrType.ShouldBe(typeof(OrderLine));
        context.OrderStatusHistory.EntityType.ClrType.ShouldBe(typeof(OrderStatusHistoryEntry));
        context.Payments.EntityType.ClrType.ShouldBe(typeof(Payment));
        context.Refunds.EntityType.ClrType.ShouldBe(typeof(Refund));
        context.Users.EntityType.ClrType.ShouldBe(typeof(User));
    }

    [Fact]
    public void Entities_map_to_expected_tables_and_primary_keys()
    {
        using var context = PersistenceTestModel.CreateContext();

        var expectedTables = new Dictionary<Type, (string Table, string KeyName)>
        {
            [typeof(Client)] = ("clients", "pk_clients"),
            [typeof(Product)] = ("products", "pk_products"),
            [typeof(Order)] = ("orders", "pk_orders"),
            [typeof(OrderLine)] = ("order_lines", "pk_order_lines"),
            [typeof(OrderStatusHistoryEntry)] = ("order_status_history", "pk_order_status_history"),
            [typeof(Payment)] = ("payments", "pk_payments"),
            [typeof(Refund)] = ("refunds", "pk_refunds"),
            [typeof(User)] = ("users", "pk_users"),
        };

        expectedTables.Count.ShouldBe(8);

        foreach (var (clrType, expected) in expectedTables)
        {
            var entityType = PersistenceTestModel.DesignTimeModel(context).FindEntityType(clrType);
            entityType.ShouldNotBeNull($"no se encontró {clrType.Name}");
            entityType!.GetTableName().ShouldBe(expected.Table);

            var primaryKey = entityType.FindPrimaryKey();
            primaryKey.ShouldNotBeNull();
            primaryKey!.GetName().ShouldBe(expected.KeyName);
            primaryKey.Properties.Count.ShouldBe(1);

            var keyProperty = primaryKey.Properties.Single();
            keyProperty.Name.ShouldBe("Id");
            keyProperty.GetColumnName().ShouldBe("id");
            keyProperty.GetColumnType().ShouldBe("uuid");
            keyProperty.ValueGenerated.ShouldBe(ValueGenerated.Never);
        }
    }

    [Fact]
    public void Columns_names_types_nullability_and_max_lengths_match_the_persistence_design()
    {
        using var context = PersistenceTestModel.CreateContext();

        foreach (var expected in Columns)
        {
            var entityType = PersistenceTestModel.DesignTimeModel(context).FindEntityType(expected.Entity);
            entityType.ShouldNotBeNull($"no se encontró {expected.Entity.Name}");
            var property = entityType!.FindProperty(expected.Property);
            property.ShouldNotBeNull($"no se encontró {expected.Entity.Name}.{expected.Property}");

            property!.GetColumnName().ShouldBe(expected.Column, $"{expected.Entity.Name}.{expected.Property}");
            property.GetColumnType().ShouldBe(expected.StoreType, $"{expected.Entity.Name}.{expected.Property}");
            property.IsNullable.ShouldBe(!expected.Required, $"{expected.Entity.Name}.{expected.Property}");
            property.GetMaxLength().ShouldBe(expected.MaxLength, $"{expected.Entity.Name}.{expected.Property}");
        }

        foreach (var entityType in PersistenceTestModel.DesignTimeModel(context).GetEntityTypes())
        {
            var expectedPropertyCount = Columns.Count(column => column.Entity == entityType.ClrType);
            entityType.GetProperties().Count().ShouldBe(
                expectedPropertyCount,
                $"número de propiedades mapeadas inesperado en {entityType.ClrType.Name}");
        }
    }

    [Fact]
    public void Guid_columns_are_never_generated_by_the_database()
    {
        using var context = PersistenceTestModel.CreateContext();

        var guidProperties = PersistenceTestModel.DesignTimeModel(context).GetEntityTypes()
            .SelectMany(entityType => entityType.GetProperties())
            .Where(property => property.ClrType == typeof(Guid) || property.ClrType == typeof(Guid?))
            .ToList();

        guidProperties.ShouldNotBeEmpty();

        foreach (var property in guidProperties)
        {
            property.GetColumnType().ShouldBe("uuid", property.Name);
            property.ValueGenerated.ShouldBe(ValueGenerated.Never, property.Name);
        }
    }

    [Fact]
    public void Money_properties_use_the_global_MoneyConverter_and_numeric_18_2()
    {
        using var context = PersistenceTestModel.CreateContext();

        var moneyProperties = new (Type Entity, string Property)[]
        {
            (typeof(Product), nameof(Product.UnitPrice)),
            (typeof(Order), nameof(Order.Total)),
            (typeof(OrderLine), nameof(OrderLine.UnitPrice)),
            (typeof(OrderLine), nameof(OrderLine.Subtotal)),
            (typeof(Payment), nameof(Payment.Amount)),
            (typeof(Payment), nameof(Payment.RefundedTotal)),
            (typeof(Refund), nameof(Refund.Amount)),
        };

        foreach (var (entity, propertyName) in moneyProperties)
        {
            var property = PersistenceTestModel.DesignTimeModel(context).FindEntityType(entity)!.FindProperty(propertyName)!;
            property.ClrType.ShouldBe(typeof(Money));
            property.GetColumnType().ShouldBe("numeric(18,2)");

            var converter = property.GetValueConverter();
            converter.ShouldNotBeNull($"{entity.Name}.{propertyName}");
            converter.ShouldBeOfType<MoneyConverter>();
            converter!.ProviderClrType.ShouldBe(typeof(decimal));
            converter.ModelClrType.ShouldBe(typeof(Money));
        }
    }

    [Fact]
    public void OrderNumber_uses_the_global_converter_and_has_max_length_15()
    {
        using var context = PersistenceTestModel.CreateContext();

        var property = PersistenceTestModel.Property<Order>(context, nameof(Order.OrderNumber));

        property.ClrType.ShouldBe(typeof(OrderNumber));
        property.GetColumnType().ShouldBe("character varying(15)");
        property.GetMaxLength().ShouldBe(15);

        var converter = property.GetValueConverter();
        converter.ShouldNotBeNull();
        converter.ShouldBeOfType<OrderNumberConverter>();
        converter!.ProviderClrType.ShouldBe(typeof(string));
        converter.ModelClrType.ShouldBe(typeof(OrderNumber));
    }

    [Fact]
    public void Enum_properties_are_stored_as_text_with_exact_spanish_names()
    {
        using var context = PersistenceTestModel.CreateContext();

        AssertEnumProperty(
            PersistenceTestModel.Property<Order>(context, nameof(Order.Status)),
            typeof(OrderStatus),
            ["Pendiente", "Confirmado", "EnPreparacion", "EnReparto", "Entregado", "Cancelado"]);

        AssertEnumProperty(
            PersistenceTestModel.Property<Order>(context, nameof(Order.PaymentStatus)),
            typeof(PaymentStatus),
            ["SinPago", "Parcial", "Pagado", "Excedente"]);

        AssertEnumProperty(
            PersistenceTestModel.Property<OrderStatusHistoryEntry>(context, nameof(OrderStatusHistoryEntry.FromStatus)),
            typeof(OrderStatus),
            ["Pendiente", "Confirmado", "EnPreparacion", "EnReparto", "Entregado", "Cancelado"]);

        AssertEnumProperty(
            PersistenceTestModel.Property<OrderStatusHistoryEntry>(context, nameof(OrderStatusHistoryEntry.ToStatus)),
            typeof(OrderStatus),
            ["Pendiente", "Confirmado", "EnPreparacion", "EnReparto", "Entregado", "Cancelado"]);

        AssertEnumProperty(
            PersistenceTestModel.Property<Payment>(context, nameof(Payment.Method)),
            typeof(PaymentMethod),
            ["Efectivo", "Transferencia", "Tarjeta"]);

        AssertEnumProperty(
            PersistenceTestModel.Property<User>(context, nameof(User.Role)),
            typeof(UserRole),
            ["Admin", "Operator"]);
    }

    [Fact]
    public void Timestamp_columns_are_timestamptz_without_custom_conversion()
    {
        using var context = PersistenceTestModel.CreateContext();

        var timestampProperties = new (Type Entity, string Property)[]
        {
            (typeof(Order), nameof(Order.RegisteredAt)),
            (typeof(Order), nameof(Order.ScheduledDeliveryAt)),
            (typeof(OrderStatusHistoryEntry), nameof(OrderStatusHistoryEntry.ChangedAt)),
            (typeof(Payment), nameof(Payment.PaidAt)),
            (typeof(Payment), nameof(Payment.VoidedAt)),
            (typeof(Refund), nameof(Refund.RefundedAt)),
        };

        foreach (var (entity, propertyName) in timestampProperties)
        {
            var property = PersistenceTestModel.DesignTimeModel(context).FindEntityType(entity)!.FindProperty(propertyName)!;
            property.ClrType.ShouldBe(
                propertyName is nameof(Order.ScheduledDeliveryAt) or nameof(Payment.VoidedAt)
                    ? typeof(DateTimeOffset?)
                    : typeof(DateTimeOffset));
            property.GetColumnType().ShouldBe("timestamptz");
            property.GetValueConverter().ShouldBeNull();
        }
    }

    [Fact]
    public void Check_constraints_match_the_audited_persistence_rules()
    {
        using var context = PersistenceTestModel.CreateContext();

        AssertCheckConstraints<Client>(context, new Dictionary<string, string[]>());
        AssertCheckConstraints<Product>(context, new Dictionary<string, string[]>
        {
            ["CK_products_unit_price_non_negative"] = ["unit_price >= 0"],
        });
        AssertCheckConstraints<Order>(context, new Dictionary<string, string[]>
        {
            ["CK_orders_order_number_format"] = ["order_number ~ '^ORD-[0-9]{4}-[0-9]{6}$'"],
            ["CK_orders_total_non_negative"] = ["total >= 0"],
            ["CK_orders_status"] =
            [
                "status IN ('Pendiente','Confirmado','EnPreparacion','EnReparto','Entregado','Cancelado')",
            ],
            ["CK_orders_payment_status"] =
            [
                "payment_status IN ('SinPago','Parcial','Pagado','Excedente')",
            ],
        });
        AssertCheckConstraints<OrderLine>(context, new Dictionary<string, string[]>
        {
            ["CK_order_lines_quantity_positive"] = ["quantity > 0"],
            ["CK_order_lines_unit_price_non_negative"] = ["unit_price >= 0"],
            ["CK_order_lines_subtotal_non_negative"] = ["subtotal >= 0"],
        });
        AssertCheckConstraints<OrderStatusHistoryEntry>(context, new Dictionary<string, string[]>
        {
            ["CK_order_status_history_from_status"] =
            [
                "from_status IN ('Pendiente','Confirmado','EnPreparacion','EnReparto','Entregado','Cancelado')",
            ],
            ["CK_order_status_history_to_status"] =
            [
                "to_status IN ('Pendiente','Confirmado','EnPreparacion','EnReparto','Entregado','Cancelado')",
            ],
        });
        AssertCheckConstraints<Payment>(context, new Dictionary<string, string[]>
        {
            ["CK_payments_amount_positive"] = ["amount > 0"],
            ["CK_payments_method"] = ["payment_method IN ('Efectivo','Transferencia','Tarjeta')"],
            ["CK_payments_refunded_total_non_negative"] = ["refunded_total >= 0"],
            ["CK_payments_refunded_total_not_exceed_amount"] = ["refunded_total <= amount"],
            ["CK_payments_void_without_refunds"] = ["refunded_total = 0 OR NOT is_voided"],
            ["CK_payments_void_traceability"] =
            [
                "is_voided = false AND voided_at IS NULL AND voided_by IS NULL AND void_reason IS NULL",
                "is_voided = true AND voided_at IS NOT NULL AND voided_by IS NOT NULL AND void_reason IS NOT NULL",
            ],
        });
        AssertCheckConstraints<Refund>(context, new Dictionary<string, string[]>
        {
            ["CK_refunds_amount_positive"] = ["amount > 0"],
        });
        AssertCheckConstraints<User>(context, new Dictionary<string, string[]>
        {
            ["CK_users_role"] = ["role IN ('Admin','Operator')"],
        });
    }

    [Fact]
    public void No_check_constraint_blocks_overpayments_above_order_total()
    {
        using var context = PersistenceTestModel.CreateContext();

        var orderChecks = PersistenceTestModel.Entity<Order>(context)
            .GetCheckConstraints()
            .Select(constraint => constraint.Sql)
            .ToList();
        var paymentChecks = PersistenceTestModel.Entity<Payment>(context)
            .GetCheckConstraints()
            .Select(constraint => constraint.Sql)
            .ToList();

        orderChecks.ShouldAllBe(sql =>
            !Regex.IsMatch(sql, @"\bpayments\b", RegexOptions.IgnoreCase) &&
            !Regex.IsMatch(sql, @"\bactive_payments\b", RegexOptions.IgnoreCase));
        paymentChecks.ShouldAllBe(sql =>
            !Regex.IsMatch(sql, @"\btotal\b", RegexOptions.IgnoreCase) &&
            !Regex.IsMatch(sql, @"\bactive_payments\b", RegexOptions.IgnoreCase) &&
            !Regex.IsMatch(sql, @"\bsum\s*\(", RegexOptions.IgnoreCase));
    }

    [Fact]
    public void Foreign_keys_use_expected_scalar_columns_and_Restrict_delete_behavior()
    {
        using var context = PersistenceTestModel.CreateContext();

        var foreignKeys = PersistenceTestModel.DesignTimeModel(context).GetEntityTypes()
            .SelectMany(entityType => entityType.GetForeignKeys())
            .OrderBy(foreignKey => foreignKey.GetConstraintName(), StringComparer.Ordinal)
            .ToList();

        foreignKeys.Count.ShouldBe(ForeignKeys.Length);

        foreach (var expected in ForeignKeys.OrderBy(item => item.Name, StringComparer.Ordinal))
        {
            var foreignKey = foreignKeys.SingleOrDefault(item => item.GetConstraintName() == expected.Name);
            foreignKey.ShouldNotBeNull($"no se encontró la FK {expected.Name}");

            foreignKey!.DeclaringEntityType.ClrType.ShouldBe(expected.Dependent);
            foreignKey.PrincipalEntityType.ClrType.ShouldBe(expected.Principal);
            foreignKey.Properties.Count.ShouldBe(1);
            foreignKey.Properties.Single().Name.ShouldBe(expected.Property);
            foreignKey.Properties.Single().IsNullable.ShouldBe(!expected.Required);
            foreignKey.IsRequired.ShouldBe(expected.Required);
            foreignKey.DeleteBehavior.ShouldBe(DeleteBehavior.Restrict);
            foreignKey.IsOwnership.ShouldBeFalse();
        }
    }

    [Fact]
    public void Indexes_match_expected_names_columns_uniqueness_and_sort_order()
    {
        using var context = PersistenceTestModel.CreateContext();

        foreach (var expected in Indexes)
        {
            var entityType = PersistenceTestModel.DesignTimeModel(context).FindEntityType(expected.Entity);
            entityType.ShouldNotBeNull($"no se encontró {expected.Entity.Name}");
            var index = entityType!.GetIndexes()
                .SingleOrDefault(item => item.GetDatabaseName() == expected.Name);

            index.ShouldNotBeNull($"no se encontró el índice {expected.Name}");
            index!.Properties.Select(property => property.Name).ShouldBe(expected.Properties);
            index.IsUnique.ShouldBe(expected.Unique, expected.Name);
            index.GetFilter().ShouldBeNull(expected.Name);

            if (expected.Descending)
            {
                index.IsDescending.ShouldNotBeNull(expected.Name);
                (index.IsDescending!.Count == 0 || index.IsDescending.All(descending => descending))
                    .ShouldBeTrue(expected.Name);
            }
            else
            {
                index.IsDescending.ShouldBeNull(expected.Name);
            }
        }

        var totalIndexes = PersistenceTestModel.DesignTimeModel(context).GetEntityTypes().Sum(entityType => entityType.GetIndexes().Count());
        totalIndexes.ShouldBe(Indexes.Length);
    }

    [Fact]
    public void RowVersion_is_a_non_generated_concurrency_token_defaulting_to_zero()
    {
        using var context = PersistenceTestModel.CreateContext();

        foreach (var (entity, propertyName) in new[]
        {
            (typeof(Order), nameof(Order.RowVersion)),
            (typeof(Payment), nameof(Payment.RowVersion)),
        })
        {
            var property = PersistenceTestModel.DesignTimeModel(context).FindEntityType(entity)!.FindProperty(propertyName)!;

            property.GetColumnName().ShouldBe("row_version");
            property.GetColumnType().ShouldBe("integer");
            property.IsNullable.ShouldBeFalse();
            property.IsConcurrencyToken.ShouldBeTrue();
            property.ValueGenerated.ShouldBe(ValueGenerated.Never);
            property.GetDefaultValue().ShouldBe(0);
        }
    }

    [Fact]
    public void Collections_use_private_backing_fields_in_field_mode_without_extra_navigations()
    {
        using var context = PersistenceTestModel.CreateContext();

        var orderLines = PersistenceTestModel.Entity<Order>(context).FindNavigation(nameof(Order.Lines));
        orderLines.ShouldNotBeNull();
        orderLines!.IsCollection.ShouldBeTrue();
        orderLines.FieldInfo!.Name.ShouldBe("_lines");
        orderLines.GetPropertyAccessMode().ShouldBe(PropertyAccessMode.Field);

        var statusHistory = PersistenceTestModel.Entity<Order>(context).FindNavigation(nameof(Order.StatusHistory));
        statusHistory.ShouldNotBeNull();
        statusHistory!.IsCollection.ShouldBeTrue();
        statusHistory.FieldInfo!.Name.ShouldBe("_statusHistory");
        statusHistory.GetPropertyAccessMode().ShouldBe(PropertyAccessMode.Field);

        var refunds = PersistenceTestModel.Entity<Payment>(context).FindNavigation(nameof(Payment.Refunds));
        refunds.ShouldNotBeNull();
        refunds!.IsCollection.ShouldBeTrue();
        refunds.FieldInfo!.Name.ShouldBe("_refunds");
        refunds.GetPropertyAccessMode().ShouldBe(PropertyAccessMode.Field);

        var navigations = PersistenceTestModel.DesignTimeModel(context).GetEntityTypes()
            .SelectMany(entityType => entityType.GetNavigations())
            .Select(navigation => navigation.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        navigations.ShouldBe(new[] { "Lines", "Refunds", "StatusHistory" });
    }

    private static void AssertEnumProperty(IProperty property, Type enumType, string[] expectedNames)
    {
        property.ClrType.ShouldBe(enumType);
        property.GetColumnType().ShouldBe("text");
        property.GetProviderClrType().ShouldBe(typeof(string));

        var converter = property.GetValueConverter() ?? property.GetTypeMapping().Converter;
        converter.ShouldNotBeNull(property.Name);
        converter!.ProviderClrType.ShouldBe(typeof(string));
        converter.ModelClrType.ShouldBe(enumType);

        var enumNames = Enum.GetNames(enumType).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        enumNames.ShouldBe(expectedNames.OrderBy(name => name, StringComparer.Ordinal).ToArray());

        foreach (var name in expectedNames)
        {
            var enumValue = Enum.Parse(enumType, name);
            converter.ConvertToProvider(enumValue).ShouldBe(name);
        }
    }

    private static void AssertCheckConstraints<T>(
        NinaDbContext context,
        IReadOnlyDictionary<string, string[]> expectedConstraints)
    {
        var entityType = PersistenceTestModel.Entity<T>(context);
        var actualConstraints = entityType.GetCheckConstraints()
            .ToDictionary(constraint => constraint.Name!, constraint => constraint.Sql);

        actualConstraints.Keys.OrderBy(name => name, StringComparer.Ordinal)
            .ShouldBe(expectedConstraints.Keys.OrderBy(name => name, StringComparer.Ordinal),
                $"restricciones CHECK de {entityType.ClrType.Name}");

        foreach (var (name, fragments) in expectedConstraints)
        {
            foreach (var fragment in fragments)
            {
                actualConstraints[name].ShouldContain(fragment, Case.Sensitive, $"{name} debe contener '{fragment}'");
            }
        }
    }
}
