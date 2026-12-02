namespace LW4.Models;

/// <summary>Спільний контракт для всіх документів MongoDB (потрібен generic-репозиторію).</summary>
public interface IEntity
{
    string Id { get; set; }
}
