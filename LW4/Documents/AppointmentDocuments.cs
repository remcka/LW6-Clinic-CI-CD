using LW4.Exceptions;
using LW4.Models;

namespace LW4.Documents;

/// <summary>Тип документа, який можна сформувати для запису на прийом (параметр запиту).</summary>
public enum DocumentType
{
    VisitSummary,          // виписка з діагнозом і планом лікування
    PaymentReceipt,        // квитанція про оплату (з урахуванням страховки)
    AttendanceCertificate  // довідка про відвідування лікаря
}

/// <summary>Дані, з яких будується будь-який документ.</summary>
public record DocumentContext(Appointment Appointment, Doctor Doctor, Patient Patient);

// =====================================================================
//  Product — спільний інтерфейс продуктів фабричного методу
// =====================================================================
public interface IAppointmentDocument
{
    DocumentType Type { get; }
    string Title { get; }
    IReadOnlyList<string> Render();
}

// =====================================================================
//  ConcreteProduct — конкретні документи
// =====================================================================
public sealed class VisitSummaryDocument : IAppointmentDocument
{
    private readonly DocumentContext _ctx;
    public VisitSummaryDocument(DocumentContext ctx) => _ctx = ctx;

    public DocumentType Type => DocumentType.VisitSummary;
    public string Title => "Виписка з медичної карти (результат прийому)";

    public IReadOnlyList<string> Render() => new[]
    {
        $"Пацієнт: {_ctx.Patient.FullName}",
        $"Лікар: {_ctx.Doctor.FullName} ({_ctx.Doctor.Specialization})",
        $"Дата прийому: {_ctx.Appointment.StartTime:dd.MM.yyyy HH:mm}",
        $"Діагноз: {_ctx.Appointment.Diagnosis}",
        $"План лікування: {_ctx.Appointment.TreatmentPlan}"
    };
}

public sealed class PaymentReceiptDocument : IAppointmentDocument
{
    private readonly DocumentContext _ctx;
    public PaymentReceiptDocument(DocumentContext ctx) => _ctx = ctx;

    public DocumentType Type => DocumentType.PaymentReceipt;
    public string Title => "Квитанція про оплату консультації";

    public IReadOnlyList<string> Render()
    {
        var a = _ctx.Appointment;
        var lines = new List<string>
        {
            $"Пацієнт: {_ctx.Patient.FullName}",
            $"Послуга: консультація ({_ctx.Doctor.Specialization}), {a.StartTime:dd.MM.yyyy HH:mm}",
            $"Базова вартість: {a.BasePrice:0.00} грн",
            $"Покриває страховка: {a.InsuranceCoverage:0.00} грн"
        };
        if (a.InsuranceCoverage > 0 && _ctx.Patient.Insurance != null)
            lines.Add($"Поліс: {_ctx.Patient.Insurance.PolicyNumber} ({_ctx.Patient.Insurance.CompanyName})");
        lines.Add($"До сплати пацієнтом: {a.PatientToPay:0.00} грн");
        return lines;
    }
}

public sealed class AttendanceCertificateDocument : IAppointmentDocument
{
    private readonly DocumentContext _ctx;
    public AttendanceCertificateDocument(DocumentContext ctx) => _ctx = ctx;

    public DocumentType Type => DocumentType.AttendanceCertificate;
    public string Title => "Довідка про відвідування лікаря";

    public IReadOnlyList<string> Render() => new[]
    {
        $"Видана: {_ctx.Patient.FullName}",
        $"у тому, що {_ctx.Appointment.StartTime:dd.MM.yyyy} з {_ctx.Appointment.StartTime:HH:mm} до {_ctx.Appointment.EndTime:HH:mm}",
        $"перебував(ла) на прийомі в лікаря {_ctx.Doctor.FullName} ({_ctx.Doctor.Specialization}).",
        "Довідка видана для пред'явлення за місцем вимоги."
    };
}

// =====================================================================
//  Creator — оголошує фабричний метод і містить спільну логіку,
//  яка працює лише з абстракцією IAppointmentDocument
// =====================================================================
public abstract class DocumentCreator
{
    /// <summary>Тип документа, який створює цей творець (ключ для вибору).</summary>
    public abstract DocumentType Type { get; }

    /// <summary>ФАБРИЧНИЙ МЕТОД — підкласи вирішують, який документ створити.</summary>
    protected abstract IAppointmentDocument CreateDocument(DocumentContext context);

    /// <summary>Бізнес-правила, без яких документ сформувати не можна.</summary>
    protected virtual void EnsureCanCreate(DocumentContext context) { }

    /// <summary>Спільний алгоритм: перевірка → створення через фабричний метод → результат.</summary>
    public GeneratedDocument Generate(DocumentContext context)
    {
        EnsureCanCreate(context);
        var document = CreateDocument(context);
        return new GeneratedDocument(context.Appointment.Id, document.Type, document.Title, DateTime.Now, document.Render());
    }
}

public record GeneratedDocument(string AppointmentId, DocumentType Type, string Title, DateTime GeneratedAt, IReadOnlyList<string> Lines);

// =====================================================================
//  ConcreteCreator — перевизначають фабричний метод
// =====================================================================
public sealed class VisitSummaryCreator : DocumentCreator
{
    public override DocumentType Type => DocumentType.VisitSummary;

    protected override void EnsureCanCreate(DocumentContext ctx)
    {
        if (ctx.Appointment.Status != AppointmentStatus.Completed)
            throw new ConflictException($"Виписка доступна лише для завершеного прийому. Поточний статус: {ctx.Appointment.Status}.");
    }

    protected override IAppointmentDocument CreateDocument(DocumentContext ctx) => new VisitSummaryDocument(ctx);
}

public sealed class PaymentReceiptCreator : DocumentCreator
{
    public override DocumentType Type => DocumentType.PaymentReceipt;

    protected override void EnsureCanCreate(DocumentContext ctx)
    {
        if (ctx.Appointment.Status == AppointmentStatus.Cancelled)
            throw new ConflictException("Для скасованого запису квитанція не формується.");
        if (ctx.Appointment.BasePrice <= 0)
            throw new ConflictException("Вартість ще не розраховано. Спочатку викличте POST /api/appointments/{id}/calculate-fee.");
    }

    protected override IAppointmentDocument CreateDocument(DocumentContext ctx) => new PaymentReceiptDocument(ctx);
}

public sealed class AttendanceCertificateCreator : DocumentCreator
{
    public override DocumentType Type => DocumentType.AttendanceCertificate;

    protected override void EnsureCanCreate(DocumentContext ctx)
    {
        if (ctx.Appointment.Status != AppointmentStatus.Completed)
            throw new ConflictException("Довідку про відвідування можна отримати лише після завершеного прийому.");
    }

    protected override IAppointmentDocument CreateDocument(DocumentContext ctx) => new AttendanceCertificateDocument(ctx);
}

// =====================================================================
//  Вибір творця за параметром запиту (усі творці приходять з DI)
// =====================================================================
public interface IDocumentCreatorResolver
{
    DocumentCreator Resolve(DocumentType type);
    IReadOnlyCollection<DocumentType> SupportedTypes { get; }
}

public class DocumentCreatorResolver : IDocumentCreatorResolver
{
    private readonly IReadOnlyDictionary<DocumentType, DocumentCreator> _creators;

    public DocumentCreatorResolver(IEnumerable<DocumentCreator> creators) =>
        _creators = creators.ToDictionary(c => c.Type);

    public IReadOnlyCollection<DocumentType> SupportedTypes => _creators.Keys.ToList();

    public DocumentCreator Resolve(DocumentType type) =>
        _creators.TryGetValue(type, out var creator)
            ? creator
            : throw new BadRequestException($"Документ типу '{type}' не підтримується.");
}
