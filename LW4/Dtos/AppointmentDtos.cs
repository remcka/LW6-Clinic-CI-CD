using LW4.Models;

namespace LW4.Dtos;

/// <summary>Бізнес-задача 1: запис на прийом.</summary>
public class BookAppointmentDto
{
    public string DoctorId { get; set; } = string.Empty;
    public string PatientId { get; set; } = string.Empty;
    /// <summary>Початок 30-хвилинного слоту (хв = 00 або 30), час клініки.</summary>
    public DateTime StartTime { get; set; }
    /// <summary>Пацієнт погоджується внести 100% передоплати (обов'язково при 3+ NoShow за 6 міс.).</summary>
    public bool FullPrepayment { get; set; }
}

/// <summary>Бізнес-задача 3: завершення візиту.</summary>
public class CompleteVisitDto
{
    public string Diagnosis { get; set; } = string.Empty;
    public string TreatmentPlan { get; set; } = string.Empty;
}

/// <summary>Оновлення записів (CRUD, лише Admin).</summary>
public class UpdateAppointmentDto
{
    public string? Diagnosis { get; set; }
    public string? TreatmentPlan { get; set; }
}

/// <summary>Результат бізнес-задачі 2: розрахунок вартості зі страховкою.</summary>
public class FeeCalculationResponseDto
{
    public string AppointmentId { get; set; } = string.Empty;
    public decimal BasePrice { get; set; }
    public bool HasValidInsurance { get; set; }
    public string? PolicyNumber { get; set; }
    public decimal InsuranceCoverage { get; set; }
    public decimal PatientToPay { get; set; }
    public bool RequiresFullPrepayment { get; set; }
}

public class AppointmentResponseDto
{
    public string Id { get; set; } = string.Empty;
    public string DoctorId { get; set; } = string.Empty;
    public string PatientId { get; set; } = string.Empty;
    public DoctorSpecialization Specialization { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public AppointmentStatus Status { get; set; }
    public decimal BasePrice { get; set; }
    public decimal InsuranceCoverage { get; set; }
    public decimal PatientToPay { get; set; }
    public bool RequiresFullPrepayment { get; set; }
    public string? Diagnosis { get; set; }
    public string? TreatmentPlan { get; set; }
    public DateTime? CancelledAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>LW5: зведена статистика лікаря.</summary>
public class DoctorStatsDto
{
    public string DoctorId { get; set; } = string.Empty;
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal AverageConsultationPrice { get; set; }
    public decimal MonthlyRevenue { get; set; }
    public double NoShowRatePercent { get; set; }
}
