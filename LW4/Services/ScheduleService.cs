using LW4.Dtos;
using LW4.Exceptions;
using LW4.Models;
using LW4.Repositories;
using LW4.Scheduling;

namespace LW4.Services;

public interface IScheduleService
{
    Task<ScheduleResponseDto> GetScheduleAsync(DateTime from, int days, string? doctorId);
    IReadOnlyCollection<SlotTemplate> GetCachedTemplates();
}

/// <summary>
/// CLIENT патерну Flyweight: генерує сітку 30-хвилинних слотів для лікарів.
/// Кожен слот (контекст) зберігає лише власні дані — лікар, час, зайнятість, —
/// а все довідкове (назва прийому, кабінет, ціна, колір, пам'ятка пацієнту) бере зі спільного SlotTemplate.
/// </summary>
public class ScheduleService : IScheduleService
{
    public const int MaxDays = 31;

    private readonly IDoctorRepository _doctors;
    private readonly IDoctorSlotRepository _slots;
    private readonly ISlotTemplateFactory _factory;

    public ScheduleService(IDoctorRepository doctors, IDoctorSlotRepository slots, ISlotTemplateFactory factory)
    {
        _doctors = doctors;
        _slots = slots;
        _factory = factory;
    }

    public IReadOnlyCollection<SlotTemplate> GetCachedTemplates() => _factory.Templates;

    public async Task<ScheduleResponseDto> GetScheduleAsync(DateTime from, int days, string? doctorId)
    {
        if (days < 1 || days > MaxDays)
            throw new BadRequestException($"Кількість днів має бути від 1 до {MaxDays}.");

        List<Doctor> doctors;
        if (string.IsNullOrWhiteSpace(doctorId))
            doctors = await _doctors.GetActiveAsync();
        else
            doctors = new List<Doctor> { await _doctors.GetByIdAsync(doctorId) ?? throw new NotFoundException("Лікаря", doctorId) };

        var start = from.Date;
        var end = start.AddDays(days);
        var contexts = new List<ScheduleSlot>();
        var doctorDtos = new List<ScheduleDoctorDto>();

        foreach (var doctor in doctors)
        {
            // один запит до фабрики на лікаря — усі його слоти поділяють той самий шаблон
            var template = _factory.GetTemplate(doctor.Specialization, doctor.ConsultationFee);
            doctorDtos.Add(new ScheduleDoctorDto { Id = doctor.Id, FullName = doctor.FullName, TemplateKey = template.Key });

            var booked = (await _slots.GetByDoctorAsync(doctor.Id))
                .Where(s => s.StartTime >= start && s.StartTime < end)
                .Select(s => s.StartTime)
                .ToHashSet();

            for (var day = start; day < end; day = day.AddDays(1))
            {
                if (!doctor.WorkingDays.Contains(day.DayOfWeek)) continue;
                for (var t = day.AddHours(doctor.ShiftStartHour); t < day.AddHours(doctor.ShiftEndHour); t = t.AddMinutes(SlotTemplate.SlotMinutes))
                    contexts.Add(new ScheduleSlot(doctor.Id, t, booked.Contains(t), template));
            }
        }

        var usedTemplates = contexts.Select(c => c.Template).Distinct().ToList();
        return new ScheduleResponseDto
        {
            From = start,
            To = end,
            Doctors = doctorDtos,
            Templates = usedTemplates.Select(ToDto).ToList(),
            Slots = contexts.OrderBy(c => c.Start).ThenBy(c => c.DoctorId)
                .Select(c => new ScheduleSlotDto { DoctorId = c.DoctorId, Start = c.Start, Booked = c.IsBooked, TemplateKey = c.Template.Key })
                .ToList(),
            Stats = BuildStats(contexts.Count, usedTemplates)
        };
    }

    /// <summary>Оцінка пам'яті: без патерну кожен слот містив би копію довідкових рядків, з патерном — лише посилання.</summary>
    private FlyweightStatsDto BuildStats(int slotCount, IReadOnlyCollection<SlotTemplate> used)
    {
        const int objectHeader = 24, reference = 8, stringOverhead = 22;
        long TemplateBytes(SlotTemplate t) =>
            objectHeader + 4 + 16 + 8 * reference +
            new[] { t.Key, t.Title, t.Room, t.Color, t.Preparation }.Sum(s => stringOverhead + 2L * s.Length);
        const int extrinsicBytes = objectHeader + reference + 8 + 1; // DoctorId (посилання), Start, IsBooked

        var avgTemplate = used.Count == 0 ? 0 : used.Average(TemplateBytes);
        var without = (long)(slotCount * (extrinsicBytes + avgTemplate));
        var with = slotCount * (long)(extrinsicBytes + reference) + used.Sum(TemplateBytes);

        return new FlyweightStatsDto
        {
            Slots = slotCount,
            TemplatesUsed = used.Count,
            TemplatesInFactoryCache = _factory.TemplatesCount,
            FactoryRequests = _factory.Requests,
            FactoryCacheHits = _factory.CacheHits,
            EstimatedBytesWithoutFlyweight = without,
            EstimatedBytesWithFlyweight = with,
            MemorySavedPercent = without == 0 ? 0 : Math.Round(100.0 * (without - with) / without, 1)
        };
    }

    internal static SlotTemplateDto ToDto(SlotTemplate t) => new()
    {
        Key = t.Key, Specialization = t.Specialization.ToString(), Title = t.Title, DurationMinutes = t.DurationMinutes,
        Fee = t.Fee, Room = t.Room, Color = t.Color, Preparation = t.Preparation
    };
}
