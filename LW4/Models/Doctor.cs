using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace LW4.Models;

public class Doctor : IEntity
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    [BsonRepresentation(BsonType.String)]
    public DoctorSpecialization Specialization { get; set; }

    [BsonRepresentation(BsonType.Decimal128)]
    public decimal ConsultationFee { get; set; }

    public int ShiftStartHour { get; set; } = 9;
    public int ShiftEndHour { get; set; } = 17;

    /// <summary>Робочі дні лікаря (за замовчуванням Пн–Пт).</summary>
    public List<DayOfWeek> WorkingDays { get; set; } = new()
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday
    };

    public bool IsActive { get; set; } = true;
}
