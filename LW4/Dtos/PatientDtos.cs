namespace LW4.Dtos;

public class InsuranceDto
{
    public string PolicyNumber { get; set; } = string.Empty;
    public string CompanyName { get; set; } = string.Empty;
    public DateTime ValidUntil { get; set; }
}

public class CreatePatientDto
{
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public InsuranceDto? Insurance { get; set; }
}

public class UpdatePatientDto : CreatePatientDto { }

public class PatientResponseDto
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public InsuranceDto? Insurance { get; set; }
    public bool HasValidInsurance { get; set; }
}
