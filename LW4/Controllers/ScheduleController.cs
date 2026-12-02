using LW4.Dtos;
using LW4.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LW4.Controllers;

/// <summary>ЛР8, Завдання 3: розклад вільних/зайнятих слотів лікарів (патерн Flyweight).</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class ScheduleController : ControllerBase
{
    private readonly IScheduleService _service;

    public ScheduleController(IScheduleService service) => _service = service;

    /// <summary>Сітка 30-хв слотів на період. Шаблони прийомів передаються один раз, слоти посилаються на них за ключем.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ScheduleResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ScheduleResponseDto>> Get([FromQuery] DateTime? from, [FromQuery] int days = 7, [FromQuery] string? doctorId = null) =>
        Ok(await _service.GetScheduleAsync(from ?? DateTime.Today, days, doctorId));

    /// <summary>Вміст кешу фабрики флайвейтів (живе весь час роботи API).</summary>
    [HttpGet("templates")]
    public ActionResult<IEnumerable<SlotTemplateDto>> GetTemplates() =>
        Ok(_service.GetCachedTemplates().Select(ScheduleService.ToDto));
}
