namespace Nina.Application.Abstractions;

/// <summary>
/// Límite transaccional de los casos de uso (FASE 1 §8.2). Un caso de uso muta sus
/// agregados en memoria y realiza UNA sola llamada a <see cref="SaveChangesAsync"/>,
/// que Infrastructure implementa como una única transacción (con la comprobación de
/// <c>RowVersion</c> mediante <c>EnsureOrderVersionBump</c>, FASE de Infrastructure).
/// </summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
