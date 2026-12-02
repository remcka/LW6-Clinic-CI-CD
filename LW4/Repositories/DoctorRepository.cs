using LW4.Models;
using LW4.Settings;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace LW4.Repositories;

public interface IDoctorRepository : IRepository<Doctor>
{
    Task<List<Doctor>> GetActiveAsync();
}

public class DoctorRepository : MongoRepository<Doctor>, IDoctorRepository
{
    public DoctorRepository(IMongoDatabase db, IOptions<MongoDbSettings> s)
        : base(db, s.Value.DoctorsCollection) { }

    public async Task<List<Doctor>> GetActiveAsync() =>
        await Collection.Find(d => d.IsActive).ToListAsync();
}
