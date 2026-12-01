using System.Linq.Expressions;

namespace SmartStock.Models.Repositories;

/// <summary>
/// Generic data-access contract shared by every entity in the shop catalogue.
/// Services depend on this abstraction instead of <see cref="Data.ApplicationDbContext"/>
/// directly, so queries stay testable and consistent across the application.
/// </summary>
public interface IRepository<T> where T : class
{
    /// <summary>Composable query root for projections, paging and eager loading.</summary>
    IQueryable<T> Query();

    Task<T?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<T>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<T>> FindAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<T?> FirstOrDefaultAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<bool> AnyAsync(
        Expression<Func<T, bool>> predicate,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(
        Expression<Func<T, bool>>? predicate = null,
        CancellationToken cancellationToken = default);

    /// <summary>Stages a new entity. Call <see cref="SaveChangesAsync"/> to persist.</summary>
    Task AddAsync(T entity, CancellationToken cancellationToken = default);

    /// <summary>Stages an update. Call <see cref="SaveChangesAsync"/> to persist.</summary>
    void Update(T entity);

    /// <summary>Stages a delete. Call <see cref="SaveChangesAsync"/> to persist.</summary>
    void Remove(T entity);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
