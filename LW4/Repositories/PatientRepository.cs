using LW4.Models;
using LW4.Settings;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace LW4.Repositories;

public interface IPatientRepository : IRepository<Patient> { }

public class PatientRepository : MongoRepository<Patient>, IPatientRepository
{
    public PatientRepository(IMongoDatabase db, IOptions<MongoDbSettings> s)
        : base(db, s.Value.PatientsCollection) { }
}
