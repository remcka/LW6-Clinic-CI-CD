using System.Collections.Concurrent;
using LW4.Models;

namespace LW4.Observers;

public enum NotificationChannel { Sms, Email }

public record NotificationMessage(DateTime SentAt, string Observer, NotificationChannel Channel, string To, string Recipient,
    AppointmentEventType Event, string AppointmentId, string Text);

/// <summary>Спільна «поштова скринька» вихідних повідомлень (імітація SMS/e-mail шлюзу), зберігає останні 500.</summary>
public interface INotificationOutbox
{
    void Send(NotificationMessage message);
    IReadOnlyList<NotificationMessage> Latest(int take, string? appointmentId = null);
}

public class InMemoryNotificationOutbox : INotificationOutbox
{
    private const int Capacity = 500;
    private readonly ConcurrentQueue<NotificationMessage> _messages = new();

    public void Send(NotificationMessage message)
    {
        _messages.Enqueue(message);
        while (_messages.Count > Capacity) _messages.TryDequeue(out _);
    }

    public IReadOnlyList<NotificationMessage> Latest(int take, string? appointmentId = null) => _messages
        .Where(m => appointmentId is null || m.AppointmentId == appointmentId)
        .Reverse().Take(take).ToList();
}

// =====================================================================
//  CONCRETE OBSERVERS — кожен реагує на подію по-своєму
// =====================================================================

/// <summary>Повідомляє ПАЦІЄНТА: SMS про запис/скасування, e-mail після прийому.</summary>
public class PatientNotificationObserver : IAppointmentObserver
{
    private readonly INotificationOutbox _outbox;
    public PatientNotificationObserver(INotificationOutbox outbox) => _outbox = outbox;

    public string Name => "PatientNotifications";
    public string Description => "SMS/e-mail пацієнту про зміни його запису";

    public Task OnAppointmentChangedAsync(AppointmentEvent e)
    {
        var when = $"{e.StartTime:dd.MM.yyyy HH:mm}";
        var (channel, text) = e.Type switch
        {
            AppointmentEventType.Booked => (NotificationChannel.Sms,
                $"Ви записані до {e.DoctorName} ({e.Specialization}) на {when}. До сплати: {e.PatientToPay:0} грн."),
            AppointmentEventType.Cancelled => (NotificationChannel.Sms, $"Ваш запис на {when} скасовано без штрафу."),
            AppointmentEventType.LateCancelled => (NotificationChannel.Sms,
                $"Запис на {when} скасовано менш ніж за 2 год — зараховано як неявку."),
            AppointmentEventType.NoShow => (NotificationChannel.Sms,
                $"Ви не з'явились на прийом {when}. Після 3 неявок за 6 міс. запис можливий лише з передоплатою."),
            AppointmentEventType.Completed => (NotificationChannel.Email,
                $"Дякуємо за візит {when}. Виписку можна отримати: GET api/appointments/{e.AppointmentId}/documents/VisitSummary"),
            _ => (NotificationChannel.Sms, $"Статус запису на {when} змінено.")
        };
        var to = channel == NotificationChannel.Email ? e.PatientEmail : e.PatientPhone;
        _outbox.Send(new NotificationMessage(DateTime.Now, Name, channel, to, e.PatientName, e.Type, e.AppointmentId, text));
        return Task.CompletedTask;
    }
}

/// <summary>Повідомляє ЛІКАРЯ — лише про зміни в його розкладі (новий запис, скасування).</summary>
public class DoctorNotificationObserver : IAppointmentObserver
{
    private readonly INotificationOutbox _outbox;
    public DoctorNotificationObserver(INotificationOutbox outbox) => _outbox = outbox;

    public string Name => "DoctorNotifications";
    public string Description => "повідомлення лікарю про новий запис чи звільнений слот";

    public Task OnAppointmentChangedAsync(AppointmentEvent e)
    {
        string? text = e.Type switch
        {
            AppointmentEventType.Booked => $"Новий пацієнт {e.PatientName} на {e.StartTime:dd.MM HH:mm}.",
            AppointmentEventType.Cancelled or AppointmentEventType.LateCancelled =>
                $"Пацієнт {e.PatientName} скасував запис на {e.StartTime:dd.MM HH:mm} — слот вільний.",
            _ => null   // завершення й неявку лікар фіксує сам — повідомлення не потрібне
        };
        if (text != null)
            _outbox.Send(new NotificationMessage(DateTime.Now, Name, NotificationChannel.Email, $"doctor:{e.DoctorId}", e.DoctorName, e.Type, e.AppointmentId, text));
        return Task.CompletedTask;
    }
}

/// <summary>Журнал аудиту всіх змін записів.</summary>
public class AuditLogObserver : IAppointmentObserver
{
    private const int Capacity = 1000;
    private readonly ConcurrentQueue<string> _log = new();

    public string Name => "AuditLog";
    public string Description => "журнал аудиту всіх змін записів";

    public IReadOnlyList<string> Latest(int take) => _log.Reverse().Take(take).ToList();

    public Task OnAppointmentChangedAsync(AppointmentEvent e)
    {
        _log.Enqueue($"[{e.OccurredAt:dd.MM.yyyy HH:mm:ss}] {e.Type,-13} запис {e.AppointmentId}: {e.PatientName} → {e.DoctorName}, прийом {e.StartTime:dd.MM HH:mm}");
        while (_log.Count > Capacity) _log.TryDequeue(out _);
        return Task.CompletedTask;
    }
}

/// <summary>Статистика клініки в реальному часі (з моменту запуску API).</summary>
public class ClinicStatisticsObserver : IAppointmentObserver
{
    private readonly object _lock = new();
    private readonly Dictionary<AppointmentEventType, int> _byType = Enum.GetValues<AppointmentEventType>().ToDictionary(t => t, _ => 0);
    private readonly Dictionary<DoctorSpecialization, int> _bookingsBySpecialization = new();
    private decimal _revenue;

    public string Name => "ClinicStatistics";
    public string Description => "лічильники записів, скасувань, неявок і виручки";

    public Task OnAppointmentChangedAsync(AppointmentEvent e)
    {
        lock (_lock)
        {
            _byType[e.Type]++;
            if (e.Type == AppointmentEventType.Booked)
                _bookingsBySpecialization[e.Specialization] = _bookingsBySpecialization.GetValueOrDefault(e.Specialization) + 1;
            if (e.Type == AppointmentEventType.Completed) _revenue += e.BasePrice;
        }
        return Task.CompletedTask;
    }

    public ClinicStatsSnapshot Snapshot()
    {
        lock (_lock)
        {
            var booked = _byType[AppointmentEventType.Booked];
            var lost = _byType[AppointmentEventType.LateCancelled] + _byType[AppointmentEventType.NoShow];
            return new ClinicStatsSnapshot(
                _byType.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value),
                _bookingsBySpecialization.ToDictionary(kv => kv.Key.ToString(), kv => kv.Value),
                _revenue,
                booked == 0 ? 0 : Math.Round(100.0 * lost / booked, 1));
        }
    }
}

public record ClinicStatsSnapshot(
    Dictionary<string, int> EventsByType,
    Dictionary<string, int> BookingsBySpecialization,
    decimal CompletedRevenue,
    double NoShowRatePercent);
