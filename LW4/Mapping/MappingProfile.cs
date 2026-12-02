using AutoMapper;
using LW4.Dtos;
using LW4.Models;

namespace LW4.Mapping;

public class MappingProfile : Profile
{
    public MappingProfile()
    {
        // Doctor
        CreateMap<CreateDoctorDto, Doctor>().ForMember(d => d.Id, o => o.Ignore());
        CreateMap<UpdateDoctorDto, Doctor>().ForMember(d => d.Id, o => o.Ignore());
        CreateMap<Doctor, DoctorResponseDto>();

        // Patient
        CreateMap<InsuranceDto, InsuranceInfo>().ReverseMap();
        CreateMap<CreatePatientDto, Patient>().ForMember(d => d.Id, o => o.Ignore());
        CreateMap<UpdatePatientDto, Patient>().ForMember(d => d.Id, o => o.Ignore());
        CreateMap<Patient, PatientResponseDto>()
            .ForMember(d => d.HasValidInsurance,
                o => o.MapFrom(s => s.Insurance != null && s.Insurance.IsValidOn(DateTime.Today)));

        // Appointment
        CreateMap<Appointment, AppointmentResponseDto>();
        CreateMap<Appointment, FeeCalculationResponseDto>()
            .ForMember(d => d.AppointmentId, o => o.MapFrom(s => s.Id))
            .ForMember(d => d.HasValidInsurance, o => o.MapFrom(s => s.InsuranceCoverage > 0))
            .ForMember(d => d.PolicyNumber, o => o.Ignore());

        // User
        CreateMap<User, UserResponseDto>();
        CreateMap<RegisterDto, User>()
            .ForMember(d => d.Id, o => o.Ignore())
            .ForMember(d => d.PasswordHash, o => o.Ignore())
            .ForMember(d => d.Role, o => o.Ignore())
            .ForMember(d => d.RefreshToken, o => o.Ignore())
            .ForMember(d => d.RefreshTokenExpiresAt, o => o.Ignore())
            .ForMember(d => d.CreatedAt, o => o.Ignore());
    }
}
