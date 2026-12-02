using LW4.Models;
using LW4.Settings;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace LW4.Repositories;

public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByEmailAsync(string email);
}

public class UserRepository : MongoRepository<User>, IUserRepository
{
    public UserRepository(IMongoDatabase db, IOptions<MongoDbSettings> s)
        : base(db, s.Value.UsersCollection)
    {
        var keys = Builders<User>.IndexKeys.Ascending(x => x.Email);
        Collection.Indexes.CreateOne(new CreateIndexModel<User>(keys,
            new CreateIndexOptions { Unique = true, Name = "ux_email" }));
    }

    public async Task<User?> GetByEmailAsync(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return await Collection.Find(u => u.Email == normalized).FirstOrDefaultAsync();
    }
}
