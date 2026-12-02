using LW4.Dtos;
using LW4.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LW4.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class PatientsController : ControllerBase
{
    private readonly IPatientService _service;

    public PatientsController(IPatientService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<List<PatientResponseDto>>> GetAll() => Ok(await _service.GetAllAsync());

    [HttpGet("{id}")]
    public async Task<ActionResult<PatientResponseDto>> GetById(string id) => Ok(await _service.GetByIdAsync(id));

    [HttpGet("{id}/appointments")]
    public async Task<ActionResult<List<AppointmentResponseDto>>> GetAppointments(string id) =>
        Ok(await _service.GetAppointmentsAsync(id));

    [HttpPost]
    public async Task<ActionResult<PatientResponseDto>> Create(CreatePatientDto dto)
    {
        var created = await _service.CreateAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<PatientResponseDto>> Update(string id, UpdatePatientDto dto) =>
        Ok(await _service.UpdateAsync(id, dto));

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(string id)
    {
        await _service.DeleteAsync(id);
        return NoContent();
    }
}
