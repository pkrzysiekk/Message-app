using Message_Backend.Application.Interfaces.Repository;
using Message_Backend.Domain.Interfaces;
using Message_Backend.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Message_Backend.Infrastructure.Repository;

public class Repository<T, TKey> : IRepository<T, TKey> where T : class, IEntity<TKey>
{
    protected readonly MessageContext _context;
    protected readonly DbSet<T> _dbSet;

    public Repository(MessageContext context)
    {
        _context = context;
        _dbSet = _context.Set<T>();
    }

    public IQueryable<T> GetAll(Func<IQueryable<T>, IQueryable<T>>? include = null) =>
        include is null ? _dbSet : include(_dbSet);

    public async Task<T?> GetById(TKey id) => await _dbSet.FindAsync(id);

    public async Task Add(T item) => await _dbSet.AddAsync(item);

    public void Remove(T item) => _dbSet.Remove(item);

    public Task SaveChanges() => _context.SaveChangesAsync();
}
