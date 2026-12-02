using AutoMapper;
using LW4.Dtos;
using LW4.Exceptions;
using LW4.Models;
using LW4.Repositories;

namespace LW4.Services;

public interface IPatientService
{
    Task<List<PatientResponseDto>> GetAllAsync();
    Task<PatientResponseDto> GetByIdAsync(string id);
    Task<PatientResponseDto> CreateAsync(CreatePatientDto dto);
    Task<PatientResponseDto> UpdateAsync(string id, UpdatePatientDto dto);
    Task DeleteAsync(string id);
    Task<List<AppointmentResponseDto>> GetAppointmentsAsync(string id);
}

public class PatientService : IPatientService
{
    private readonly IPatientRepository _patients;
    private readonly IAppointmentRepository _appointments;
    private readonly IMapper _mapper;

    public PatientService(IPatientRepository patients, IAppointmentRepository appointments, IMapper mapper)
    {
        _patients = patients;
        _appointments = appointments;
        _mapper = mapper;
    }

    public async Task<List<PatientResponseDto>> GetAllAsync() =>
        _mapper.Map<List<PatientResponseDto>>(await _patients.GetAllAsync());

    public async Task<PatientResponseDto> GetByIdAsync(string id)
    {
        var p = await _patients.GetByIdAsync(id) ?? throw new NotFoundException("Пацієнта", id);
        return _mapper.Map<PatientResponseDto>(p);
    }

    public async Task<PatientResponseDto> CreateAsync(CreatePatientDto dto)
    {
        var patient = _mapper.Map<Patient>(dto);
        await _patients.CreateAsync(patient);
        return _mapper.Map<PatientResponseDto>(patient);
    }

    public async Task<PatientResponseDto> UpdateAsync(string id, UpdatePatientDto dto)
    {
        var existing = await _patients.GetByIdAsync(id) ?? throw new NotFoundException("Пацієнта", id);
        _mapper.Map(dto, existing);
        await _patients.UpdateAsync(id, existing);
        return _mapper.Map<PatientResponseDto>(existing);
    }

    public async Task DeleteAsync(string id)
    {
        _ = await _patients.GetByIdAsync(id) ?? throw new NotFoundException("Пацієнта", id);
        var hasActive = (await _appointments.GetByPatientAsync(id)).Any(a => a.Status == AppointmentStatus.Scheduled);
        if (hasActive)
            throw new ConflictException("Неможливо видалити пацієнта: у нього є активні (Scheduled) записи.");
        await _patients.DeleteAsync(id);
    }

    public async Task<List<AppointmentResponseDto>> GetAppointmentsAsync(string id)
    {
        _ = await _patients.GetByIdAsync(id) ?? throw new NotFoundException("Пацієнта", id);
        return _mapper.Map<List<AppointmentResponseDto>>(await _appointments.GetByPatientAsync(id));
    }
}
