using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Application.Json;

namespace PracticeManager.Staff.Api.Controllers;

/// <summary>Generic CRUD for reference data and college settings.</summary>
public sealed class ReferenceController : StaffControllerBase
{
    private readonly IReferenceService _service;

    public ReferenceController(IReferenceService service) => _service = service;

    /// <summary>Lists records of a reference entity.</summary>
    [HttpGet("api/v1/{entity}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(string entity, CancellationToken cancellationToken)
        => Ok(await _service.ListAsync(entity, GetPaging(), GetFilters(), cancellationToken));

    /// <summary>Gets one record of a reference entity.</summary>
    [HttpGet("api/v1/{entity}/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(string entity, Guid id, CancellationToken cancellationToken)
        => Ok(await _service.GetAsync(entity, id, cancellationToken));

    /// <summary>Creates a reference record (admin only).</summary>
    [HttpPost("api/v1/{entity}")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(string entity, [FromBody] JsonElement body, CancellationToken cancellationToken)
    {
        var created = await _service.CreateAsync(entity, body, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Updates a reference record (admin only).</summary>
    [HttpPatch("api/v1/{entity}/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(string entity, Guid id, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => Ok(await _service.UpdateAsync(entity, id, body, cancellationToken));

    /// <summary>Deletes a reference record (admin only).</summary>
    [HttpDelete("api/v1/{entity}/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(string entity, Guid id, CancellationToken cancellationToken)
    {
        await _service.DeleteAsync(entity, id, cancellationToken);
        return NoContent();
    }

    /// <summary>Reads college settings.</summary>
    [HttpGet("api/v1/settings/college")]
    public async Task<IActionResult> GetCollege(CancellationToken cancellationToken)
        => Ok(await _service.GetCollegeSettingsAsync(cancellationToken));

    /// <summary>Updates college settings (admin only).</summary>
    [HttpPatch("api/v1/settings/college")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateCollege([FromBody] JsonElement body, CancellationToken cancellationToken)
        => Ok(await _service.UpdateCollegeSettingsAsync(body, cancellationToken));

    /// <summary>Lists contracts of an organization.</summary>
    [HttpGet("api/v1/organizations/{id:guid}/contracts")]
    public async Task<IActionResult> OrganizationContracts(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.GetContextAsync("organizations", id, cancellationToken));

    /// <summary>Lists practices led by a teacher.</summary>
    [HttpGet("api/v1/teachers/{id:guid}/practices")]
    public async Task<IActionResult> TeacherPractices(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.GetContextAsync("teachers", id, cancellationToken));

    /// <summary>Lists practices a student participates in.</summary>
    [HttpGet("api/v1/students/{id:guid}/practices")]
    public async Task<IActionResult> StudentPractices(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.GetContextAsync("students", id, cancellationToken));

    /// <summary>Lists students in a group.</summary>
    [HttpGet("api/v1/groups/{id:guid}/students")]
    public async Task<IActionResult> GroupStudents(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.GetGroupStudentsAsync(id, cancellationToken));

    /// <summary>Moves students into a group.</summary>
    [HttpPost("api/v1/groups/{id:guid}/students")]
    public async Task<IActionResult> AddGroupStudents(Guid id, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => Ok(await _service.AddGroupStudentsAsync(id, JsonMapper.GuidList(body, "studentIds"), cancellationToken));

    /// <summary>Removes a student from a group when allowed.</summary>
    [HttpDelete("api/v1/groups/{id:guid}/students/{studentId:guid}")]
    public async Task<IActionResult> RemoveGroupStudent(Guid id, Guid studentId, CancellationToken cancellationToken)
    {
        await _service.RemoveGroupStudentAsync(id, studentId, cancellationToken);
        return NoContent();
    }
}