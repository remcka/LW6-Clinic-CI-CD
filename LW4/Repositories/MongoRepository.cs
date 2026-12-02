using LW4.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LW4.Repositories;

/// <summary>Базова реалізація IRepository&lt;T&gt; поверх IMongoCollection&lt;T&gt;.</summary>
public abstract class MongoRepository<T> : IRepository<T> where T : class, IEntity
{
    protected readonly IMongoCollection<T> Collection;

    protected MongoRepository(IMongoDatabase database, string collectionName)
    {
        Collection = database.GetCollection<T>(collectionName);
    }

    public async Task<List<T>> GetAllAsync() =>
        await Collection.Find(FilterDefinition<T>.Empty).ToListAsync();

    /// <summary>Фільтр за _id (ObjectId).</summary>
    protected static FilterDefinition<T> ById(ObjectId id) => Builders<T>.Filter.Eq("_id", id);

    public async Task<T?> GetByIdAsync(string id)
    {
        if (!ObjectId.TryParse(id, out var oid)) return null;
        return await Collection.Find(ById(oid)).FirstOrDefaultAsync();
    }

    public async Task<T> CreateAsync(T entity)
    {
        if (string.IsNullOrEmpty(entity.Id))
            entity.Id = ObjectId.GenerateNewId().ToString();
        await Collection.InsertOneAsync(entity);
        return entity;
    }

    public async Task<bool> UpdateAsync(string id, T entity)
    {
        if (!ObjectId.TryParse(id, out var oid)) return false;
        entity.Id = id;
        var result = await Collection.ReplaceOneAsync(ById(oid), entity);
        return result.MatchedCount > 0;
    }

    public async Task<bool> DeleteAsync(string id)
    {
        if (!ObjectId.TryParse(id, out var oid)) return false;
        var result = await Collection.DeleteOneAsync(ById(oid));
        return result.DeletedCount > 0;
    }
}
