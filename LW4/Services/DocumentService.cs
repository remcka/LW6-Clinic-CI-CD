using LW4.Documents;
using LW4.Exceptions;
using LW4.Repositories;

namespace LW4.Services;

public interface IDocumentService
{
    Task<GeneratedDocument> GenerateAsync(string appointmentId, DocumentType type);
    IReadOnlyCollection<DocumentType> GetSupportedTypes();
}

/// <summary>
/// Клієнт фабричного методу: завантажує дані, за типом із запиту отримує творця
/// і працює лише з абстракцією DocumentCreator — конкретних класів документів не знає.
/// </summary>
public class DocumentService : IDocumentService
{
    private readonly IAppointmentRepository _appointments;
    private readonly IDoctorRepository _doctors;
    private readonly IPatientRepository _patients;
    private readonly IDocumentCreatorResolver _resolver;

    public DocumentService(IAppointmentRepository appointments, IDoctorRepository doctors,
        IPatientRepository patients, IDocumentCreatorResolver resolver)
    {
        _appointments = appointments;
        _doctors = doctors;
        _patients = patients;
        _resolver = resolver;
    }

    public IReadOnlyCollection<DocumentType> GetSupportedTypes() => _resolver.SupportedTypes;

    public async Task<GeneratedDocument> GenerateAsync(string appointmentId, DocumentType type)
    {
        var creator = _resolver.Resolve(type);

        var appointment = await _appointments.GetByIdAsync(appointmentId) ?? throw new NotFoundException("Запис", appointmentId);
        var doctor = await _doctors.GetByIdAsync(appointment.DoctorId) ?? throw new NotFoundException("Лікаря", appointment.DoctorId);
        var patient = await _patients.GetByIdAsync(appointment.PatientId) ?? throw new NotFoundException("Пацієнта", appointment.PatientId);

        return creator.Generate(new DocumentContext(appointment, doctor, patient));
    }
}
