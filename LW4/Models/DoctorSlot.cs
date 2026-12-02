using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace LW4.Models;

/// <summary>Заблокований 30-хвилинний слот у календарі лікаря.</summary>
public class DoctorSlot : IEntity
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    [BsonRepresentation(BsonType.ObjectId)]
    public string DoctorId { get; set; } = string.Empty;

    [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
    public DateTime StartTime { get; set; }

    [BsonRepresentation(BsonType.ObjectId)]
    public string AppointmentId { get; set; } = string.Empty;
}
