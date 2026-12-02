using LW4.Models;

namespace LW4.Dtos;

public class CreateDoctorDto
{
    public string FullName { get; set; } = string.Empty;
    public DoctorSpecialization Specialization { get; set; }
    public decimal ConsultationFee { get; set; }
    public int ShiftStartHour { get; set; } = 9;
    public int ShiftEndHour { get; set; } = 17;
    public List<DayOfWeek> WorkingDays { get; set; } = new()
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday
    };
    public bool IsActive { get; set; } = true;
}

public class UpdateDoctorDto : CreateDoctorDto { }

public class DoctorResponseDto
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public DoctorSpecialization Specialization { get; set; }
    public decimal ConsultationFee { get; set; }
    public int ShiftStartHour { get; set; }
    public int ShiftEndHour { get; set; }
    public List<DayOfWeek> WorkingDays { get; set; } = new();
    public bool IsActive { get; set; }
}
