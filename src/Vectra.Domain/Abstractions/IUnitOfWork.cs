namespace Vectra.Domain.Abstractions;

/// <summary>
/// Coordinates the persistence of changes made across one or more repositories
/// within a single transactional boundary.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Flushes all pending changes to the underlying data store.
    /// </summary>
    /// <returns>The number of state entries written.</returns>
    Task<int> SaveChangesAsync(CancellationToken ct);
}
