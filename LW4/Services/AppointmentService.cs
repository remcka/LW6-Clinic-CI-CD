using AutoMapper;
using LW4.Dtos;
using LW4.Exceptions;
using LW4.Models;
using LW4.Observers;
using LW4.Repositories;
using MongoDB.Driver;

namespace LW4.Services;

public interface IAppointmentService
{
    Task<List<AppointmentResponseDto>> GetAllAsync();
    Task<AppointmentResponseDto> GetByIdAsync(string id);
    Task<AppointmentResponseDto> UpdateAsync(string id, UpdateAppointmentDto dto);
    Task DeleteAsync(string id);

    /// <summary>Бізнес-задача 1. Запис на прийом.</summary>
    Task<AppointmentResponseDto> BookAppointmentAsync(BookAppointmentDto dto);

    /// <summary>Бізнес-задача 2. Розрахунок вартості зі страховкою.</summary>
    Task<FeeCalculationResponseDto> CalculateFeeAsync(string appointmentId);

    /// <summary>Бізнес-задача 3а. Завершення візиту.</summary>
    Task<AppointmentResponseDto> CompleteVisitAsync(string appointmentId, CompleteVisitDto dto);

    /// <summary>Бізнес-задача 3б. Скасування пацієнтом (пізніше ніж за 2 год → NoShow).</summary>
    Task<AppointmentResponseDto> CancelAppointmentAsync(string appointmentId);

    /// <summary>Бізнес-задача 3в. Фіксація неявки пацієнта після початку прийому.</summary>
    Task<AppointmentResponseDto> MarkNoShowAsync(string appointmentId);

    // ---------- LW5: аналітика (LINQ-агрегація) ----------

    /// <summary>Середня базова вартість завершених прийомів лікаря (0, якщо прийомів немає).</summary>
    Task<decimal> GetAverageConsultationPriceAsync(string doctorId);

    /// <summary>Виручка лікаря за місяць: сума BasePrice завершених прийомів.</summary>
    Task<decimal> GetDoctorMonthlyRevenueAsync(string doctorId, int year, int month);

    /// <summary>Частка неявок (NoShow) серед минулих записів лікаря, %.</summary>
    Task<double> GetNoShowRateAsync(string doctorId);

    /// <summary>Найдорожчий завершений прийом лікаря або null.</summary>
    Task<AppointmentResponseDto?> GetMostExpensiveCompletedAsync(string doctorId);

    /// <summary>Кількість неявок пацієнта за останні N місяців.</summary>
    Task<int> CountPatientNoShowsAsync(string patientId, int months);

    /// <summary>Зведена статистика лікаря за місяць.</summary>
    Task<DoctorStatsDto> GetDoctorStatsAsync(string doctorId, int year, int month);
}

public class AppointmentService : IAppointmentService
{
    public const int SlotMinutes = 30;
    public const decimal InsuranceCoverageRate = 0.80m;
    public const int NoShowLimit = 3;
    public const int NoShowPeriodMonths = 6;
    public const int FreeCancellationHours = 2;

    private readonly IAppointmentRepository _appointments;
    private readonly IDoctorRepository _doctors;
    private readonly IPatientRepository _patients;
    private readonly IDoctorSlotRepository _slots;
    private readonly IMapper _mapper;
    private readonly IAppointmentEventPublisher? _events;   // ЛР9: Observer — видавець подій

    public AppointmentService(
        IAppointmentRepository appointments,
        IDoctorRepository doctors,
        IPatientRepository patients,
        IDoctorSlotRepository slots,
        IMapper mapper,
        IAppointmentEventPublisher? events = null)
    {
        _appointments = appointments;
        _doctors = doctors;
        _patients = patients;
        _slots = slots;
        _mapper = mapper;
        _events = events;
    }

    // ---------- CRUD ----------

    public async Task<List<AppointmentResponseDto>> GetAllAsync() =>
        _mapper.Map<List<AppointmentResponseDto>>(await _appointments.GetAllAsync());

    public async Task<AppointmentResponseDto> GetByIdAsync(string id) =>
        _mapper.Map<AppointmentResponseDto>(await LoadAppointment(id));

    public async Task<AppointmentResponseDto> UpdateAsync(string id, UpdateAppointmentDto dto)
    {
        var a = await LoadAppointment(id);
        if (dto.Diagnosis != null) a.Diagnosis = dto.Diagnosis;
        if (dto.TreatmentPlan != null) a.TreatmentPlan = dto.TreatmentPlan;
        await _appointments.UpdateAsync(id, a);
        return _mapper.Map<AppointmentResponseDto>(a);
    }

    public async Task DeleteAsync(string id)
    {
        _ = await LoadAppointment(id);
        await _slots.ReleaseByAppointmentAsync(id);
        await _appointments.DeleteAsync(id);
    }

    // ---------- Бізнес-задача 1 ----------

    public async Task<AppointmentResponseDto> BookAppointmentAsync(BookAppointmentDto dto)
    {
        var start = dto.StartTime;
        var end = start.AddMinutes(SlotMinutes);

        if (start <= DateTime.Now)
            throw new BadRequestException("Записатися можна лише на майбутній час.");

        var doctor = await _doctors.GetByIdAsync(dto.DoctorId) ?? throw new NotFoundException("Лікаря", dto.DoctorId);
        var patient = await _patients.GetByIdAsync(dto.PatientId) ?? throw new NotFoundException("Пацієнта", dto.PatientId);

        // Правило 1: лікар активний
        if (!doctor.IsActive)
            throw new ConflictException($"Лікар {doctor.FullName} неактивний (IsActive = false) — запис неможливий.");

        // Правило 2: робочий день і межі зміни
        if (!doctor.WorkingDays.Contains(start.DayOfWeek))
            throw new ConflictException($"{start:dd.MM.yyyy} ({start.DayOfWeek}) — неробочий день лікаря.");

        var shiftStart = start.Date.AddHours(doctor.ShiftStartHour);
        var shiftEnd = start.Date.AddHours(doctor.ShiftEndHour);
        if (start < shiftStart || end > shiftEnd)
            throw new ConflictException(
                $"Слот {start:HH:mm}–{end:HH:mm} виходить за межі зміни лікаря ({doctor.ShiftStartHour:00}:00–{doctor.ShiftEndHour:00}:00).");

        // Правило 3: 30-хвилинний слот вільний
        if (await _slots.IsSlotTakenAsync(doctor.Id, start))
            throw new ConflictException($"Слот {start:dd.MM.yyyy HH:mm} у лікаря вже заблоковано іншим записом.");

        // Правило 4: не більше одного активного запису до однієї спеціальності на день
        if (await _appointments.HasActiveWithSpecialtyOnDayAsync(patient.Id, doctor.Specialization, start))
            throw new ConflictException(
                $"Пацієнт уже має активний запис до лікаря спеціальності {doctor.Specialization} на {start:dd.MM.yyyy}.");

        // Правило 5 (із задачі 3): 3+ NoShow за 6 місяців → лише зі 100% передоплатою
        var noShows = await _appointments.CountNoShowsSinceAsync(patient.Id, DateTime.Now.AddMonths(-NoShowPeriodMonths));
        var requiresPrepayment = noShows >= NoShowLimit;
        if (requiresPrepayment && !dto.FullPrepayment)
            throw new ConflictException(
                $"У пацієнта {noShows} неявок (NoShow) за останні {NoShowPeriodMonths} міс. Запис можливий лише за умови 100% передоплати (FullPrepayment = true).");

        var appointment = new Appointment
        {
            DoctorId = doctor.Id,
            PatientId = patient.Id,
            Specialization = doctor.Specialization,
            StartTime = start,
            EndTime = end,
            Status = AppointmentStatus.Scheduled,
            RequiresFullPrepayment = requiresPrepayment,
            CreatedAt = DateTime.Now
        };
        ApplyFee(appointment, doctor, patient);

        await _appointments.CreateAsync(appointment);

        // Блокуємо слот у календарі лікаря (унікальний індекс захищає від гонки)
        try
        {
            await _slots.CreateAsync(new DoctorSlot { DoctorId = doctor.Id, StartTime = start, AppointmentId = appointment.Id });
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            await _appointments.DeleteAsync(appointment.Id);
            throw new ConflictException($"Слот {start:dd.MM.yyyy HH:mm} щойно зайняв інший пацієнт.");
        }

        await NotifyAsync(AppointmentEventType.Booked, appointment, doctor, patient);
        return _mapper.Map<AppointmentResponseDto>(appointment);
    }

    // ---------- Бізнес-задача 2 ----------

    public async Task<FeeCalculationResponseDto> CalculateFeeAsync(string appointmentId)
    {
        var appointment = await LoadAppointment(appointmentId);
        if (appointment.Status == AppointmentStatus.Cancelled)
            throw new ConflictException("Неможливо розрахувати вартість для скасованого запису.");

        var doctor = await _doctors.GetByIdAsync(appointment.DoctorId) ?? throw new NotFoundException("Лікаря", appointment.DoctorId);
        var patient = await _patients.GetByIdAsync(appointment.PatientId) ?? throw new NotFoundException("Пацієнта", appointment.PatientId);

        ApplyFee(appointment, doctor, patient);
        await _appointments.UpdateAsync(appointment.Id, appointment);

        var result = _mapper.Map<FeeCalculationResponseDto>(appointment);
        result.PolicyNumber = appointment.InsuranceCoverage > 0 ? patient.Insurance?.PolicyNumber : null;
        return result;
    }

    /// <summary>База = Doctor.ConsultationFee; дійсний поліс → страховик 80%, пацієнт 20%; інакше пацієнт 100%.</summary>
    private static void ApplyFee(Appointment appointment, Doctor doctor, Patient patient)
    {
        var basePrice = doctor.ConsultationFee;
        var insured = !appointment.RequiresFullPrepayment
                      && patient.Insurance != null
                      && patient.Insurance.IsValidOn(appointment.StartTime);

        appointment.BasePrice = basePrice;
        appointment.InsuranceCoverage = insured ? Math.Round(basePrice * InsuranceCoverageRate, 2) : 0m;
        appointment.PatientToPay = basePrice - appointment.InsuranceCoverage;
    }

    // ---------- Бізнес-задача 3 ----------

    public async Task<AppointmentResponseDto> CompleteVisitAsync(string appointmentId, CompleteVisitDto dto)
    {
        var appointment = await LoadAppointment(appointmentId);
        if (appointment.Status != AppointmentStatus.Scheduled)
            throw new ConflictException($"Завершити можна лише запланований візит. Поточний статус: {appointment.Status}.");

        if (string.IsNullOrWhiteSpace(dto.Diagnosis) || string.IsNullOrWhiteSpace(dto.TreatmentPlan))
            throw new BadRequestException("Для статусу Completed лікар має зафіксувати діагноз і план лікування.");

        appointment.Diagnosis = dto.Diagnosis.Trim();
        appointment.TreatmentPlan = dto.TreatmentPlan.Trim();
        appointment.Status = AppointmentStatus.Completed;
        await _appointments.UpdateAsync(appointment.Id, appointment);
        await NotifyAsync(AppointmentEventType.Completed, appointment);

        return _mapper.Map<AppointmentResponseDto>(appointment);
    }

    public async Task<AppointmentResponseDto> CancelAppointmentAsync(string appointmentId)
    {
        var appointment = await LoadAppointment(appointmentId);
        if (appointment.Status != AppointmentStatus.Scheduled)
            throw new ConflictException($"Скасувати можна лише запланований запис. Поточний статус: {appointment.Status}.");

        var now = DateTime.Now;
        appointment.CancelledAt = now;
        // Скасування менш ніж за 2 години до початку вважається неявкою
        appointment.Status = now <= appointment.StartTime.AddHours(-FreeCancellationHours)
            ? AppointmentStatus.Cancelled
            : AppointmentStatus.NoShow;

        await _appointments.UpdateAsync(appointment.Id, appointment);
        await _slots.ReleaseByAppointmentAsync(appointment.Id);

        await NotifyAsync(appointment.Status == AppointmentStatus.Cancelled
            ? AppointmentEventType.Cancelled
            : AppointmentEventType.LateCancelled, appointment);
        return _mapper.Map<AppointmentResponseDto>(appointment);
    }

    public async Task<AppointmentResponseDto> MarkNoShowAsync(string appointmentId)
    {
        var appointment = await LoadAppointment(appointmentId);
        if (appointment.Status != AppointmentStatus.Scheduled)
            throw new ConflictException($"Позначити неявку можна лише для запланованого запису. Поточний статус: {appointment.Status}.");

        if (DateTime.Now < appointment.StartTime)
            throw new ConflictException($"Прийом ще не розпочався ({appointment.StartTime:dd.MM.yyyy HH:mm}) — неявку зафіксувати неможливо.");

        appointment.Status = AppointmentStatus.NoShow;
        await _appointments.UpdateAsync(appointment.Id, appointment);
        await NotifyAsync(AppointmentEventType.NoShow, appointment);

        return _mapper.Map<AppointmentResponseDto>(appointment);
    }

    // ---------- ЛР9: Observer ----------

    /// <summary>
    /// Публікує подію для всіх спостерігачів. Сервіс не знає, хто підписаний (SMS, журнал, статистика…) —
    /// він лише повідомляє видавця, що стан запису змінився.
    /// </summary>
    private async Task NotifyAsync(AppointmentEventType type, Appointment a, Doctor? doctor = null, Patient? patient = null)
    {
        if (_events is null) return;
        doctor ??= await _doctors.GetByIdAsync(a.DoctorId);
        patient ??= await _patients.GetByIdAsync(a.PatientId);
        await _events.PublishAsync(new AppointmentEvent(
            type, a.Id, a.StartTime,
            a.DoctorId, doctor?.FullName ?? "—", a.Specialization,
            a.PatientId, patient?.FullName ?? "—", patient?.Phone ?? "", patient?.Email ?? "",
            a.BasePrice, a.PatientToPay, DateTime.Now));
    }

    // ---------- LW5: аналітика ----------

    public async Task<decimal> GetAverageConsultationPriceAsync(string doctorId)
    {
        await EnsureDoctorExists(doctorId);
        var completed = (await _appointments.GetByDoctorAsync(doctorId))
            .Where(a => a.Status == AppointmentStatus.Completed)
            .ToList();
        return completed.Count == 0 ? 0m : Math.Round(completed.Average(a => a.BasePrice), 2);
    }

    public async Task<decimal> GetDoctorMonthlyRevenueAsync(string doctorId, int year, int month)
    {
        if (month < 1 || month > 12)
            throw new BadRequestException($"Місяць має бути в діапазоні 1–12 (отримано {month}).");
        if (year < 2000 || year > 2100)
            throw new BadRequestException($"Некоректний рік: {year}.");
        await EnsureDoctorExists(doctorId);

        return (await _appointments.GetByDoctorAsync(doctorId))
            .Where(a => a.Status == AppointmentStatus.Completed
                        && a.StartTime.Year == year && a.StartTime.Month == month)
            .Sum(a => a.BasePrice);
    }

    public async Task<double> GetNoShowRateAsync(string doctorId)
    {
        await EnsureDoctorExists(doctorId);
        var finished = (await _appointments.GetByDoctorAsync(doctorId))
            .Where(a => a.Status is AppointmentStatus.Completed or AppointmentStatus.NoShow)
            .ToList();
        if (finished.Count == 0) return 0;
        return Math.Round(100.0 * finished.Count(a => a.Status == AppointmentStatus.NoShow) / finished.Count, 1);
    }

    public async Task<AppointmentResponseDto?> GetMostExpensiveCompletedAsync(string doctorId)
    {
        await EnsureDoctorExists(doctorId);
        var top = (await _appointments.GetByDoctorAsync(doctorId))
            .Where(a => a.Status == AppointmentStatus.Completed)
            .OrderByDescending(a => a.BasePrice)
            .ThenByDescending(a => a.StartTime)
            .FirstOrDefault();
        return top == null ? null : _mapper.Map<AppointmentResponseDto>(top);
    }

    public async Task<int> CountPatientNoShowsAsync(string patientId, int months)
    {
        if (months <= 0)
            throw new BadRequestException("Період має бути додатним числом місяців.");
        _ = await _patients.GetByIdAsync(patientId) ?? throw new NotFoundException("Пацієнта", patientId);
        var since = DateTime.Now.AddMonths(-months);
        return (await _appointments.GetByPatientAsync(patientId))
            .Count(a => a.Status == AppointmentStatus.NoShow && a.StartTime >= since);
    }

    public async Task<DoctorStatsDto> GetDoctorStatsAsync(string doctorId, int year, int month) => new()
    {
        DoctorId = doctorId,
        Year = year,
        Month = month,
        AverageConsultationPrice = await GetAverageConsultationPriceAsync(doctorId),
        MonthlyRevenue = await GetDoctorMonthlyRevenueAsync(doctorId, year, month),
        NoShowRatePercent = await GetNoShowRateAsync(doctorId)
    };

    private async Task EnsureDoctorExists(string doctorId)
    {
        if (string.IsNullOrWhiteSpace(doctorId))
            throw new BadRequestException("Ідентифікатор лікаря не задано.");
        _ = await _doctors.GetByIdAsync(doctorId) ?? throw new NotFoundException("Лікаря", doctorId);
    }

    private async Task<Appointment> LoadAppointment(string id) =>
        await _appointments.GetByIdAsync(id) ?? throw new NotFoundException("Запис", id);
}
