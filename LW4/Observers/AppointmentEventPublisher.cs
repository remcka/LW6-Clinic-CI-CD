using System.Collections.Concurrent;

namespace LW4.Observers;

/// <summary>
/// CONCRETE SUBJECT. Знає спостерігачів лише через інтерфейс IAppointmentObserver.
/// Реєструється в DI як Singleton: при старті підписує всіх спостерігачів, зареєстрованих у контейнері.
/// </summary>
public class AppointmentEventPublisher : IAppointmentEventPublisher
{
    private readonly ConcurrentDictionary<string, IAppointmentObserver> _known = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, IAppointmentObserver> _subscribers = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, long> _received = new();
    private readonly ConcurrentDictionary<string, long> _failed = new();
    private readonly ILogger<AppointmentEventPublisher> _logger;
    private long _published;

    public AppointmentEventPublisher(IEnumerable<IAppointmentObserver> observers, ILogger<AppointmentEventPublisher> logger)
    {
        _logger = logger;
        foreach (var o in observers) Subscribe(o);
    }

    public long PublishedEvents => Interlocked.Read(ref _published);

    public void Subscribe(IAppointmentObserver observer)
    {
        _known[observer.Name] = observer;
        _subscribers[observer.Name] = observer;
    }

    public bool Unsubscribe(string observerName)
    {
        if (!_known.ContainsKey(observerName)) return false;
        _subscribers.TryRemove(observerName, out _);
        return true;
    }

    public bool Resubscribe(string observerName)
    {
        if (!_known.TryGetValue(observerName, out var o)) return false;
        _subscribers[o.Name] = o;
        return true;
    }

    public IReadOnlyList<ObserverInfo> GetObservers() => _known.Values
        .OrderBy(o => o.Name)
        .Select(o => new ObserverInfo(o.Name, o.Description, _subscribers.ContainsKey(o.Name),
            _received.GetValueOrDefault(o.Name), _failed.GetValueOrDefault(o.Name)))
        .ToList();

    /// <summary>Notify: розіслати подію всім підписаним. Помилка одного спостерігача не зупиняє інших.</summary>
    public async Task PublishAsync(AppointmentEvent e)
    {
        Interlocked.Increment(ref _published);
        foreach (var observer in _subscribers.Values.ToList())
        {
            try
            {
                await observer.OnAppointmentChangedAsync(e);
                _received.AddOrUpdate(observer.Name, 1, (_, n) => n + 1);
            }
            catch (Exception ex)
            {
                _failed.AddOrUpdate(observer.Name, 1, (_, n) => n + 1);
                _logger.LogError(ex, "Спостерігач {Observer} не обробив подію {Type} для запису {Id}", observer.Name, e.Type, e.AppointmentId);
            }
        }
    }
}
