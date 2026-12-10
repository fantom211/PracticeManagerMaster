using Microsoft.AspNetCore.Mvc;
using PracticeManager.Staff.Application.Services;

namespace PracticeManager.Staff.Api.Controllers;

/// <summary>Stage planning and document requirements.</summary>
public sealed class AcademicPlanningController(AcademicPlanningService service) : StaffControllerBase
{
    [HttpGet("api/v1/practice-types/{id:guid}/document-requirements")]
    public async Task<IActionResult> Requirements(Guid id, CancellationToken ct) => Ok(await service.RequirementsAsync(id, ct));
    [HttpPut("api/v1/practice-types/{id:guid}/document-requirements")]
    public async Task<IActionResult> SetRequirements(Guid id, RequirementsInput input, CancellationToken ct) => Ok(await service.SetRequirementsAsync(id, input, ct));
    [HttpPost("api/v1/practice-types/{id:guid}/document-requirements")]
    public async Task<IActionResult> AddRequirement(Guid id, AddRequirementInput input, CancellationToken ct) => Ok(await service.AddRequirementAsync(id, input, ct));
    [HttpGet("api/v1/practices/{id:guid}/document-requirements")]
    public async Task<IActionResult> PracticeRequirements(Guid id, CancellationToken ct) => Ok(await service.PracticeRequirementsAsync(id, ct));
    [HttpPost("api/v1/practices/{id:guid}/stages/{stageId:guid}/document-requirements")]
    public async Task<IActionResult> AddPracticeRequirement(Guid id, Guid stageId, AddRequirementInput input, CancellationToken ct) => Ok(await service.AddPracticeRequirementAsync(id, stageId, input, ct));
    [HttpDelete("api/v1/practices/{id:guid}/stages/{stageId:guid}/document-requirements/{requirementId:guid}")]
    public async Task<IActionResult> RemovePracticeRequirement(Guid id, Guid stageId, Guid requirementId, CancellationToken ct) => Ok(await service.RemovePracticeRequirementAsync(id, stageId, requirementId, ct));
    [HttpPut("api/v1/practices/{id:guid}/stages")]
    public async Task<IActionResult> Stages(Guid id, StagesInput input, CancellationToken ct) => Ok(await service.SetStagesAsync(id, input, ct));
}
