using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using PracticeManager.Staff.Application.Abstractions;

namespace PracticeManager.Staff.Api.Controllers;

/// <summary>Final practice assessments.</summary>
public sealed class AssessmentsController : StaffControllerBase
{
    private readonly IAssessmentService _service;

    public AssessmentsController(IAssessmentService service) => _service = service;

    /// <summary>Lists assessments.</summary>
    [HttpGet("api/v1/assessments")]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => Ok(await _service.ListAsync(GetPaging(), GetFilters(), cancellationToken));

    /// <summary>Gets a participant assessment or null.</summary>
    [HttpGet("api/v1/participants/{id:guid}/assessment")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => new JsonResult(await _service.GetAsync(id, cancellationToken));

    /// <summary>Creates or replaces a final assessment.</summary>
    [HttpPut("api/v1/participants/{id:guid}/assessment")]
    public async Task<IActionResult> Upsert(Guid id, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => Ok(await _service.UpsertAsync(id, body, cancellationToken));

    /// <summary>Deletes an assessment (admin only, before completion).</summary>
    [HttpDelete("api/v1/participants/{id:guid}/assessment")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
