using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Application.Json;

namespace PracticeManager.Staff.Api.Controllers;

/// <summary>Practices, stages and participants.</summary>
public sealed class PracticesController : StaffControllerBase
{
    private readonly IPracticeService _service;

    public PracticesController(IPracticeService service) => _service = service;

    /// <summary>Lists practices with filters.</summary>
    [HttpGet("api/v1/practices")]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => Ok(await _service.ListAsync(GetPaging(), GetFilters(), cancellationToken));

    /// <summary>Creates a practice manually or from a curriculum row.</summary>
    [HttpPost("api/v1/practices")]
    public async Task<IActionResult> Create([FromBody] JsonElement body, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await _service.CreateAsync(body, cancellationToken));

    /// <summary>Gets practice detail with stages, counts and readiness.</summary>
    [HttpGet("api/v1/practices/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.GetAsync(id, cancellationToken));

    /// <summary>Updates practice header fields.</summary>
    [HttpPatch("api/v1/practices/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => Ok(await _service.UpdateAsync(id, body, cancellationToken));

    /// <summary>Deletes a draft practice without participants.</summary>
    [HttpDelete("api/v1/practices/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Transitions a practice status.</summary>
    [HttpPost("api/v1/practices/{id:guid}/status")]
    public async Task<IActionResult> ChangeStatus(Guid id, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => Ok(await _service.ChangeStatusAsync(id, JsonMapper.String(body, "status"), cancellationToken));

    /// <summary>Lists practice participants.</summary>
    [HttpGet("api/v1/practices/{id:guid}/participants")]
    public async Task<IActionResult> ListParticipants(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.ListParticipantsAsync(id, GetPaging(), cancellationToken));

    /// <summary>Adds students from the practice group as participants.</summary>
    [HttpPost("api/v1/practices/{id:guid}/participants")]
    public async Task<IActionResult> AddParticipants(Guid id, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await _service.AddParticipantsAsync(id,
            JsonMapper.GuidList(body, "studentIds"), OptionalGuid(body, "organizationId"), cancellationToken));

    /// <summary>Removes a participant when no documents or assessment exist.</summary>
    [HttpDelete("api/v1/practices/{id:guid}/participants/{participantId:guid}")]
    public async Task<IActionResult> DeleteParticipant(Guid id, Guid participantId, CancellationToken cancellationToken)
    {
        await _service.DeleteParticipantAsync(id, participantId, cancellationToken);
        return NoContent();
    }

    /// <summary>Gets the full participant card.</summary>
    [HttpGet("api/v1/participants/{id:guid}")]
    public async Task<IActionResult> GetParticipant(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.GetParticipantAsync(id, cancellationToken));

    /// <summary>Updates participant organization, supervisors or status.</summary>
    [HttpPatch("api/v1/participants/{id:guid}")]
    public async Task<IActionResult> UpdateParticipant(Guid id, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => Ok(await _service.UpdateParticipantAsync(id, body, cancellationToken));

    /// <summary>Lists tasks of a participant.</summary>
    [HttpGet("api/v1/participants/{id:guid}/tasks")]
    public async Task<IActionResult> ParticipantTasks(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.GetParticipantTasksAsync(id, cancellationToken));

    /// <summary>Lists diary entries of a participant (read-only for staff).</summary>
    [HttpGet("api/v1/participants/{id:guid}/diary")]
    public async Task<IActionResult> ParticipantDiary(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.GetParticipantDiaryAsync(id, cancellationToken));

    /// <summary>Lists practice stages.</summary>
    [HttpGet("api/v1/practices/{id:guid}/stages")]
    public async Task<IActionResult> GetStages(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.GetStagesAsync(id, cancellationToken));

    /// <summary>Adds a practice stage.</summary>
    [HttpPost("api/v1/practices/{id:guid}/stages")]
    public async Task<IActionResult> AddStage(Guid id, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await _service.AddStageAsync(id, body, cancellationToken));

    /// <summary>Updates a practice stage.</summary>
    [HttpPatch("api/v1/practices/{id:guid}/stages/{stageId:guid}")]
    public async Task<IActionResult> UpdateStage(Guid id, Guid stageId, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => Ok(await _service.UpdateStageAsync(id, stageId, body, cancellationToken));

    /// <summary>Deletes a practice stage.</summary>
    [HttpDelete("api/v1/practices/{id:guid}/stages/{stageId:guid}")]
    public async Task<IActionResult> DeleteStage(Guid id, Guid stageId, CancellationToken cancellationToken)
    {
        await _service.DeleteStageAsync(id, stageId, cancellationToken);
        return NoContent();
    }

    /// <summary>Lists groups assigned to a practice.</summary>
    [HttpGet("api/v1/practices/{id:guid}/groups")]
    public async Task<IActionResult> GetPracticeGroups(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.GetPracticeGroupsAsync(id, cancellationToken));

    /// <summary>Adds groups to a practice.</summary>
    [HttpPost("api/v1/practices/{id:guid}/groups")]
    public async Task<IActionResult> AddPracticeGroups(Guid id, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => Ok(await _service.AddPracticeGroupsAsync(id, JsonMapper.GuidList(body, "groupIds"), cancellationToken));

    /// <summary>Removes a group from a practice.</summary>
    [HttpDelete("api/v1/practices/{id:guid}/groups/{groupId:guid}")]
    public async Task<IActionResult> RemovePracticeGroup(Guid id, Guid groupId, CancellationToken cancellationToken)
    {
        await _service.RemovePracticeGroupAsync(id, groupId, cancellationToken);
        return NoContent();
    }

    /// <summary>Lists groups assigned to a stage.</summary>
    [HttpGet("api/v1/stages/{stageId:guid}/groups")]
    public async Task<IActionResult> GetStageGroups(Guid stageId, CancellationToken cancellationToken)
        => Ok(await _service.GetStageGroupsAsync(stageId, cancellationToken));

    /// <summary>Adds groups to a stage.</summary>
    [HttpPost("api/v1/stages/{stageId:guid}/groups")]
    public async Task<IActionResult> AddStageGroups(Guid stageId, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => Ok(await _service.AddStageGroupsAsync(stageId, JsonMapper.GuidList(body, "groupIds"), cancellationToken));

    /// <summary>Removes a group from a stage.</summary>
    [HttpDelete("api/v1/stages/{stageId:guid}/groups/{groupId:guid}")]
    public async Task<IActionResult> RemoveStageGroup(Guid stageId, Guid groupId, CancellationToken cancellationToken)
    {
        await _service.RemoveStageGroupAsync(stageId, groupId, cancellationToken);
        return NoContent();
    }

    /// <summary>Lists students assigned to a stage.</summary>
    [HttpGet("api/v1/stages/{stageId:guid}/participants")]
    public async Task<IActionResult> GetStageParticipants(Guid stageId, CancellationToken cancellationToken)
        => Ok(await _service.GetStageParticipantsAsync(stageId, cancellationToken));

    /// <summary>Adds individual students to a stage.</summary>
    [HttpPost("api/v1/stages/{stageId:guid}/participants")]
    public async Task<IActionResult> AddStageParticipants(Guid stageId, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => Ok(await _service.AddStageParticipantsAsync(stageId,
            JsonMapper.GuidList(body, "participantIds"), JsonMapper.GuidList(body, "studentIds"), cancellationToken));

    /// <summary>Removes a student from a stage.</summary>
    [HttpDelete("api/v1/stages/{stageId:guid}/participants/{participantId:guid}")]
    public async Task<IActionResult> RemoveStageParticipant(Guid stageId, Guid participantId, CancellationToken cancellationToken)
    {
        await _service.RemoveStageParticipantAsync(stageId, participantId, cancellationToken);
        return NoContent();
    }

    /// <summary>Completes or reopens a participant stage.</summary>
    [HttpPatch("api/v1/participants/{id:guid}/stages/{stageId:guid}")]
    public async Task<IActionResult> SetParticipantStage(Guid id, Guid stageId, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => Ok(await _service.SetParticipantStageAsync(id, stageId, JsonMapper.String(body, "status"), cancellationToken));

    /// <summary>Reports missing organizations, contracts, supervisors and documents.</summary>
    [HttpGet("api/v1/practices/{id:guid}/readiness")]
    public async Task<IActionResult> Readiness(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.GetReadinessAsync(id, cancellationToken));

    /// <summary>Lists contracts linked to a practice.</summary>
    [HttpGet("api/v1/practices/{id:guid}/contracts")]
    public async Task<IActionResult> ListContracts(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.ListContractsAsync(id, GetPaging(), cancellationToken));

    /// <summary>Links a contract to a practice.</summary>
    [HttpPost("api/v1/practices/{id:guid}/contracts")]
    public async Task<IActionResult> LinkContract(Guid id, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created, await _service.LinkContractAsync(id, JsonMapper.Guid(body, "contractId"), cancellationToken));

    /// <summary>Unlinks a contract from a practice.</summary>
    [HttpDelete("api/v1/practices/{id:guid}/contracts/{contractId:guid}")]
    public async Task<IActionResult> UnlinkContract(Guid id, Guid contractId, CancellationToken cancellationToken)
    {
        await _service.UnlinkContractAsync(id, contractId, cancellationToken);
        return NoContent();
    }

    private static Guid? OptionalGuid(JsonElement body, string name)
        => body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var value)
           && Guid.TryParse(value.GetString(), out var id) && id != Guid.Empty ? id : null;
}
