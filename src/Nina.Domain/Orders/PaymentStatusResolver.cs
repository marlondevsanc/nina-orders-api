using Nina.Domain.Common;

namespace Nina.Domain.Orders;

/// <summary>
/// Servicio de dominio con las fórmulas financieras unificadas (§5.3, §5.5, §18.2–§18.3, §19.3):
/// cobro neto, estado del pago, saldo pendiente y excedente.
/// </summary>
public static class PaymentStatusResolver
{
    /// <summary>cobro_neto = pagos_activos − devoluciones (§5.3).</summary>
    public static Money ComputeCobroNeto(Money activePayments, Money refunds) =>
        activePayments - refunds;

    /// <summary>
    /// Evaluación ordenada Excedente → Pagado → Parcial → SinPago; gana la primera que se cumpla (§19.3).
    /// Con <c>total = 0</c> y <c>cobro_neto = 0</c> el resultado es Pagado (estado de pedidos gratuitos, D-18(a)).
    /// </summary>
    public static PaymentStatus Resolve(Money total, Money activePayments, Money refunds)
    {
        var netCharge = ComputeCobroNeto(activePayments, refunds);

        if (netCharge > total)
        {
            return PaymentStatus.Excedente;
        }

        if (netCharge == total)
        {
            return PaymentStatus.Pagado;
        }

        return netCharge > Money.Zero ? PaymentStatus.Parcial : PaymentStatus.SinPago;
    }

    /// <summary>
    /// Fórmula unificada del saldo (§18.2):
    /// <c>saldo_pendiente = max(0, total − pagos_activos + devoluciones)</c>.
    /// Las devoluciones incrementan el saldo por cobrar.
    /// </summary>
    public static Money ComputeSaldoPendiente(Money total, Money activePayments, Money refunds) =>
        Money.Max(Money.Zero, total - activePayments + refunds);

    /// <summary><c>excedente = max(0, cobro_neto − total)</c> (§18.1; solo existe con D-04(b/c) aprobado).</summary>
    public static Money ComputeExcedente(Money total, Money activePayments, Money refunds)
    {
        var netCharge = ComputeCobroNeto(activePayments, refunds);
        return netCharge > total ? netCharge - total : Money.Zero;
    }
}
