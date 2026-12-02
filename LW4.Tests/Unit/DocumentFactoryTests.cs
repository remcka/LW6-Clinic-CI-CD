using LW4.Documents;
using LW4.Exceptions;
using LW4.Models;
using LW4.Repositories;
using LW4.Services;
using Moq;

namespace LW4.Tests.Unit;

/// <summary>ЛР7, Завдання 3: тести Factory Method (творці документів, резолвер і сервіс).</summary>
public class DocumentFactoryTests
{
    private const string AppointmentId = "6aff00000000000000000010";

    private static DocumentContext Context(AppointmentStatus status, decimal basePrice = 0, decimal coverage = 0)
    {
        var start = new DateTime(2026, 11, 20, 10, 0, 0);
        var appointment = new Appointment
        {
            Id = AppointmentId, DoctorId = "d1", PatientId = "p1", Status = status,
            StartTime = start, EndTime = start.AddMinutes(30),
            BasePrice = basePrice, InsuranceCoverage = coverage, PatientToPay = basePrice - coverage,
            Diagnosis = "ГРВІ", TreatmentPlan = "Постільний режим, рясне пиття"
        };
        var doctor = new Doctor { Id = "d1", FullName = "Мельник Петро Олексійович", Specialization = DoctorSpecialization.Therapist, ConsultationFee = 800 };
        var patient = new Patient
        {
            Id = "p1", FullName = "Іваненко Марія Петрівна",
            Insurance = new InsuranceInfo { PolicyNumber = "UA-777", CompanyName = "Uniqa", ValidUntil = start.AddYears(1) }
        };
        return new DocumentContext(appointment, doctor, patient);
    }

    private static DocumentCreatorResolver Resolver() => new(new DocumentCreator[]
    {
        new VisitSummaryCreator(), new PaymentReceiptCreator(), new AttendanceCertificateCreator()
    });

    [Theory]
    [InlineData(DocumentType.VisitSummary, typeof(VisitSummaryCreator))]
    [InlineData(DocumentType.PaymentReceipt, typeof(PaymentReceiptCreator))]
    [InlineData(DocumentType.AttendanceCertificate, typeof(AttendanceCertificateCreator))]
    public void Resolver_ReturnsCreatorForRequestedType(DocumentType type, Type expectedCreator)
    {
        var creator = Resolver().Resolve(type);
        Assert.IsType(expectedCreator, creator);
        Assert.Equal(type, creator.Type);
    }

    [Fact]
    public void Resolver_UnregisteredType_ThrowsBadRequest()
    {
        var resolver = new DocumentCreatorResolver(new DocumentCreator[] { new VisitSummaryCreator() });
        Assert.Throws<BadRequestException>(() => resolver.Resolve(DocumentType.PaymentReceipt));
    }

    [Fact]
    public void VisitSummaryCreator_CompletedVisit_CreatesSummaryWithDiagnosis()
    {
        var doc = new VisitSummaryCreator().Generate(Context(AppointmentStatus.Completed));
        Assert.Equal(DocumentType.VisitSummary, doc.Type);
        Assert.Equal(AppointmentId, doc.AppointmentId);
        Assert.Contains(doc.Lines, l => l.Contains("ГРВІ"));
    }

    [Theory]
    [InlineData(AppointmentStatus.Scheduled)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.NoShow)]
    public void VisitSummaryCreator_NotCompleted_ThrowsConflict(AppointmentStatus status) =>
        Assert.Throws<ConflictException>(() => new VisitSummaryCreator().Generate(Context(status)));

    [Fact]
    public void PaymentReceiptCreator_InsuredPatient_ShowsCoverageAndPolicy()
    {
        var doc = new PaymentReceiptCreator().Generate(Context(AppointmentStatus.Scheduled, 800, 640));
        Assert.Equal(DocumentType.PaymentReceipt, doc.Type);
        Assert.Contains(doc.Lines, l => l.Contains("UA-777"));
        Assert.Contains(doc.Lines, l => l.Contains("160") && l.StartsWith("До сплати"));
    }

    [Fact]
    public void PaymentReceiptCreator_FeeNotCalculated_ThrowsConflict() =>
        Assert.Throws<ConflictException>(() => new PaymentReceiptCreator().Generate(Context(AppointmentStatus.Scheduled)));

    [Fact]
    public void AttendanceCertificateCreator_CompletedVisit_CreatesCertificate()
    {
        var doc = new AttendanceCertificateCreator().Generate(Context(AppointmentStatus.Completed));
        Assert.Equal(DocumentType.AttendanceCertificate, doc.Type);
        Assert.StartsWith("Довідка", doc.Title);
        Assert.Contains(doc.Lines, l => l.Contains("10:00") && l.Contains("10:30"));
    }

    [Fact]
    public async Task DocumentService_UsesCreatorSelectedByType()
    {
        // Arrange — репозиторії замінено моками, резолвер справжній
        var ctx = Context(AppointmentStatus.Completed, 800, 0);
        var appointments = new Mock<IAppointmentRepository>();
        var doctors = new Mock<IDoctorRepository>();
        var patients = new Mock<IPatientRepository>();
        appointments.Setup(r => r.GetByIdAsync(AppointmentId)).ReturnsAsync(ctx.Appointment);
        doctors.Setup(r => r.GetByIdAsync("d1")).ReturnsAsync(ctx.Doctor);
        patients.Setup(r => r.GetByIdAsync("p1")).ReturnsAsync(ctx.Patient);
        var service = new DocumentService(appointments.Object, doctors.Object, patients.Object, Resolver());

        // Act
        var summary = await service.GenerateAsync(AppointmentId, DocumentType.VisitSummary);
        var receipt = await service.GenerateAsync(AppointmentId, DocumentType.PaymentReceipt);

        // Assert
        Assert.Equal(DocumentType.VisitSummary, summary.Type);
        Assert.Equal(DocumentType.PaymentReceipt, receipt.Type);
        Assert.NotEqual(summary.Title, receipt.Title);
        appointments.Verify(r => r.GetByIdAsync(AppointmentId), Times.Exactly(2));
    }

    [Fact]
    public async Task DocumentService_UnknownAppointment_ThrowsNotFound()
    {
        var service = new DocumentService(new Mock<IAppointmentRepository>().Object, new Mock<IDoctorRepository>().Object,
            new Mock<IPatientRepository>().Object, Resolver());
        await Assert.ThrowsAsync<NotFoundException>(() => service.GenerateAsync("000000000000000000000000", DocumentType.VisitSummary));
    }
}
