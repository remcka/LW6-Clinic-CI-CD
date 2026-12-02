using AutoMapper;
using LW4.Dtos;
using LW4.Exceptions;
using LW4.Mapping;
using LW4.Models;
using LW4.Repositories;
using LW4.Services;
using Moq;

namespace LW4.Tests.Unit;

/// <summary>
/// Завдання 2. Юніт-тести AppointmentService з LW4: репозиторії замінено mock-об'єктами (Moq),
/// тому логіка перевіряється без звернення до реальної MongoDB.
/// </summary>
public class AppointmentServiceTests
{
    private const string DoctorId = "6aff00000000000000000001";
    private const string PatientId = "6aff00000000000000000002";

    private readonly Mock<IAppointmentRepository> _appointments = new();
    private readonly Mock<IDoctorRepository> _doctors = new();
    private readonly Mock<IPatientRepository> _patients = new();
    private readonly Mock<IDoctorSlotRepository> _slots = new();
    private readonly IMapper _mapper = new MapperConfiguration(c => c.AddProfile<MappingProfile>()).CreateMapper();
    private readonly AppointmentService _service;

    private readonly Doctor _doctor = new()
    {
        Id = DoctorId, FullName = "Бондар Олена Ігорівна", Specialization = DoctorSpecialization.Dermatologist,
        ConsultationFee = 900, ShiftStartHour = 8, ShiftEndHour = 22,
        WorkingDays = Enum.GetValues<DayOfWeek>().ToList(), IsActive = true
    };

    public AppointmentServiceTests()
    {
        _doctors.Setup(r => r.GetByIdAsync(DoctorId)).ReturnsAsync(_doctor);
        _service = new AppointmentService(_appointments.Object, _doctors.Object, _patients.Object, _slots.Object, _mapper);
    }

    private static Appointment Appt(AppointmentStatus status, decimal price, DateTime start) => new()
    {
        Id = Guid.NewGuid().ToString("N")[..24], DoctorId = DoctorId, PatientId = PatientId,
        Status = status, BasePrice = price, StartTime = start, EndTime = start.AddMinutes(30)
    };

    private void SetupDoctorAppointments(params Appointment[] list) =>
        _appointments.Setup(r => r.GetByDoctorAsync(DoctorId)).ReturnsAsync(list.ToList());

    // ---------- GetAverageConsultationPriceAsync ----------

    [Fact]
    public async Task GetAverageConsultationPrice_CompletedVisits_ReturnsAverageOfCompletedOnly()
    {
        // Arrange
        SetupDoctorAppointments(
            Appt(AppointmentStatus.Completed, 800, new DateTime(2026, 11, 2, 10, 0, 0)),
            Appt(AppointmentStatus.Completed, 1000, new DateTime(2026, 11, 3, 10, 0, 0)),
            Appt(AppointmentStatus.NoShow, 5000, new DateTime(2026, 11, 4, 10, 0, 0)),
            Appt(AppointmentStatus.Scheduled, 5000, new DateTime(2026, 11, 25, 10, 0, 0)));

        // Act
        var avg = await _service.GetAverageConsultationPriceAsync(DoctorId);

        // Assert
        Assert.Equal(900m, avg);
        _appointments.Verify(r => r.GetByDoctorAsync(DoctorId), Times.Once);
    }

    [Fact]
    public async Task GetAverageConsultationPrice_NoAppointments_ReturnsZero()
    {
        SetupDoctorAppointments();
        var avg = await _service.GetAverageConsultationPriceAsync(DoctorId);
        Assert.Equal(0m, avg);
    }

    [Fact]
    public async Task GetAverageConsultationPrice_UnknownDoctor_ThrowsNotFound_AndDoesNotQueryAppointments()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetAverageConsultationPriceAsync("6aff00000000000000000099"));
        _appointments.Verify(r => r.GetByDoctorAsync(It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetAverageConsultationPrice_EmptyDoctorId_ThrowsBadRequest(string doctorId)
    {
        await Assert.ThrowsAsync<BadRequestException>(() => _service.GetAverageConsultationPriceAsync(doctorId));
        _doctors.Verify(r => r.GetByIdAsync(It.IsAny<string>()), Times.Never);
    }

    // ---------- GetDoctorMonthlyRevenueAsync ----------

    [Fact]
    public async Task GetDoctorMonthlyRevenue_SumsCompletedVisitsOfThatMonthOnly()
    {
        SetupDoctorAppointments(
            Appt(AppointmentStatus.Completed, 900, new DateTime(2026, 11, 2, 10, 0, 0)),
            Appt(AppointmentStatus.Completed, 900, new DateTime(2026, 11, 30, 21, 30, 0)),
            Appt(AppointmentStatus.Completed, 900, new DateTime(2026, 12, 1, 8, 0, 0)),  // інший місяць
            Appt(AppointmentStatus.Cancelled, 900, new DateTime(2026, 11, 10, 10, 0, 0))); // скасований

        var revenue = await _service.GetDoctorMonthlyRevenueAsync(DoctorId, 2026, 11);

        Assert.Equal(1800m, revenue);
    }

    [Fact]
    public async Task GetDoctorMonthlyRevenue_EmptyMonth_ReturnsZero()
    {
        SetupDoctorAppointments(Appt(AppointmentStatus.Completed, 900, new DateTime(2026, 10, 2, 10, 0, 0)));
        Assert.Equal(0m, await _service.GetDoctorMonthlyRevenueAsync(DoctorId, 2026, 11));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(-1)]
    public async Task GetDoctorMonthlyRevenue_InvalidMonth_ThrowsBadRequest(int month)
    {
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => _service.GetDoctorMonthlyRevenueAsync(DoctorId, 2026, month));
        Assert.Contains("1–12", ex.Message);
        _appointments.Verify(r => r.GetByDoctorAsync(It.IsAny<string>()), Times.Never);
    }

    // ---------- GetNoShowRateAsync ----------

    [Fact]
    public async Task GetNoShowRate_OneOfFourFinishedIsNoShow_Returns25Percent()
    {
        SetupDoctorAppointments(
            Appt(AppointmentStatus.Completed, 900, new DateTime(2026, 11, 2, 10, 0, 0)),
            Appt(AppointmentStatus.Completed, 900, new DateTime(2026, 11, 3, 10, 0, 0)),
            Appt(AppointmentStatus.Completed, 900, new DateTime(2026, 11, 4, 10, 0, 0)),
            Appt(AppointmentStatus.NoShow, 900, new DateTime(2026, 11, 5, 10, 0, 0)),
            Appt(AppointmentStatus.Scheduled, 900, new DateTime(2026, 11, 25, 10, 0, 0)));

        Assert.Equal(25.0, await _service.GetNoShowRateAsync(DoctorId));
    }

    [Fact]
    public async Task GetNoShowRate_NoFinishedVisits_ReturnsZero()
    {
        SetupDoctorAppointments(Appt(AppointmentStatus.Scheduled, 900, new DateTime(2026, 11, 25, 10, 0, 0)));
        Assert.Equal(0.0, await _service.GetNoShowRateAsync(DoctorId));
    }

    // ---------- GetMostExpensiveCompletedAsync ----------

    [Fact]
    public async Task GetMostExpensiveCompleted_ReturnsVisitWithMaxPrice()
    {
        var expensive = Appt(AppointmentStatus.Completed, 1500, new DateTime(2026, 11, 3, 10, 0, 0));
        SetupDoctorAppointments(
            Appt(AppointmentStatus.Completed, 900, new DateTime(2026, 11, 2, 10, 0, 0)),
            expensive,
            Appt(AppointmentStatus.NoShow, 9999, new DateTime(2026, 11, 4, 10, 0, 0)));

        var result = await _service.GetMostExpensiveCompletedAsync(DoctorId);

        Assert.NotNull(result);
        Assert.Equal(expensive.Id, result!.Id);
        Assert.Equal(1500m, result.BasePrice);
    }

    [Fact]
    public async Task GetMostExpensiveCompleted_NoCompletedVisits_ReturnsNull()
    {
        SetupDoctorAppointments(Appt(AppointmentStatus.NoShow, 900, new DateTime(2026, 11, 4, 10, 0, 0)));
        Assert.Null(await _service.GetMostExpensiveCompletedAsync(DoctorId));
    }

    // ---------- CountPatientNoShowsAsync ----------

    [Fact]
    public async Task CountPatientNoShows_CountsOnlyNoShowsInsidePeriod()
    {
        _patients.Setup(r => r.GetByIdAsync(PatientId)).ReturnsAsync(new Patient { Id = PatientId });
        _appointments.Setup(r => r.GetByPatientAsync(PatientId)).ReturnsAsync(new List<Appointment>
        {
            Appt(AppointmentStatus.NoShow, 800, DateTime.Now.AddMonths(-1)),
            Appt(AppointmentStatus.NoShow, 800, DateTime.Now.AddMonths(-5)),
            Appt(AppointmentStatus.NoShow, 800, DateTime.Now.AddMonths(-8)),   // поза періодом
            Appt(AppointmentStatus.Completed, 800, DateTime.Now.AddMonths(-2))
        });

        var count = await _service.CountPatientNoShowsAsync(PatientId, 6);

        Assert.Equal(2, count);
        _appointments.Verify(r => r.GetByPatientAsync(PatientId), Times.Once);
    }

    [Fact]
    public async Task CountPatientNoShows_UnknownPatient_ThrowsNotFound()
    {
        _patients.Setup(r => r.GetByIdAsync(It.IsAny<string>())).ReturnsAsync((Patient?)null);
        await Assert.ThrowsAsync<NotFoundException>(() => _service.CountPatientNoShowsAsync(PatientId, 6));
    }

    [Fact]
    public async Task CountPatientNoShows_NonPositivePeriod_ThrowsBadRequest()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => _service.CountPatientNoShowsAsync(PatientId, 0));
        _patients.Verify(r => r.GetByIdAsync(It.IsAny<string>()), Times.Never);
    }

    // ---------- BookAppointmentAsync (бізнес-правила LW4 з Verify) ----------

    [Fact]
    public async Task BookAppointment_FreeSlot_CreatesAppointmentAndBlocksSlot()
    {
        var start = DateTime.Today.AddDays(2).AddHours(10);
        _patients.Setup(r => r.GetByIdAsync(PatientId)).ReturnsAsync(new Patient
        {
            Id = PatientId,
            Insurance = new InsuranceInfo { PolicyNumber = "POL-123456", CompanyName = "ARX", ValidUntil = start.AddYears(1) }
        });
        _slots.Setup(r => r.IsSlotTakenAsync(DoctorId, start)).ReturnsAsync(false);
        _appointments.Setup(r => r.CreateAsync(It.IsAny<Appointment>()))
            .ReturnsAsync((Appointment a) => { a.Id = "6aff000000000000000000aa"; return a; });

        var dto = await _service.BookAppointmentAsync(new BookAppointmentDto { DoctorId = DoctorId, PatientId = PatientId, StartTime = start });

        Assert.Equal(AppointmentStatus.Scheduled, dto.Status);
        Assert.Equal(720m, dto.InsuranceCoverage);
        Assert.Equal(180m, dto.PatientToPay);
        _appointments.Verify(r => r.CreateAsync(It.Is<Appointment>(a => a.DoctorId == DoctorId && a.StartTime == start)), Times.Once);
        _slots.Verify(r => r.CreateAsync(It.Is<DoctorSlot>(s => s.AppointmentId == "6aff000000000000000000aa")), Times.Once);
    }

    [Fact]
    public async Task BookAppointment_SlotTaken_ThrowsConflict_AndNothingIsSaved()
    {
        var start = DateTime.Today.AddDays(2).AddHours(10);
        _patients.Setup(r => r.GetByIdAsync(PatientId)).ReturnsAsync(new Patient { Id = PatientId });
        _slots.Setup(r => r.IsSlotTakenAsync(DoctorId, start)).ReturnsAsync(true);

        await Assert.ThrowsAsync<ConflictException>(() =>
            _service.BookAppointmentAsync(new BookAppointmentDto { DoctorId = DoctorId, PatientId = PatientId, StartTime = start }));

        _appointments.Verify(r => r.CreateAsync(It.IsAny<Appointment>()), Times.Never);
        _slots.Verify(r => r.CreateAsync(It.IsAny<DoctorSlot>()), Times.Never);
    }
}
