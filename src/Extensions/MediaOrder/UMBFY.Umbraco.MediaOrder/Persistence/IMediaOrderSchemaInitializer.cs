namespace UMBFY.Umbraco.MediaOrder.Persistence;

public interface IMediaOrderSchemaInitializer
{
    Task EnsureAsync(CancellationToken cancellationToken = default);
}
