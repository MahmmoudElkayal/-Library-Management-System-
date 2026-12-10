using LibraryManagementSystem.Interfaces;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Repositories
{
    public class Repository<T> : IRepository<T> where T : class
    {
        protected readonly LibraryDbContext context;
        protected readonly DbSet<T> dbSet;

        public Repository(LibraryDbContext ctx)
        {
            context = ctx;
            dbSet = ctx.Set<T>();
        }

        public virtual Task<List<T>> GetAllAsync() =>
            dbSet.AsNoTracking().ToListAsync();

        public virtual async Task<T?> GetByIdAsync(int id) =>
            await dbSet.FindAsync(id);

        public virtual async Task AddAsync(T entity) =>
            await dbSet.AddAsync(entity);

        public virtual void Update(T entity) =>
            dbSet.Update(entity);

        public virtual void Remove(T entity) =>
            dbSet.Remove(entity);

        protected static async Task<PagedResult<TEntity>> ToPagedResultAsync<TEntity>(
            IQueryable<TEntity> query,
            int page,
            int pageSize)
        {
            int safePageSize = pageSize < 1 ? 10 : pageSize;
            int totalCount = await query.CountAsync();
            int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)safePageSize));
            int safePage = Math.Clamp(page, 1, totalPages);

            var items = await query
                .Skip((safePage - 1) * safePageSize)
                .Take(safePageSize)
                .ToListAsync();

            return new PagedResult<TEntity>
            {
                Items = items,
                Page = safePage,
                PageSize = safePageSize,
                TotalCount = totalCount
            };
        }
    }
}
