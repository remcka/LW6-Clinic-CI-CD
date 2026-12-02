using LW4.Models;
using LW4.Repositories;
using Microsoft.AspNetCore.Identity;

namespace LW4.Data;

/// <summary>Початкове наповнення MongoDB (лише якщо колекції порожні). Дані перенесено з JSON-файлів LW3.</summary>
public class DataSeeder
{
    private readonly IDoctorRepository _doctors;
    private readonly IPatientRepository _patients;
    private readonly IAppointmentRepository _appointments;
    private readonly IDoctorSlotRepository _slots;
    private readonly IUserRepository _users;
    private readonly IPasswordHasher<User> _hasher;

    public DataSeeder(IDoctorRepository doctors, IPatientRepository patients, IAppointmentRepository appointments,
        IDoctorSlotRepository slots, IUserRepository users, IPasswordHasher<User> hasher)
    {
        _doctors = doctors;
        _patients = patients;
        _appointments = appointments;
        _slots = slots;
        _users = users;
        _hasher = hasher;
    }

    public async Task SeedAsync()
    {
        if ((await _users.GetAllAsync()).Count == 0)
        {
            await CreateUser("admin@clinic.ua", "Admin123!", "Адміністратор Клініки", UserRole.Admin);
            await CreateUser("user@clinic.ua", "User123!", "Звичайний Користувач", UserRole.User);
        }

        if ((await _doctors.GetAllAsync()).Count > 0) return;

        var allDays = Enum.GetValues<DayOfWeek>().ToList();

        var melnyk = await _doctors.CreateAsync(new Doctor
        {
            FullName = "Мельник Петро Олексійович", Specialization = DoctorSpecialization.Therapist,
            ConsultationFee = 800, ShiftStartHour = 9, ShiftEndHour = 17
        });
        await _doctors.CreateAsync(new Doctor
        {
            FullName = "Коваль Андрій Васильович", Specialization = DoctorSpecialization.Cardiologist,
            ConsultationFee = 1000, ShiftStartHour = 8, ShiftEndHour = 16
        });
        await _doctors.CreateAsync(new Doctor
        {
            FullName = "Григоренко Василь Іванович", Specialization = DoctorSpecialization.Neurologist,
            ConsultationFee = 750, ShiftStartHour = 9, ShiftEndHour = 17, IsActive = false
        });
        var bondar = await _doctors.CreateAsync(new Doctor
        {
            FullName = "Бондар Олена Ігорівна", Specialization = DoctorSpecialization.Dermatologist,
            ConsultationFee = 900, ShiftStartHour = 8, ShiftEndHour = 22, WorkingDays = allDays
        });

        var fedorenko = await _patients.CreateAsync(new Patient
        {
            FullName = "Федоренко Дмитро Юрійович", Phone = "+380687778899", Email = "fedorenko@gmail.com",
            Insurance = null
        });
        var kovalchuk = await _patients.CreateAsync(new Patient
        {
            FullName = "Ковальчук Іван Васильович", Phone = "+380671234567", Email = "kovalchuk@gmail.com",
            Insurance = new InsuranceInfo { PolicyNumber = "POL-123456", CompanyName = "ARX", ValidUntil = new DateTime(2027, 12, 31) }
        });
        await _patients.CreateAsync(new Patient
        {
            FullName = "Шевченко Марія Петрівна", Phone = "+380501112233", Email = "shevchenko@gmail.com",
            Insurance = new InsuranceInfo { PolicyNumber = "UNI-654321", CompanyName = "UNIQA", ValidUntil = new DateTime(2026, 1, 31) }
        });

        // Історія: Федоренко має 3 неявки за останні пів року → новий запис лише зі 100% передоплатою
        var now = DateTime.Now;
        foreach (var monthsAgo in new[] { 1, 2, 4 })
        {
            var t = now.Date.AddMonths(-monthsAgo).AddHours(10);
            await _appointments.CreateAsync(new Appointment
            {
                DoctorId = melnyk.Id, PatientId = fedorenko.Id, Specialization = melnyk.Specialization,
                StartTime = t, EndTime = t.AddMinutes(30), Status = AppointmentStatus.NoShow,
                BasePrice = 800, PatientToPay = 800, CreatedAt = t.AddDays(-3)
            });
        }

        var done = now.Date.AddDays(-14).AddHours(11);
        await _appointments.CreateAsync(new Appointment
        {
            DoctorId = melnyk.Id, PatientId = kovalchuk.Id, Specialization = melnyk.Specialization,
            StartTime = done, EndTime = done.AddMinutes(30), Status = AppointmentStatus.Completed,
            BasePrice = 800, InsuranceCoverage = 640, PatientToPay = 160,
            Diagnosis = "Гострий фарингіт", TreatmentPlan = "Полоскання горла, рясне тепле пиття",
            CreatedAt = done.AddDays(-2)
        });

        // Запланований прийом, час якого вже минув — для демонстрації фіксації неявки
        var past = now.Date.AddHours(Math.Max(8, now.Hour - 1));
        if (past >= now) past = now.Date.AddDays(-1).AddHours(12);
        var pastAppt = await _appointments.CreateAsync(new Appointment
        {
            DoctorId = bondar.Id, PatientId = kovalchuk.Id, Specialization = bondar.Specialization,
            StartTime = past, EndTime = past.AddMinutes(30), Status = AppointmentStatus.Scheduled,
            BasePrice = 900, InsuranceCoverage = 720, PatientToPay = 180, CreatedAt = past.AddDays(-1)
        });
        await _slots.CreateAsync(new DoctorSlot { DoctorId = bondar.Id, StartTime = past, AppointmentId = pastAppt.Id });
    }

    private async Task CreateUser(string email, string password, string name, UserRole role)
    {
        var user = new User { Email = email, FullName = name, Role = role };
        user.PasswordHash = _hasher.HashPassword(user, password);
        await _users.CreateAsync(user);
    }
}
