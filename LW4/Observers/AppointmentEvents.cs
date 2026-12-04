using LW4.Models;

namespace LW4.Observers;

/// <summary>Що сталося із записом на прийом.</summary>
public enum AppointmentEventType
{
    Booked,         // пацієнт записався
    Completed,      // прийом завершено (діагноз зафіксовано)
    Cancelled,      // вчасне скасування (≥ 2 год до прийому)
    LateCancelled,  // пізнє скасування (< 2 год) — зараховується як неявка
    NoShow          // пацієнт не прийшов
}

/// <summary>Подія, яку видавець розсилає спостерігачам (push-модель: усі потрібні дані — в об'єкті).</summary>
public record AppointmentEvent(
    AppointmentEventType Type,
    string AppointmentId,
    DateTime StartTime,
    string DoctorId,
    string DoctorName,
    DoctorSpecialization Specialization,
    string PatientId,
    string PatientName,
    string PatientPhone,
    string PatientEmail,
    decimal BasePrice,
    decimal PatientToPay,
    DateTime OccurredAt);

// =====================================================================
//  OBSERVER — інтерфейс спостерігача
// =====================================================================
public interface IAppointmentObserver
{
    /// <summary>Унікальне ім'я (для підписки/відписки через API).</summary>
    string Name { get; }
    string Description { get; }
    Task OnAppointmentChangedAsync(AppointmentEvent e);
}

// =====================================================================
//  SUBJECT (Publisher) — список спостерігачів, Subscribe / Unsubscribe / Publish
// =====================================================================
public interface IAppointmentEventPublisher
{
    void Subscribe(IAppointmentObserver observer);
    bool Unsubscribe(string observerName);
    bool Resubscribe(string observerName);
    IReadOnlyList<ObserverInfo> GetObservers();
    Task PublishAsync(AppointmentEvent e);
    long PublishedEvents { get; }
}

public record ObserverInfo(string Name, string Description, bool Subscribed, long Received, long Failed);
