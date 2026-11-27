using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Data;

namespace OnlineSinavPortali.Repositories;

public class GenericRepository<T> : IRepository<T> where T : class
{
    protected readonly ApplicationDbContext _context;
    protected readonly DbSet<T> _set;

    public GenericRepository(ApplicationDbContext context)
    {
        _context = context;
        _set = context.Set<T>();
    }

    public virtual async Task<T?> GetByIdAsync(int id) => await _set.FindAsync(id);

    public virtual async Task<List<T>> GetAllAsync() => await _set.AsNoTracking().ToListAsync();

    public virtual async Task<List<T>> FindAsync(Expression<Func<T, bool>> predicate) =>
        await _set.AsNoTracking().Where(predicate).ToListAsync();

    public virtual Task<int> CountAsync(Expression<Func<T, bool>>? predicate = null) =>
        predicate == null ? _set.CountAsync() : _set.CountAsync(predicate);

    public virtual async Task AddAsync(T entity) => await _set.AddAsync(entity);

    public virtual void Update(T entity) => _set.Update(entity);

    public virtual void Remove(T entity) => _set.Remove(entity);

    public Task<int> SaveChangesAsync() => _context.SaveChangesAsync();
}
