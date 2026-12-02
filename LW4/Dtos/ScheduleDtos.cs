namespace LW4.Dtos;

/// <summary>Розклад у «flyweight-форматі»: шаблони передаються один раз, слоти лише посилаються на них за ключем.</summary>
public class ScheduleResponseDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public List<SlotTemplateDto> Templates { get; set; } = new();
    public List<ScheduleDoctorDto> Doctors { get; set; } = new();
    public List<ScheduleSlotDto> Slots { get; set; } = new();
    public FlyweightStatsDto Stats { get; set; } = new();
}

public class SlotTemplateDto
{
    public string Key { get; set; } = string.Empty;
    public string Specialization { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public decimal Fee { get; set; }
    public string Room { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public string Preparation { get; set; } = string.Empty;
}

public class ScheduleDoctorDto
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string TemplateKey { get; set; } = string.Empty;
}

public class ScheduleSlotDto
{
    public string DoctorId { get; set; } = string.Empty;
    public DateTime Start { get; set; }
    public bool Booked { get; set; }
    public string TemplateKey { get; set; } = string.Empty;
}

public class FlyweightStatsDto
{
    public int Slots { get; set; }
    public int TemplatesUsed { get; set; }
    public int TemplatesInFactoryCache { get; set; }
    public long FactoryRequests { get; set; }
    public long FactoryCacheHits { get; set; }
    public long EstimatedBytesWithoutFlyweight { get; set; }
    public long EstimatedBytesWithFlyweight { get; set; }
    public double MemorySavedPercent { get; set; }
}
