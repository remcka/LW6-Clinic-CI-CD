using LW4.Models;

namespace LW4.Repositories;

/// <summary>Узагальнений контракт доступу до даних (асинхронний CRUD).</summary>
public interface IRepository<T> where T : class, IEntity
{
    Task<List<T>> GetAllAsync();
    Task<T?> GetByIdAsync(string id);
    Task<T> CreateAsync(T entity);
    Task<bool> UpdateAsync(string id, T entity);
    Task<bool> DeleteAsync(string id);
}
