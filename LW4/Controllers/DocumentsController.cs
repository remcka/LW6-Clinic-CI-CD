using LW4.Documents;
using LW4.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LW4.Controllers;

/// <summary>ЛР7, Завдання 3: документи по запису на прийом. Тип документа визначає, який творець (Factory Method) буде використано.</summary>
[ApiController]
[Route("api/appointments/{appointmentId}/documents")]
[Authorize]
[Produces("application/json")]
public class DocumentsController : ControllerBase
{
    private readonly IDocumentService _service;

    public DocumentsController(IDocumentService service) => _service = service;

    /// <summary>Перелік підтримуваних типів документів.</summary>
    [HttpGet("types")]
    public ActionResult<IEnumerable<string>> GetTypes(string appointmentId) =>
        Ok(_service.GetSupportedTypes().Select(t => t.ToString()));

    /// <summary>Сформувати документ: VisitSummary | PaymentReceipt | AttendanceCertificate.</summary>
    [HttpGet("{type}")]
    [ProducesResponseType(typeof(GeneratedDocument), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GeneratedDocument>> Generate(string appointmentId, DocumentType type) =>
        Ok(await _service.GenerateAsync(appointmentId, type));
}
