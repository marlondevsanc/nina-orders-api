using Nina.Application.Common.Paging;
using Nina.Domain.Orders;
using Nina.Domain.Payments;

namespace Nina.Application.Abstractions;

/// <summary>
/// Puerto de lectura de informes (§10.1). Cada informe filtra con SU criterio temporal:
/// pedidos por <c>registered_at</c>, pagos por <c>paid_at</c> y devoluciones por
/// <c>refunded_at</c>, en rangos semiabiertos <c>[from, to)</c> ya convertidos a UTC (§12.1).
/// </summary>
public interface IReportQueries
{
    Task<PagedResult<OrderReportRow>> GetOrdersAsync(OrderReportFilter filter, CancellationToken cancellationToken = default);

    Task<PagedResult<PaymentReportRow>> GetPaymentsAsync(PaymentReportFilter filter, CancellationToken cancellationToken = default);

    Task<PagedResult<RefundReportRow>> GetRefundsAsync(RefundReportFilter filter, CancellationToken cancellationToken = default);
}

public sealed record OrderReportRow(
    Guid OrderId,
    string OrderNumber,
    string ClientName,
    DateTimeOffset RegisteredAt,
    OrderStatus Status,
    PaymentStatus PaymentStatus,
    decimal Total);

public sealed record PaymentReportRow(
    Guid PaymentId,
    string OrderNumber,
    DateTimeOffset PaidAt,
    PaymentMethod Method,
    decimal Amount,
    bool IsVoided,
    DateTimeOffset? VoidedAt,
    string? VoidReason,
    string? Reference);

public sealed record RefundReportRow(
    Guid RefundId,
    Guid PaymentId,
    string OrderNumber,
    DateTimeOffset RefundedAt,
    decimal Amount,
    string Reason);

public sealed record OrderReportFilter(
    DateTimeOffset From,
    DateTimeOffset To,
    OrderStatus? Status,
    PaymentStatus? PaymentStatus,
    Guid? ClientId,
    string? Search,
    string? Sort,
    bool Descending,
    int Page,
    int PageSize);

public sealed record PaymentReportFilter(
    DateTimeOffset From,
    DateTimeOffset To,
    PaymentMethod? Method,
    Guid? OrderId,
    string? Sort,
    bool Descending,
    int Page,
    int PageSize);

public sealed record RefundReportFilter(
    DateTimeOffset From,
    DateTimeOffset To,
    Guid? PaymentId,
    Guid? OrderId,
    string? Sort,
    bool Descending,
    int Page,
    int PageSize);
