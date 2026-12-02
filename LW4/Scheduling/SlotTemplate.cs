using System.Collections.Concurrent;
using LW4.Models;

namespace LW4.Scheduling;

// =====================================================================
//  FLYWEIGHT — внутрішній (intrinsic) стан, спільний для тисяч слотів:
//  тип прийому визначається спеціальністю та вартістю консультації.
//  Об'єкт незмінний, тому його безпечно розділяти між слотами й потоками.
// =====================================================================
public sealed class SlotTemplate
{
    public const int SlotMinutes = 30;

    internal SlotTemplate(DoctorSpecialization specialization, decimal fee)
    {
        Specialization = specialization;
        Fee = fee;
        Key = MakeKey(specialization, fee);
        (Title, Room, Color, Preparation) = Describe(specialization);
    }

    public string Key { get; }
    public DoctorSpecialization Specialization { get; }
    public decimal Fee { get; }
    public int DurationMinutes => SlotMinutes;
    public string Title { get; }
    public string Room { get; }
    public string Color { get; }
    public string Preparation { get; }

    /// <summary>Операція флайвейта: зовнішній стан (лікар, час, зайнятість) приходить параметрами.</summary>
    public string Render(string doctorName, DateTime start, bool booked) =>
        $"{start:dd.MM HH:mm}–{start.AddMinutes(DurationMinutes):HH:mm} | {Title} | {doctorName} | {Fee:0} грн | {(booked ? "зайнято" : "вільно")}";

    internal static string MakeKey(DoctorSpecialization s, decimal fee) => $"{s}:{fee:0.##}";

    /// <summary>Довідкові дані типу прийому (саме їх і не хочеться дублювати в кожному слоті).</summary>
    private static (string, string, string, string) Describe(DoctorSpecialization s) => s switch
    {
        DoctorSpecialization.Therapist => ("Консультація терапевта", "Кабінет 101, терапевтичне відділення", "#4CAF50",
            "Візьміть результати аналізів за останні 3 місяці та перелік ліків, які приймаєте."),
        DoctorSpecialization.Cardiologist => ("Консультація кардіолога", "Кабінет 204, кардіологічне відділення", "#E53935",
            "За 2 год до прийому не пийте каву та міцний чай; візьміть ЕКГ, якщо є."),
        DoctorSpecialization.Neurologist => ("Консультація невролога", "Кабінет 207, неврологічне відділення", "#3949AB",
            "Підготуйте опис симптомів (коли почалися, як часто), результати МРТ/КТ, якщо є."),
        DoctorSpecialization.Surgeon => ("Консультація хірурга", "Кабінет 112, хірургічне відділення", "#FB8C00",
            "Візьміть виписки з попередніх операцій і результати УЗД."),
        DoctorSpecialization.Dermatologist => ("Консультація дерматолога", "Кабінет 305, дерматологічне відділення", "#8E24AA",
            "Не наносьте креми та косметику на уражені ділянки в день прийому."),
        _ => ("Консультація", "Реєстратура", "#9E9E9E", "—")
    };
}

// =====================================================================
//  FLYWEIGHT FACTORY — кеш шаблонів: повертає наявний або створює новий.
//  Реєструється в DI як Singleton, тому кеш живе весь час роботи API.
// =====================================================================
public interface ISlotTemplateFactory
{
    SlotTemplate GetTemplate(DoctorSpecialization specialization, decimal fee);
    int TemplatesCount { get; }
    long Requests { get; }
    long CacheHits { get; }
    IReadOnlyCollection<SlotTemplate> Templates { get; }
}

public class SlotTemplateFactory : ISlotTemplateFactory
{
    private readonly ConcurrentDictionary<string, SlotTemplate> _cache = new();
    private long _requests;
    private long _created;

    public SlotTemplate GetTemplate(DoctorSpecialization specialization, decimal fee)
    {
        Interlocked.Increment(ref _requests);
        return _cache.GetOrAdd(SlotTemplate.MakeKey(specialization, fee), _ =>
        {
            Interlocked.Increment(ref _created);
            return new SlotTemplate(specialization, fee);
        });
    }

    public int TemplatesCount => _cache.Count;
    public long Requests => Interlocked.Read(ref _requests);
    public long CacheHits => Requests - Interlocked.Read(ref _created);
    public IReadOnlyCollection<SlotTemplate> Templates => _cache.Values.OrderBy(t => t.Key).ToList();
}

// =====================================================================
//  CONTEXT — зовнішній (extrinsic) стан конкретного слоту + посилання на флайвейт
// =====================================================================
public readonly record struct ScheduleSlot(string DoctorId, DateTime Start, bool IsBooked, SlotTemplate Template);
