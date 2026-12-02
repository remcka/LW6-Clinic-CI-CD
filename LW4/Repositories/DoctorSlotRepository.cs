using LW4.Models;
using LW4.Settings;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace LW4.Repositories;

/// <summary>Календар лікаря: заблоковані 30-хвилинні слоти.</summary>
public interface IDoctorSlotRepository : IRepository<DoctorSlot>
{
    Task<bool> IsSlotTakenAsync(string doctorId, DateTime start);
    Task<bool> ReleaseByAppointmentAsync(string appointmentId);
    Task<List<DoctorSlot>> GetByDoctorAsync(string doctorId);
}

public class DoctorSlotRepository : MongoRepository<DoctorSlot>, IDoctorSlotRepository
{
    public DoctorSlotRepository(IMongoDatabase db, IOptions<MongoDbSettings> s)
        : base(db, s.Value.DoctorSlotsCollection)
    {
        // Унікальний індекс (DoctorId, StartTime) гарантує, що один слот не можна заблокувати двічі
        var keys = Builders<DoctorSlot>.IndexKeys.Ascending(x => x.DoctorId).Ascending(x => x.StartTime);
        Collection.Indexes.CreateOne(new CreateIndexModel<DoctorSlot>(keys,
            new CreateIndexOptions { Unique = true, Name = "ux_doctor_start" }));
    }

    public async Task<bool> IsSlotTakenAsync(string doctorId, DateTime start) =>
        await Collection.Find(x => x.DoctorId == doctorId && x.StartTime == start).AnyAsync();

    public async Task<bool> ReleaseByAppointmentAsync(string appointmentId)
    {
        var res = await Collection.DeleteOneAsync(x => x.AppointmentId == appointmentId);
        return res.DeletedCount > 0;
    }

    public async Task<List<DoctorSlot>> GetByDoctorAsync(string doctorId) =>
        await Collection.Find(x => x.DoctorId == doctorId).SortBy(x => x.StartTime).ToListAsync();
}
