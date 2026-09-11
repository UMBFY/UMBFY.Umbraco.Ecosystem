namespace UMBFY.Ecosystem.Application.Abstractions;

public interface ICommercialOutboxProcessor
{
    Task ProcessPendingAsync(CancellationToken cancellationToken = default);
}
