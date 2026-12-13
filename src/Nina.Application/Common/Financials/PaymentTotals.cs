using Nina.Domain.Common;
using Nina.Domain.Payments;

namespace Nina.Application.Common.Financials;

/// <summary>
/// Totales financieros de un pedido calculados por Application en la misma transacción
/// (§5.7): pagos activos y devoluciones a partir del agregado Payment.
/// Un pago anulado no aporta cobro; las devoluciones de un pago anulado no existen (§18.5).
/// </summary>
public static class PaymentTotals
{
    public static (Money ActivePayments, Money Refunds) Compute(IEnumerable<Payment> payments)
    {
        var active = Money.Zero;
        var refunds = Money.Zero;

        foreach (var payment in payments)
        {
            if (payment.IsVoided)
            {
                continue;
            }

            active += payment.Amount;
            refunds += payment.RefundedTotal;
        }

        return (active, refunds);
    }
}
