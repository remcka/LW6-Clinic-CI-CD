using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace LW4.Models;

public class Appointment : IEntity
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonRepresentation(BsonType.ObjectId)]
    public string DoctorId { get; set; } = string.Empty;

    [BsonRepresentation(BsonType.ObjectId)]
    public string PatientId { get; set; } = string.Empty;

    /// <summary>Спеціальність лікаря на момент запису (денормалізовано для перевірки правила "одна спеціальність на день").</summary>
    [BsonRepresentation(BsonType.String)]
    public DoctorSpecialization Specialization { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
    public DateTime StartTime { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
    public DateTime EndTime { get; set; }

    [BsonRepresentation(BsonType.String)]
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Scheduled;

    [BsonRepresentation(BsonType.Decimal128)]
    public decimal BasePrice { get; set; }

    [BsonRepresentation(BsonType.Decimal128)]
    public decimal InsuranceCoverage { get; set; }

    [BsonRepresentation(BsonType.Decimal128)]
    public decimal PatientToPay { get; set; }

    /// <summary>true — пацієнт зобов'язаний внести 100% передоплати (3+ NoShow за пів року).</summary>
    public bool RequiresFullPrepayment { get; set; }

    public string? Diagnosis { get; set; }
    public string? TreatmentPlan { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
    public DateTime? CancelledAt { get; set; }

    [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
