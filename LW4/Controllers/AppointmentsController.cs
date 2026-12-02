using LW4.Dtos;
using LW4.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LW4.Controllers;

/// <summary>
/// Контролер лише приймає DTO, викликає сервіс і повертає HTTP-результат.
/// Помилки бізнес-правил (400/404/409) формує ExceptionHandlingMiddleware.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class AppointmentsController : ControllerBase
{
    private readonly IAppointmentService _service;

    public AppointmentsController(IAppointmentService service) => _service = service;

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<List<AppointmentResponseDto>>> GetAll() => Ok(await _service.GetAllAsync());

    [HttpGet("{id}")]
    public async Task<ActionResult<AppointmentResponseDto>> GetById(string id) => Ok(await _service.GetByIdAsync(id));

    /// <summary>Бізнес-задача 1: запис на прийом (30-хв слот).</summary>
    [HttpPost("book")]
    [ProducesResponseType(typeof(AppointmentResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentResponseDto>> Book(BookAppointmentDto dto)
    {
        var created = await _service.BookAppointmentAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Бізнес-задача 2: розрахунок вартості з урахуванням страховки (80/20).</summary>
    [HttpPost("{id}/calculate-fee")]
    [ProducesResponseType(typeof(FeeCalculationResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FeeCalculationResponseDto>> CalculateFee(string id) =>
        Ok(await _service.CalculateFeeAsync(id));

    /// <summary>Бізнес-задача 3: завершення візиту (потрібні діагноз і план лікування). Лише Admin (лікар/реєстратура).</summary>
    [HttpPost("{id}/complete")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(AppointmentResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentResponseDto>> Complete(string id, CompleteVisitDto dto) =>
        Ok(await _service.CompleteVisitAsync(id, dto));

    /// <summary>Бізнес-задача 3: скасування пацієнтом. Пізніше ніж за 2 год до початку → NoShow.</summary>
    [HttpPost("{id}/cancel")]
    [ProducesResponseType(typeof(AppointmentResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentResponseDto>> Cancel(string id) =>
        Ok(await _service.CancelAppointmentAsync(id));

    /// <summary>Бізнес-задача 3: фіксація неявки після початку прийому. Лише Admin.</summary>
    [HttpPost("{id}/no-show")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(AppointmentResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentResponseDto>> MarkNoShow(string id) =>
        Ok(await _service.MarkNoShowAsync(id));

    /// <summary>LW5: статистика лікаря за місяць (середня ціна, виручка, % неявок). Лише Admin.</summary>
    [HttpGet("stats/doctor/{doctorId}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<DoctorStatsDto>> DoctorStats(string doctorId, [FromQuery] int year, [FromQuery] int month) =>
        Ok(await _service.GetDoctorStatsAsync(doctorId, year, month));

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<AppointmentResponseDto>> Update(string id, UpdateAppointmentDto dto) =>
        Ok(await _service.UpdateAsync(id, dto));

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(string id)
    {
        await _service.DeleteAsync(id);
        return NoContent();
    }
}
