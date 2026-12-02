using AutoMapper;
using LW4.Dtos;
using LW4.Exceptions;
using LW4.Models;
using LW4.Repositories;

namespace LW4.Services;

public interface IDoctorService
{
    Task<List<DoctorResponseDto>> GetAllAsync();
    Task<DoctorResponseDto> GetByIdAsync(string id);
    Task<DoctorResponseDto> CreateAsync(CreateDoctorDto dto);
    Task<DoctorResponseDto> UpdateAsync(string id, UpdateDoctorDto dto);
    Task DeleteAsync(string id);
}

public class DoctorService : IDoctorService
{
    private readonly IDoctorRepository _doctors;
    private readonly IDoctorSlotRepository _slots;
    private readonly IMapper _mapper;

    public DoctorService(IDoctorRepository doctors, IDoctorSlotRepository slots, IMapper mapper)
    {
        _doctors = doctors;
        _slots = slots;
        _mapper = mapper;
    }

    public async Task<List<DoctorResponseDto>> GetAllAsync() =>
        _mapper.Map<List<DoctorResponseDto>>(await _doctors.GetAllAsync());

    public async Task<DoctorResponseDto> GetByIdAsync(string id)
    {
        var doctor = await _doctors.GetByIdAsync(id) ?? throw new NotFoundException("Лікаря", id);
        return _mapper.Map<DoctorResponseDto>(doctor);
    }

    public async Task<DoctorResponseDto> CreateAsync(CreateDoctorDto dto)
    {
        var doctor = _mapper.Map<Doctor>(dto);
        await _doctors.CreateAsync(doctor);
        return _mapper.Map<DoctorResponseDto>(doctor);
    }

    public async Task<DoctorResponseDto> UpdateAsync(string id, UpdateDoctorDto dto)
    {
        var existing = await _doctors.GetByIdAsync(id) ?? throw new NotFoundException("Лікаря", id);
        _mapper.Map(dto, existing);
        await _doctors.UpdateAsync(id, existing);
        return _mapper.Map<DoctorResponseDto>(existing);
    }

    public async Task DeleteAsync(string id)
    {
        _ = await _doctors.GetByIdAsync(id) ?? throw new NotFoundException("Лікаря", id);
        var futureSlots = (await _slots.GetByDoctorAsync(id)).Any(s => s.StartTime > DateTime.Now);
        if (futureSlots)
            throw new ConflictException("Неможливо видалити лікаря: у його календарі є майбутні заброньовані слоти. Спочатку деактивуйте лікаря (IsActive=false) або скасуйте записи.");
        await _doctors.DeleteAsync(id);
    }
}
