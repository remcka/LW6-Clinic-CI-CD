using LW4.Observers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LW4.Controllers;

/// <summary>ЛР9, Завдання 3: патерн Observer — спостерігачі за змінами записів на прийом.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class EventsController : ControllerBase
{
    private readonly IAppointmentEventPublisher _publisher;
    private readonly INotificationOutbox _outbox;
    private readonly AuditLogObserver _audit;
    private readonly ClinicStatisticsObserver _stats;

    public EventsController(IAppointmentEventPublisher publisher, INotificationOutbox outbox,
        AuditLogObserver audit, ClinicStatisticsObserver stats)
    {
        _publisher = publisher;
        _outbox = outbox;
        _audit = audit;
        _stats = stats;
    }

    /// <summary>Список спостерігачів: чи підписаний, скільки подій отримав.</summary>
    [HttpGet("observers")]
    public ActionResult<IReadOnlyList<ObserverInfo>> GetObservers() => Ok(_publisher.GetObservers());

    /// <summary>Відписати спостерігача (Unsubscribe) — він перестане отримувати події.</summary>
    [HttpPost("observers/{name}/unsubscribe")]
    [Authorize(Roles = "Admin")]
    public IActionResult Unsubscribe(string name) =>
        _publisher.Unsubscribe(name) ? Ok(_publisher.GetObservers()) : NotFound(Problem404(name));

    /// <summary>Знову підписати спостерігача (Subscribe).</summary>
    [HttpPost("observers/{name}/subscribe")]
    [Authorize(Roles = "Admin")]
    public IActionResult Subscribe(string name) =>
        _publisher.Resubscribe(name) ? Ok(_publisher.GetObservers()) : NotFound(Problem404(name));

    /// <summary>Вихідні SMS/e-mail від PatientNotifications і DoctorNotifications (найновіші зверху).</summary>
    [HttpGet("notifications")]
    public ActionResult<IReadOnlyList<NotificationMessage>> GetNotifications([FromQuery] string? appointmentId = null, [FromQuery] int take = 20) =>
        Ok(_outbox.Latest(Math.Clamp(take, 1, 200), appointmentId));

    /// <summary>Журнал аудиту від AuditLog.</summary>
    [HttpGet("audit")]
    public ActionResult<IReadOnlyList<string>> GetAudit([FromQuery] int take = 20) => Ok(_audit.Latest(Math.Clamp(take, 1, 200)));

    /// <summary>Статистика від ClinicStatistics.</summary>
    [HttpGet("stats")]
    public IActionResult GetStats() => Ok(new { publishedEvents = _publisher.PublishedEvents, stats = _stats.Snapshot() });

    private static ProblemDetails Problem404(string name) => new()
    {
        Status = 404, Title = "Not Found", Detail = $"Спостерігача «{name}» не знайдено."
    };
}
