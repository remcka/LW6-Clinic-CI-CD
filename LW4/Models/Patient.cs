using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace LW4.Models;

public class Patient : IEntity
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    /// <summary>Страхові дані пацієнта (null — поліса немає).</summary>
    public InsuranceInfo? Insurance { get; set; }
}

public class InsuranceInfo
{
    public string PolicyNumber { get; set; } = string.Empty;
    public string CompanyName { get; set; } = string.Empty;

    [BsonDateTimeOptions(Kind = DateTimeKind.Local)]
    public DateTime ValidUntil { get; set; }

    public bool IsValidOn(DateTime date) =>
        !string.IsNullOrWhiteSpace(PolicyNumber) && ValidUntil.Date >= date.Date;
}
