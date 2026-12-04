using AutoMapper;
using LW4.Dtos;
using LW4.Mapping;
using LW4.Models;
using LW4.Observers;
using LW4.Repositories;
using LW4.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace LW4.Tests.Unit;

/// <summary>ЛР9, Завдання 3: патерн Observer — видавець подій записів і спостерігачі.</summary>
public class ObserverTests
{
    private static AppointmentEvent Event(AppointmentEventType type, decimal price = 800, decimal toPay = 160) => new(
        type, "appt-1", new DateTime(2026, 12, 7, 10, 0, 0),
        "doc-1", "Мельник Петро Олексійович", DoctorSpecialization.Therapist,
        "pat-1", "Ковальчук Ірина", "+380671112233", "iryna@example.com",
        price, toPay, DateTime.Now);

    private static AppointmentEventPublisher Publisher(params IAppointmentObserver[] observers) =>
        new(observers, NullLogger<AppointmentEventPublisher>.Instance);

    /// <summary>Тестовий спостерігач, що запам'ятовує отримані події.</summary>
    private class SpyObserver(string name) : IAppointmentObserver
    {
        public List<AppointmentEvent> Received { get; } = new();
        public string Name => name;
        public string Description => "spy";
        public Task OnAppointmentChangedAsync(AppointmentEvent e) { Received.Add(e); return Task.CompletedTask; }
    }

    private class FailingObserver : IAppointmentObserver
    {
        public string Name => "Broken";
        public string Description => "завжди падає";
        public Task OnAppointmentChangedAsync(AppointmentEvent e) => throw new InvalidOperationException("SMS-шлюз недоступний");
    }

    [Fact]
    public async Task Publish_NotifiesEverySubscriber()
    {
        var a = new SpyObserver("A"); var b = new SpyObserver("B");
        var publisher = Publisher(a, b);

        await publisher.PublishAsync(Event(AppointmentEventType.Booked));

        Assert.Single(a.Received);
        Assert.Single(b.Received);
        Assert.Equal(1, publisher.PublishedEvents);
    }

    [Fact]
    public async Task Unsubscribe_StopsNotifications_AndResubscribeRestoresThem()
    {
        var a = new SpyObserver("A"); var b = new SpyObserver("B");
        var publisher = Publisher(a, b);

        Assert.True(publisher.Unsubscribe("A"));
        await publisher.PublishAsync(Event(AppointmentEventType.Booked));
        Assert.Empty(a.Received);
        Assert.Single(b.Received);
        Assert.False(publisher.GetObservers().Single(o => o.Name == "A").Subscribed);

        Assert.True(publisher.Resubscribe("A"));
        await publisher.PublishAsync(Event(AppointmentEventType.Completed));
        Assert.Single(a.Received);
        Assert.Equal(2, b.Received.Count);
    }

    [Fact]
    public void Unsubscribe_UnknownObserver_ReturnsFalse() =>
        Assert.False(Publisher(new SpyObserver("A")).Unsubscribe("Nope"));

    [Fact]
    public async Task FailingObserver_DoesNotStopOthers()
    {
        var spy = new SpyObserver("A");
        var publisher = Publisher(new FailingObserver(), spy);

        await publisher.PublishAsync(Event(AppointmentEventType.Booked));   // виняток не виходить назовні

        Assert.Single(spy.Received);
        Assert.Equal(1, publisher.GetObservers().Single(o => o.Name == "Broken").Failed);
    }

    [Fact]
    public async Task PatientNotification_Booked_SendsSmsWithDoctorAndPrice()
    {
        var outbox = new InMemoryNotificationOutbox();
        await new PatientNotificationObserver(outbox).OnAppointmentChangedAsync(Event(AppointmentEventType.Booked));

        var msg = Assert.Single(outbox.Latest(10));
        Assert.Equal(NotificationChannel.Sms, msg.Channel);
        Assert.Equal("+380671112233", msg.To);
        Assert.Contains("Мельник", msg.Text);
        Assert.Contains("160 грн", msg.Text);
    }

    [Fact]
    public async Task DoctorNotification_ReactsToCancellation_ButNotToCompletion()
    {
        var outbox = new InMemoryNotificationOutbox();
        var doctor = new DoctorNotificationObserver(outbox);

        await doctor.OnAppointmentChangedAsync(Event(AppointmentEventType.Completed));
        Assert.Empty(outbox.Latest(10));

        await doctor.OnAppointmentChangedAsync(Event(AppointmentEventType.Cancelled));
        Assert.Contains("слот вільний", Assert.Single(outbox.Latest(10)).Text);
    }

    [Fact]
    public async Task Statistics_CountsEventsRevenueAndNoShowRate()
    {
        var stats = new ClinicStatisticsObserver();
        foreach (var t in new[] { AppointmentEventType.Booked, AppointmentEventType.Booked, AppointmentEventType.Booked,
                                  AppointmentEventType.Booked, AppointmentEventType.Completed, AppointmentEventType.NoShow })
            await stats.OnAppointmentChangedAsync(Event(t, price: 800));

        var s = stats.Snapshot();
        Assert.Equal(4, s.EventsByType["Booked"]);
        Assert.Equal(800m, s.CompletedRevenue);
        Assert.Equal(25.0, s.NoShowRatePercent);   // 1 неявка з 4 записів
        Assert.Equal(4, s.BookingsBySpecialization["Therapist"]);
    }

    // ---------- інтеграція з AppointmentService (Subject викликається сервісом) ----------

    private static (AppointmentService Service, Mock<IAppointmentEventPublisher> Events, Appointment Appt) ServiceWith(DateTime start)
    {
        var appt = new Appointment
        {
            Id = "6aff00000000000000000099", DoctorId = "doc-1", PatientId = "pat-1",
            Status = AppointmentStatus.Scheduled, StartTime = start, EndTime = start.AddMinutes(30), BasePrice = 800
        };
        var appointments = new Mock<IAppointmentRepository>();
        appointments.Setup(r => r.GetByIdAsync(appt.Id)).ReturnsAsync(appt);
        var doctors = new Mock<IDoctorRepository>();
        doctors.Setup(r => r.GetByIdAsync("doc-1")).ReturnsAsync(new Doctor { Id = "doc-1", FullName = "Мельник Петро Олексійович" });
        var patients = new Mock<IPatientRepository>();
        patients.Setup(r => r.GetByIdAsync("pat-1")).ReturnsAsync(new Patient { Id = "pat-1", FullName = "Ковальчук Ірина", Phone = "+380671112233" });
        var events = new Mock<IAppointmentEventPublisher>();
        IMapper mapper = new MapperConfiguration(c => c.AddProfile<MappingProfile>()).CreateMapper();
        var service = new AppointmentService(appointments.Object, doctors.Object, patients.Object,
            new Mock<IDoctorSlotRepository>().Object, mapper, events.Object);
        return (service, events, appt);
    }

    [Fact]
    public async Task Service_CancelEarly_PublishesCancelledEventWithNames()
    {
        var (service, events, appt) = ServiceWith(DateTime.Now.AddDays(2));

        await service.CancelAppointmentAsync(appt.Id);

        events.Verify(p => p.PublishAsync(It.Is<AppointmentEvent>(e =>
            e.Type == AppointmentEventType.Cancelled && e.AppointmentId == appt.Id &&
            e.PatientName == "Ковальчук Ірина" && e.DoctorName == "Мельник Петро Олексійович")), Times.Once);
    }

    [Fact]
    public async Task Service_CancelLate_PublishesLateCancelled()
    {
        var (service, events, appt) = ServiceWith(DateTime.Now.AddMinutes(40));

        await service.CancelAppointmentAsync(appt.Id);

        events.Verify(p => p.PublishAsync(It.Is<AppointmentEvent>(e => e.Type == AppointmentEventType.LateCancelled)), Times.Once);
    }

    [Fact]
    public async Task Service_CompleteVisit_PublishesCompleted()
    {
        var (service, events, appt) = ServiceWith(DateTime.Now.AddHours(-1));

        await service.CompleteVisitAsync(appt.Id, new CompleteVisitDto { Diagnosis = "ГРВІ", TreatmentPlan = "Відпочинок" });

        events.Verify(p => p.PublishAsync(It.Is<AppointmentEvent>(e => e.Type == AppointmentEventType.Completed)), Times.Once);
    }
}
