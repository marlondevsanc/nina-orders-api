using System.Data;
using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Nina.Application.Abstractions;
using Nina.Application.Common.Abstractions;
using Nina.Application.Common.Paging;
using Nina.Application.Common.Time;
using Nina.Domain.Common;
using Nina.Domain.Orders;

namespace Nina.Infrastructure.Persistence.Repositories;

public sealed class OrderRepository(NinaDbContext context, IDateTime clock) : IOrderRepository
{
    private const long SequenceAdvisoryLockKey = 5_202_301;

    public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Orders
            .Include(order => order.Lines)
            .Include(order => order.StatusHistory)
            .FirstOrDefaultAsync(order => order.Id == id, cancellationToken);

    public async Task<Order?> GetByNumberAsync(
        string orderNumber,
        CancellationToken cancellationToken = default)
    {
        OrderNumber parsed;
        try
        {
            parsed = OrderNumber.Parse(orderNumber);
        }
        catch (DomainValidationException)
        {
            return null;
        }

        return await context.Orders
            .Include(order => order.Lines)
            .Include(order => order.StatusHistory)
            .FirstOrDefaultAsync(order => order.OrderNumber == parsed, cancellationToken);
    }

    public async Task AddAsync(Order order, CancellationToken cancellationToken = default) =>
        await context.Orders.AddAsync(order, cancellationToken);

    public async Task<PagedResult<Order>> ListAsync(
        OrderListFilter filter,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Order> query;

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = LikePattern.Contains(filter.Search);
            query = context.Orders.FromSqlInterpolated($"""
                SELECT * FROM orders
                WHERE order_number ILIKE {pattern}
                   OR client_name_snapshot ILIKE {pattern}
                """);
        }
        else
        {
            query = context.Orders;
        }

        query = query.AsNoTracking();

        if (filter.Status.HasValue)
        {
            query = query.Where(order => order.Status == filter.Status.Value);
        }

        if (filter.PaymentStatus.HasValue)
        {
            query = query.Where(order => order.PaymentStatus == filter.PaymentStatus.Value);
        }

        if (filter.ClientId.HasValue)
        {
            query = query.Where(order => order.ClientId == filter.ClientId.Value);
        }

        if (filter.From.HasValue)
        {
            query = query.Where(order => order.RegisteredAt >= filter.From.Value);
        }

        if (filter.To.HasValue)
        {
            query = query.Where(order => order.RegisteredAt < filter.To.Value);
        }

        var descending = filter.Descending;
        IOrderedQueryable<Order> ordered = filter.Sort?.ToLowerInvariant() switch
        {
            "ordernumber" => descending
                ? query.OrderByDescending(order => order.OrderNumber)
                : query.OrderBy(order => order.OrderNumber),
            "total" => descending
                ? query.OrderByDescending(order => order.Total)
                : query.OrderBy(order => order.Total),
            _ => descending
                ? query.OrderByDescending(order => order.RegisteredAt)
                : query.OrderBy(order => order.RegisteredAt),
        };

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await ordered
            .ThenBy(order => order.Id)
            .Include(order => order.Lines)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<Order>(items, filter.Page, filter.PageSize, totalCount);
    }

    public async Task<long> GetNextOrderNumberSequenceAsync(CancellationToken cancellationToken = default)
    {
        var year = BusinessTimeZone.GetYear(clock.UtcNow);
        if (year is < 1000 or > 9999)
        {
            throw new DomainValidationException(
                "order.number_invalid",
                $"Año inválido para el número de pedido: {year}.");
        }

        var sequenceName = $"orders_order_number_seq_{year.ToString(CultureInfo.InvariantCulture)}";
        var connection = context.Database.GetDbConnection();
        var transaction = context.Database.CurrentTransaction?.GetDbTransaction();
        var shouldClose = connection.State != ConnectionState.Open;

        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            if (!await SequenceExistsAsync(connection, transaction, sequenceName, cancellationToken))
            {
                await EnsureSequenceAsync(connection, transaction, sequenceName, cancellationToken);
            }

            return await NextValueAsync(connection, transaction, sequenceName, cancellationToken);
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }

    private static async Task EnsureSequenceAsync(
        DbConnection connection,
        DbTransaction? transaction,
        string sequenceName,
        CancellationToken cancellationToken)
    {
        await ExecuteNonQueryAsync(
            connection,
            transaction,
            $"SELECT pg_advisory_lock({SequenceAdvisoryLockKey})",
            cancellationToken);

        try
        {
            await ExecuteNonQueryAsync(
                connection,
                transaction,
                $"CREATE SEQUENCE IF NOT EXISTS {sequenceName}",
                cancellationToken);
        }
        finally
        {
            await ExecuteNonQueryAsync(
                connection,
                transaction,
                $"SELECT pg_advisory_unlock({SequenceAdvisoryLockKey})",
                CancellationToken.None);
        }
    }

    private static async Task<bool> SequenceExistsAsync(
        DbConnection connection,
        DbTransaction? transaction,
        string sequenceName,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT to_regclass('{sequenceName}') IS NOT NULL";

        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is true;
    }

    private static async Task<long> NextValueAsync(
        DbConnection connection,
        DbTransaction? transaction,
        string sequenceName,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT nextval('{sequenceName}')";

        var value = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    private static async Task ExecuteNonQueryAsync(
        DbConnection connection,
        DbTransaction? transaction,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
