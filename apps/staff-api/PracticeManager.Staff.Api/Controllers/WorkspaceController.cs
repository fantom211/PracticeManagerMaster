using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Application.Json;
using PracticeManager.Staff.Application.Services;
using PracticeManager.Staff.Domain.Entities;
using PracticeManager.Staff.Domain.Enums;

namespace PracticeManager.Staff.Api.Controllers;

/// <summary>
/// BFF contract used by the unified staff interface. It keeps the polished UI
/// working against the real shared database instead of the old mock store.
/// </summary>
public sealed class WorkspaceController(
    IAppDbContext db,
    ICurrentUser user,
    IDocumentService documents,
    IDocumentTemplateService templates,
    AcademicPlanningService academic,
    IFileStorage storage,
    TimeProvider clock) : StaffControllerBase
{
    private IQueryable<Practice> ScopedPractices()
        => user.IsAdmin ? db.Practices : db.Practices.Where(p => p.TeacherId == user.TeacherId);

    [HttpGet("api/v1/workspace")]
    public async Task<IActionResult> Workspace(CancellationToken ct)
    {
        var data = await BuildWorkspaceAsync(ct);
        return Ok(data);
    }

    [HttpGet("api/v1/lookups")]
    public async Task<IActionResult> Lookups(CancellationToken ct)
    {
        var data = await BuildWorkspaceAsync(ct);
        return Ok(new Dictionary<string, object>
        {
            ["groups"] = data.Groups,
            ["students"] = data.Students,
            ["teachers"] = data.Teachers,
            ["specialties"] = await db.Specialties.AsNoTracking().ToListAsync(ct),
            ["practice-types"] = data.PracticeTypes,
            ["document-types"] = data.DocumentTypes,
            ["professional-modules"] = await db.ProfessionalModules.AsNoTracking().ToListAsync(ct),
            ["organizations"] = await db.Organizations.AsNoTracking().ToListAsync(ct),
            ["curriculum-practices"] = await db.CurriculumPractices.AsNoTracking().ToListAsync(ct),
            ["practices"] = data.Practices,
            ["participants"] = data.Participants
        });
    }

    [HttpGet("api/v1/dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var data = await BuildWorkspaceAsync(ct);
        var activeStages = data.Stages.Where(s => s.Status == "inProgress").ToList();
        var practices = activeStages.Select(stage => new
        {
            stage.Id,
            stage.PracticeId,
            Name = $"{stage.Code} · {stage.PracticeName}",
            startDate = stage.PlannedStart,
            endDate = stage.PlannedEnd,
            groupId = stage.GroupId,
            stage.Status
        }).ToList();
        var reviewQueue = data.Documents.Where(d => d.Status == "submitted").ToList();
        var documents = data.Documents;
        var participants = data.Participants;
        var deadlines = documents
            .Where(d => d.DueDate != null && d.Status is not ("accepted" or "submitted") && d.StageStatus != "completed")
            .OrderBy(d => d.DueDate)
            .ToList();
        return Ok(new
        {
            practices,
            participants = participants.Select(p => p.StudentId).Distinct().Count(),
            reviewQueue,
            returned = documents.Count(d => d.Status == "returned"),
            missingPlacements = participants.Where(p => p.OrganizationId == null).ToList(),
            deadlines
        });
    }

    [HttpPost("api/v1/stage-periods/{id:guid}/lifecycle")]
    public async Task<IActionResult> Lifecycle(Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        var stage = await db.PracticeStages.FirstOrDefaultAsync(s => s.Id == id && !s.IsArchived, ct)
                    ?? throw Errors.NotFound("Этап не найден");
        var practice = await ScopedPractices().FirstOrDefaultAsync(p => p.Id == stage.PracticeId, ct)
                        ?? throw Errors.Forbidden("Практика недоступна");
        var action = JsonMapper.String(body, "action");
        var rows = await db.ParticipantStages.Where(s => s.StageId == id).ToListAsync(ct);
        var participants = await db.PracticeParticipants.Where(p => p.PracticeId == practice.Id).ToListAsync(ct);
        if (rows.Count == 0)
        {
            foreach (var participant in participants)
            {
                var row = new ParticipantStage
                {
                    Id = Guid.NewGuid(), ParticipantId = participant.Id, StageId = id
                };
                rows.Add(row);
                db.ParticipantStages.Add(row);
            }
        }
        var stageParticipantIds = rows.Select(r => r.ParticipantId).ToHashSet();
        var stageParticipants = participants.Where(p => stageParticipantIds.Contains(p.Id)).ToList();
        var now = clock.GetUtcNow();
        switch (action)
        {
            case "start":
            case "requestCompletion":
            case "decline":
                foreach (var row in rows) { row.Status = StageStatus.inProgress; row.CompletedAt = null; }
                foreach (var participant in stageParticipants)
                {
                    participant.CurrentStageId = id;
                    if (participant.Status is ParticipantStatus.assigned or ParticipantStatus.notStarted)
                        participant.Status = ParticipantStatus.inProgress;
                }
                break;
            case "complete":
                foreach (var row in rows)
                {
                    row.Status = StageStatus.completed;
                    row.CompletedAt ??= now;
                    row.CompletedHours = stage.PlannedHours ?? row.CompletedHours;
                }
                var otherStageIds = await db.PracticeStages.AsNoTracking()
                    .Where(s => s.PracticeId == practice.Id && !s.IsArchived && s.Id != id)
                    .Select(s => s.Id)
                    .ToListAsync(ct);
                foreach (var participant in stageParticipants)
                {
                    var completedStageIds = otherStageIds.Count == 0
                        ? new List<Guid>()
                        : await db.ParticipantStages.AsNoTracking()
                            .Where(s => s.ParticipantId == participant.Id
                                && otherStageIds.Contains(s.StageId)
                                && s.Status == StageStatus.completed)
                            .Select(s => s.StageId)
                            .Distinct()
                            .ToListAsync(ct);
                    if (otherStageIds.All(stageId => completedStageIds.Contains(stageId)))
                        participant.Status = ParticipantStatus.completed;
                    if (participant.CurrentStageId == id) participant.CurrentStageId = null;
                }
                break;
            default:
                throw Errors.BadRequest("Неизвестное действие этапа");
        }
        await db.SaveChangesAsync(ct);
        return Ok(new
        {
            stage.Id,
            stage.PracticeId,
            stage.Code,
            stage.Order,
            stage.Name,
            stage.PlannedStart,
            stage.PlannedEnd,
            stage.PlannedHours,
            status = action == "complete" ? "completed" : "inProgress",
            completionRequestedAt = action == "requestCompletion" ? now : (DateTimeOffset?)null
        });
    }

    [HttpPost("api/v1/stage-periods/{id:guid}/requirements")]
    public async Task<IActionResult> AddRequirement(Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        var stage = await db.PracticeStages.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct)
                    ?? throw Errors.NotFound("Этап не найден");
        var name = JsonMapper.String(body, "name", string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name)) throw Errors.BadRequest("Введите название документа");
        var isRequired = !body.TryGetProperty("isRequired", out var required) || required.ValueKind != JsonValueKind.False;
        var result = await academic.AddPracticeRequirementAsync(stage.PracticeId, id,
            new AddRequirementInput(name, isRequired, 1, stage.Order), ct);
        return Ok(result);
    }

    [HttpDelete("api/v1/stage-periods/{id:guid}/requirements/{requirementId:guid}")]
    public async Task<IActionResult> RemoveRequirement(Guid id, Guid requirementId, CancellationToken ct)
    {
        var stage = await db.PracticeStages.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct)
                    ?? throw Errors.NotFound("Этап не найден");
        await academic.RemovePracticeRequirementAsync(stage.PracticeId, id, requirementId, ct);
        return NoContent();
    }

    [HttpPost("api/v1/document-batches")]
    public async Task<IActionResult> DocumentBatch([FromBody] JsonElement body, CancellationToken ct)
    {
        var decision = JsonMapper.String(body, "decision");
        if (decision is not ("accept" or "return"))
            throw Errors.BadRequest("Некорректное решение по документам");
        var comment = body.TryGetProperty("comment", out var commentValue) ? commentValue.GetString() : null;
        if (decision == "return" && (comment ?? string.Empty).Trim().Length < 5)
            throw Errors.BadRequest("Укажите причину возврата, минимум 5 символов");
        var requested = new List<(Guid Id, Guid? VersionId)>();
        if (body.TryGetProperty("documents", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var item in list.EnumerateArray())
            {
                var id = JsonMapper.Guid(item, "id");
                var versionId = item.TryGetProperty("versionId", out var version) && version.ValueKind == JsonValueKind.String
                    ? Guid.TryParse(version.GetString(), out var parsed) ? parsed : (Guid?)null
                    : null;
                requested.Add((id, versionId));
            }
        if (requested.Count == 0) throw Errors.BadRequest("Выберите документы");

        var participantIds = db.PracticeParticipants
            .Where(p => ScopedPractices().Any(practice => practice.Id == p.PracticeId))
            .Select(p => p.Id);
        var ids = requested.Select(x => x.Id).Distinct().ToList();
        var documentsById = await db.Documents.AsNoTracking()
            .Where(d => ids.Contains(d.Id) && d.DeletedAt == null && participantIds.Contains(d.ParticipantId))
            .ToDictionaryAsync(d => d.Id, ct);
        foreach (var item in requested)
        {
            if (!documentsById.TryGetValue(item.Id, out var document))
                throw Errors.Forbidden("Нет доступа к одному из документов");
            if (document.Status != DocumentStatus.submitted || document.CurrentVersionId is null)
                throw Errors.Conflict("Проверять можно только актуальные работы на проверке");
            if (item.VersionId != document.CurrentVersionId)
                throw Errors.Conflict("Документы изменились. Обновите список и повторите проверку");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var item in requested.DistinctBy(x => x.Id))
            await documents.ReviewAsync(item.Id, decision, comment, ct);
        await transaction.CommitAsync(ct);
        return Ok(new { updated = requested.DistinctBy(x => x.Id).Count() });
    }

    [HttpGet("api/v1/practice-templates")]
    public async Task<IActionResult> PracticeTemplates(CancellationToken ct)
    {
        var rows = await db.DocumentTemplates.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.Name)
            .Select(t => new
            {
                t.Id, t.Name, t.Code, t.Version, t.FileName, t.IsActive,
                t.PracticeTypeId, t.ProfessionalModule, t.CreatedAt,
                stageId = (Guid?)null, stageCode = (string?)null
            }).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("api/v1/practice-templates")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("upload")]
    public async Task<IActionResult> UploadPracticeTemplate(IFormFile file, [FromForm] string? stageId, CancellationToken ct)
    {
        if (file is null) throw Errors.BadRequest("Файл не выбран");
        if (!Guid.TryParse(stageId, out var stageGuid)) throw Errors.BadRequest("Выберите этап");
        var stage = await db.PracticeStages.AsNoTracking().FirstOrDefaultAsync(s => s.Id == stageGuid, ct)
                    ?? throw Errors.NotFound("Этап не найден");
        var practice = await ScopedPractices().AsNoTracking().FirstOrDefaultAsync(p => p.Id == stage.PracticeId, ct)
                       ?? throw Errors.Forbidden("Практика недоступна");
        var name = Path.GetFileNameWithoutExtension(file.FileName);
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, ct);
        var metadata = JsonSerializer.SerializeToElement(new
        {
            name,
            documentTypeName = name,
            practiceTypeId = practice.PracticeTypeId,
            professionalModule = practice.ProfessionalModule,
            activate = true
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var created = await templates.CreateAsync(memory.ToArray(), file.FileName, metadata, ct);
        var json = JsonSerializer.SerializeToElement(created, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var templateId = json.GetProperty("template").GetProperty("id").GetGuid();
        await academic.AddPracticeRequirementAsync(practice.Id, stage.Id,
            new AddRequirementInput(name, true, 1, stage.Order), ct);
        return StatusCode(StatusCodes.Status201Created, new
        {
            id = templateId, name, fileName = file.FileName, stageId = stage.Id,
            stageCode = string.IsNullOrWhiteSpace(stage.Code) ? PracticeCodes.Stage(practice.Code, stage.Order) : stage.Code,
            isActive = true, professionalModule = practice.ProfessionalModule
        });
    }

    [HttpGet("api/v1/document-templates/{id:guid}/files")]
    public async Task<IActionResult> TemplateFiles(Guid id, CancellationToken ct)
    {
        var template = await db.DocumentTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct)
                       ?? throw Errors.NotFound("Шаблон не найден");
        return Ok(new[] { new { template.Id, template.FileName, template.CreatedAt } });
    }

    [HttpPost("api/v1/document-templates/{id:guid}/files")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("upload")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> ReplaceTemplateFile(Guid id, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) throw Errors.BadRequest("Файл не выбран");
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, ct);
        return Ok(await templates.ReplaceFileAsync(id, memory.ToArray(), file.FileName, ct));
    }

    [HttpGet("api/v1/document-templates/{id:guid}/files/{fileId:guid}/download")]
    public async Task<IActionResult> DownloadTemplateFile(Guid id, Guid fileId, CancellationToken ct)
    {
        var template = await db.DocumentTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id && t.Id == fileId, ct)
                       ?? throw Errors.NotFound("Файл шаблона не найден");
        var bytes = await storage.ReadAsync(template.FilePath!, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", template.FileName);
    }

    [HttpPost("api/v1/task-assignments")]
    public async Task<IActionResult> CreateTaskAssignments([FromBody] JsonElement body, CancellationToken ct)
    {
        var title = JsonMapper.String(body, "title", string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title)) throw Errors.BadRequest("Укажите название задания");
        if (!DateOnly.TryParse(JsonMapper.String(body, "deadline"), out var deadline)) throw Errors.BadRequest("Укажите срок задания");
        var mode = JsonMapper.String(body, "mode", "practice");
        var stageId = body.TryGetProperty("stageId", out var stageValue) && stageValue.ValueKind == JsonValueKind.String
            ? Guid.TryParse(stageValue.GetString(), out var parsed) ? parsed : (Guid?)null : null;
        var practiceId = stageId is { } sid
            ? await db.PracticeStages.Where(s => s.Id == sid).Select(s => s.PracticeId).FirstOrDefaultAsync(ct)
            : Guid.Empty;
        var scoped = ScopedPractices().Where(p => practiceId == Guid.Empty || p.Id == practiceId);
        var practiceIds = await scoped.Select(p => p.Id).ToListAsync(ct);
        var candidates = await db.PracticeParticipants.Where(p => practiceIds.Contains(p.PracticeId)).ToListAsync(ct);
        IEnumerable<PracticeParticipant> recipients = mode switch
        {
            "groups" => candidates.Where(p => body.TryGetProperty("groupIds", out var groups) && groups.EnumerateArray()
                .Any(g => Guid.TryParse(g.GetString(), out var gid) && db.Students.Any(s => s.Id == p.StudentId && s.GroupId == gid))),
            "students" => candidates.Where(p => body.TryGetProperty("participantIds", out var people) && people.EnumerateArray()
                .Any(x => Guid.TryParse(x.GetString(), out var pid) && pid == p.Id)),
            _ => candidates
        };
        var list = recipients.DistinctBy(p => p.Id).ToList();
        if (list.Count == 0) throw Errors.Unprocessable("Нет получателей задания");
        var groupId = list.Count > 1 ? Guid.NewGuid() : (Guid?)null;
        foreach (var participant in list)
        {
            db.Tasks.Add(new PracticeTask
            {
                Id = Guid.NewGuid(), ParticipantId = participant.Id, PracticeId = participant.PracticeId,
                Title = title,
                Description = body.TryGetProperty("description", out var description) ? description.GetString() : null,
                Deadline = deadline, Status = PracticeManager.Staff.Domain.Enums.TaskStatus.assigned, IsGroup = groupId != null,
                GroupTaskId = groupId, CreatedAt = clock.GetUtcNow()
            });
        }
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, new { created = list.Count });
    }

    [HttpGet("api/v1/shared-templates")]
    public async Task<IActionResult> SharedTemplates(CancellationToken ct)
    {
        var rows = await db.DocumentTemplates.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.Name)
            .Select(t => new
            {
                t.Id,
                t.Name,
                t.Code,
                t.Version,
                t.FileName,
                t.ProfessionalModule,
                t.IsActive,
                t.PracticeTypeId,
                t.DocumentTypeId,
                t.CreatedAt,
                downloadUrl = $"/api/staff/shared-templates/{t.Id}"
            }).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpGet("api/v1/shared-templates/{id:guid}")]
    public async Task<IActionResult> DownloadSharedTemplate(Guid id, CancellationToken ct)
    {
        var template = await db.DocumentTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct)
                       ?? throw Errors.NotFound("Шаблон не найден");
        if (string.IsNullOrWhiteSpace(template.FilePath))
            throw Errors.NotFound("Файл шаблона не найден");
        var bytes = await storage.ReadAsync(template.FilePath, ct);
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            template.FileName ?? $"{template.Name}.docx");
    }

    [HttpGet("api/v1/document-requirements")]
    public async Task<IActionResult> DocumentRequirements(CancellationToken ct)
    {
        var rows = await (from requirement in db.PracticeTypeDocumentRequirements.AsNoTracking()
                          join type in db.DocumentTypes.AsNoTracking() on requirement.DocumentTypeId equals type.Id
                          orderby requirement.PracticeTypeId, requirement.StageOrder, requirement.Order
                          select new
                          {
                              requirement.Id,
                              requirement.PracticeTypeId,
                              requirement.DocumentTypeId,
                              Name = type.Name,
                              requirement.IsRequired,
                              requirement.Order,
                              requirement.StageOrder
                          }).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpPost("api/v1/document-requirements")]
    public async Task<IActionResult> CreateDocumentRequirement([FromBody] JsonElement body, CancellationToken ct)
    {
        if (!user.IsAdmin) throw Errors.Forbidden("Требования изменяет только учебная часть");
        var practiceTypeId = JsonMapper.Guid(body, "practiceTypeId");
        var documentTypeId = JsonMapper.Guid(body, "documentTypeId");
        var stageOrder = body.TryGetProperty("stageOrder", out var stageValue) && stageValue.TryGetInt32(out var order) ? order : 1;
        var isRequired = !body.TryGetProperty("isRequired", out var required) || required.ValueKind != JsonValueKind.False;
        var row = new PracticeTypeDocumentRequirement
        {
            Id = Guid.NewGuid(), PracticeTypeId = practiceTypeId, DocumentTypeId = documentTypeId,
            IsRequired = isRequired, Order = stageOrder, StageOrder = stageOrder
        };
        db.PracticeTypeDocumentRequirements.Add(row);
        await db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, row);
    }

    [HttpPatch("api/v1/document-requirements/{id:guid}")]
    public async Task<IActionResult> UpdateDocumentRequirement(Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!user.IsAdmin) throw Errors.Forbidden("Требования изменяет только учебная часть");
        var row = await db.PracticeTypeDocumentRequirements.FirstOrDefaultAsync(r => r.Id == id, ct)
                  ?? throw Errors.NotFound("Требование не найдено");
        if (body.TryGetProperty("isRequired", out var required)) row.IsRequired = required.ValueKind != JsonValueKind.False;
        if (body.TryGetProperty("stageOrder", out var stageValue) && stageValue.TryGetInt32(out var stageOrder)) row.StageOrder = stageOrder;
        if (body.TryGetProperty("order", out var orderValue) && orderValue.TryGetInt32(out var order)) row.Order = order;
        await db.SaveChangesAsync(ct);
        return Ok(row);
    }

    [HttpDelete("api/v1/document-requirements/{id:guid}")]
    public async Task<IActionResult> DeleteDocumentRequirement(Guid id, CancellationToken ct)
    {
        if (!user.IsAdmin) throw Errors.Forbidden("Требования изменяет только учебная часть");
        var row = await db.PracticeTypeDocumentRequirements.FirstOrDefaultAsync(r => r.Id == id, ct)
                  ?? throw Errors.NotFound("Требование не найдено");
        db.PracticeTypeDocumentRequirements.Remove(row);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task<WorkspaceData> BuildWorkspaceAsync(CancellationToken ct)
    {
        var practices = await ScopedPractices().AsNoTracking().OrderBy(p => p.StartDate).ToListAsync(ct);
        var practiceIds = practices.Select(p => p.Id).ToHashSet();
        var practiceTypes = await db.PracticeTypes.AsNoTracking().ToListAsync(ct);
        var practiceTypeById = practiceTypes.ToDictionary(t => t.Id, t => t);
        var stages = await db.PracticeStages.AsNoTracking()
            .Where(s => practiceIds.Contains(s.PracticeId) && !s.IsArchived)
            .OrderBy(s => s.PracticeId).ThenBy(s => s.Order).ToListAsync(ct);
        var participants = await db.PracticeParticipants.AsNoTracking()
            .Where(p => practiceIds.Contains(p.PracticeId)).OrderBy(p => p.Id).ToListAsync(ct);
        var students = await db.Students.AsNoTracking().ToListAsync(ct);
        var studentById = students.ToDictionary(s => s.Id, s => s);
        var groups = await db.StudentGroups.AsNoTracking().ToListAsync(ct);
        var teachers = await db.Teachers.AsNoTracking().ToListAsync(ct);
        var documentTypes = await db.DocumentTypes.AsNoTracking().ToListAsync(ct);
        var documentTypeById = documentTypes.ToDictionary(t => t.Id, t => t);
        var practiceGroupRows = await db.PracticeGroups.AsNoTracking()
            .Where(g => practiceIds.Contains(g.PracticeId)).ToListAsync(ct);
        var stageGroupRows = await db.StageGroups.AsNoTracking()
            .Where(g => stages.Select(s => s.Id).Contains(g.StageId)).ToListAsync(ct);
        var participantStages = await db.ParticipantStages.AsNoTracking()
            .Where(s => participants.Select(p => p.Id).Contains(s.ParticipantId)).ToListAsync(ct);
        var documents = await db.Documents.AsNoTracking()
            .Where(d => d.DeletedAt == null && participants.Select(p => p.Id).Contains(d.ParticipantId))
            .OrderBy(d => d.Name).ToListAsync(ct);
        var practiceById = practices.ToDictionary(p => p.Id, p => p);
        var participantById = participants.ToDictionary(p => p.Id, p => p);
        var stageStatus = new Dictionary<Guid, string>();
        foreach (var stage in stages)
        {
            var statuses = participantStages.Where(ps => ps.StageId == stage.Id).Select(ps => ps.Status).ToList();
            stageStatus[stage.Id] = statuses.Count == 0
                ? "notStarted"
                : statuses.Any(x => x == StageStatus.inProgress) ? "inProgress"
                : statuses.All(x => x == StageStatus.completed) ? "completed" : "notStarted";
        }
        var stageRows = stages.Select(s =>
        {
            var practice = practiceById[s.PracticeId];
            var groupIds = stageGroupRows.Where(g => g.StageId == s.Id).Select(g => g.GroupId).ToList();
            var participantIds = participantStages.Where(p => p.StageId == s.Id).Select(p => p.ParticipantId).Distinct().ToList();
            return new StageRow(s.Id, s.PracticeId, practice.Name, practice.Code, s.Order, s.Name, s.Description,
                s.PlannedStart, s.PlannedEnd, s.PlannedHours ?? 0, s.Course ?? 0, s.Semester ?? 0,
                string.IsNullOrWhiteSpace(s.Code) ? PracticeCodes.Stage(practice.Code, s.Order) : s.Code,
                stageStatus[s.Id], groupIds.FirstOrDefault() is var firstGroup && firstGroup != Guid.Empty ? firstGroup : practice.GroupId,
                groupIds, participantIds, s.TeacherId);
        }).ToList();
        var stageById = stageRows.ToDictionary(s => s.Id, s => s);
        var participantRows = participants.Select(p =>
        {
            var student = studentById.GetValueOrDefault(p.StudentId);
            return new ParticipantRow(p.Id, p.PracticeId, p.StudentId, FullName(student),
                student?.GroupId, p.OrganizationId, p.ExternalSupervisorName, p.ExternalSupervisorPosition,
                p.ExternalSupervisorPhone, p.Status.ToString(), p.ProgressPercent, p.CurrentStageId,
                $"{FullName(student)} · {practiceById.GetValueOrDefault(p.PracticeId)?.Name ?? "Практика"}");
        }).ToList();
        var participantRowById = participantRows.ToDictionary(p => p.Id, p => p);
        var documentRows = documents.Select(d =>
        {
            var participant = participantById.GetValueOrDefault(d.ParticipantId);
            var practice = participant is null ? null : practiceById.GetValueOrDefault(participant.PracticeId);
            var stage = d.PracticeStageId is { } sid ? stageById.GetValueOrDefault(sid) : null;
            var student = participant is null ? null : studentById.GetValueOrDefault(participant.StudentId);
            return new DocumentRow(d.Id, d.ParticipantId, d.PracticeStageId, d.DocumentTypeId, d.Name,
                d.Status.ToString(), d.PrintStatus.ToString(), d.DueDate, d.IsRequired, d.CurrentVersionId, d.UpdatedAt,
                FullName(student), student?.GroupId, participant?.PracticeId, practice?.PracticeTypeId,
                practice?.Code, practice?.ProfessionalModule, d.PracticeStageId is { } stageId
                    ? stages.FirstOrDefault(s => s.Id == stageId)?.Order ?? 0
                    : 0,
                stage?.Code, stage?.Status,
                documentTypeById.GetValueOrDefault(d.DocumentTypeId)?.Name ?? d.Name);
        }).ToList();
        var requirements = await (from requirement in db.PracticeTypeDocumentRequirements.AsNoTracking()
                                  join type in db.DocumentTypes.AsNoTracking() on requirement.DocumentTypeId equals type.Id
                                  where practices.Select(p => p.PracticeTypeId).Contains(requirement.PracticeTypeId)
                                  select new { requirement, Name = type.Name }).ToListAsync(ct);
        var requirementRows = practices.SelectMany(practice => requirements
            .Where(x => x.requirement.PracticeTypeId == practice.PracticeTypeId)
            .Select(x =>
            {
                var stage = stages.FirstOrDefault(s => s.PracticeId == practice.Id && s.Order == x.requirement.StageOrder);
                return new RequirementRow(x.requirement.Id, practice.Id, x.requirement.DocumentTypeId, x.Name,
                    x.requirement.IsRequired, x.requirement.Order, x.requirement.StageOrder,
                    stage?.Id, stage?.PlannedEnd);
            })).ToList();

        return new WorkspaceData(
            practices.Cast<object>().ToList(),
            practiceGroupRows.Cast<object>().ToList(),
            stageRows,
            participantRows,
            documentRows,
            groups.Cast<object>().ToList(),
            teachers.Cast<object>().ToList(),
            practiceTypes.Cast<object>().ToList(),
            documentTypes.Cast<object>().ToList(),
            requirementRows,
            participantRows,
            students.Cast<object>().ToList());
    }

    private static string FullName(Student? student) => student is null
        ? "Студент"
        : string.Join(" ", new[] { student.LastName, student.FirstName, student.MiddleName }
            .Where(x => !string.IsNullOrWhiteSpace(x)));

    private sealed record WorkspaceData(
        List<object> Practices,
        List<object> PracticeGroups,
        List<StageRow> Stages,
        List<ParticipantRow> Participants,
        List<DocumentRow> Documents,
        List<object> Groups,
        List<object> Teachers,
        List<object> PracticeTypes,
        List<object> DocumentTypes,
        List<RequirementRow> Requirements,
        List<ParticipantRow> ParticipantRows,
        List<object> Students);

    private sealed record StageRow(Guid Id, Guid PracticeId, string PracticeName, string PracticeCode,
        int Order, string Name, string? Description, DateOnly? PlannedStart, DateOnly? PlannedEnd,
        int PlannedHours, int Course, int Semester, string Code, string Status, Guid? GroupId,
        List<Guid> GroupIds, List<Guid> ParticipantIds, Guid? TeacherId);
    private sealed record ParticipantRow(Guid Id, Guid PracticeId, Guid StudentId, string StudentName,
        Guid? GroupId, Guid? OrganizationId, string? ExternalSupervisorName, string? ExternalSupervisorPosition,
        string? ExternalSupervisorPhone, string Status, int ProgressPercent, Guid? CurrentStageId, string Name);
    private sealed record DocumentRow(Guid Id, Guid ParticipantId, Guid? PracticeStageId, Guid DocumentTypeId,
        string Name, string Status, string PrintStatus, DateOnly? DueDate, bool IsRequired, Guid? CurrentVersionId,
        DateTimeOffset? UpdatedAt, string StudentName, Guid? GroupId, Guid? PracticeId, Guid? PracticeTypeId,
        string? PracticeCode, string? ProfessionalModule, int StageOrder, string? StageCode, string? StageStatus,
        string DocumentTypeName);
    private sealed record RequirementRow(Guid Id, Guid PracticeId, Guid DocumentTypeId, string Name,
        bool IsRequired, int Order, int? StageOrder, Guid? StageId, DateOnly? DueDate);
}
