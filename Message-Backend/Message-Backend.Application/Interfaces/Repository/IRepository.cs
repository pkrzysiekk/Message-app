using Message_Backend.Domain.Interfaces;

namespace Message_Backend.Application.Interfaces.Repository;

/// <summary>
/// Thin wrapper over a DbSet. Changes are tracked: load an entity, modify it and call
/// <see cref="SaveChanges"/> (there is deliberately no "update from DTO" method).
/// </summary>
public interface IRepository<T, TKey> where T : IEntity<TKey>
{
    IQueryable<T> GetAll(Func<IQueryable<T>, IQueryable<T>>? include = null);
    Task<T?> GetById(TKey id);
    Task Add(T item);
    void Remove(T item);
    Task SaveChanges();
}
