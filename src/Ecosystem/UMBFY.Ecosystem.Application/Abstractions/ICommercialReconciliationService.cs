namespace UMBFY.Ecosystem.Application.Abstractions;

public interface ICommercialReconciliationService
{
    Task ReconcileAsync(CancellationToken cancellationToken = default);
}
