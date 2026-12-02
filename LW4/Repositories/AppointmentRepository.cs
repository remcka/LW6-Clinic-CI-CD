using LW4.Models;
using LW4.Settings;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace LW4.Repositories;

public interface IAppointmentRepository : IRepository<Appointment>
{
    /// <summary>Чи має пацієнт активний (Scheduled) запис до лікаря цієї спеціальності в цей день.</summary>
    Task<bool> HasActiveWithSpecialtyOnDayAsync(string patientId, DoctorSpecialization specialization, DateTime day);

    /// <summary>Кількість записів пацієнта зі статусом NoShow, починаючи з дати.</summary>
    Task<long> CountNoShowsSinceAsync(string patientId, DateTime since);

    Task<List<Appointment>> GetByPatientAsync(string patientId);
    Task<List<Appointment>> GetByDoctorAsync(string doctorId);
}

public class AppointmentRepository : MongoRepository<Appointment>, IAppointmentRepository
{
    public AppointmentRepository(IMongoDatabase db, IOptions<MongoDbSettings> s)
        : base(db, s.Value.AppointmentsCollection) { }

    public async Task<bool> HasActiveWithSpecialtyOnDayAsync(string patientId, DoctorSpecialization specialization, DateTime day)
    {
        var from = day.Date;
        var to = from.AddDays(1);
        var f = Builders<Appointment>.Filter;
        var filter = f.Eq(a => a.PatientId, patientId)
                   & f.Eq(a => a.Specialization, specialization)
                   & f.Eq(a => a.Status, AppointmentStatus.Scheduled)
                   & f.Gte(a => a.StartTime, from)
                   & f.Lt(a => a.StartTime, to);
        return await Collection.Find(filter).AnyAsync();
    }

    public async Task<long> CountNoShowsSinceAsync(string patientId, DateTime since)
    {
        var f = Builders<Appointment>.Filter;
        var filter = f.Eq(a => a.PatientId, patientId)
                   & f.Eq(a => a.Status, AppointmentStatus.NoShow)
                   & f.Gte(a => a.StartTime, since);
        return await Collection.CountDocumentsAsync(filter);
    }

    public async Task<List<Appointment>> GetByPatientAsync(string patientId) =>
        await Collection.Find(a => a.PatientId == patientId).SortBy(a => a.StartTime).ToListAsync();

    public async Task<List<Appointment>> GetByDoctorAsync(string doctorId) =>
        await Collection.Find(a => a.DoctorId == doctorId).SortBy(a => a.StartTime).ToListAsync();
}
