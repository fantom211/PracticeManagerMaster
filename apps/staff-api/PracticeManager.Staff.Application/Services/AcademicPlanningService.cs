using Microsoft.EntityFrameworkCore;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Domain.Entities;
using PracticeManager.Staff.Domain.Enums;

namespace PracticeManager.Staff.Application.Services;

public sealed class AcademicPlanningService(IAppDbContext db, ICurrentUser user)
{
    public async Task<object> RequirementsAsync(Guid id, CancellationToken ct)
    {
        if (!await db.PracticeTypes.AnyAsync(p => p.Id == id, ct)) throw Errors.NotFound("Вид практики не найден");
        return await (from requirement in db.PracticeTypeDocumentRequirements.AsNoTracking()
                      join type in db.DocumentTypes.AsNoTracking() on requirement.DocumentTypeId equals type.Id
                      where requirement.PracticeTypeId == id
                      orderby requirement.Order, requirement.StageOrder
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
    }

    public async Task<object> PracticeRequirementsAsync(Guid practiceId, CancellationToken ct)
    {
        var practice = await db.Practices.AsNoTracking().FirstOrDefaultAsync(p => p.Id == practiceId, ct)
                        ?? throw Errors.NotFound("Практика не найдена");
        if (!user.IsAdmin && practice.TeacherId != user.TeacherId) throw Errors.Forbidden("Практика недоступна");
        var stages = await db.PracticeStages.AsNoTracking()
            .Where(s => s.PracticeId == practiceId && !s.IsArchived).OrderBy(s => s.Order).ToListAsync(ct);
        var requirements = await (from requirement in db.PracticeTypeDocumentRequirements.AsNoTracking()
                                  join type in db.DocumentTypes.AsNoTracking() on requirement.DocumentTypeId equals type.Id
                                  where requirement.PracticeTypeId == practice.PracticeTypeId
                                  orderby requirement.StageOrder, requirement.Order
                                  select new
                                  {
                                      requirement.Id,
                                      requirement.DocumentTypeId,
                                      Name = type.Name,
                                      requirement.IsRequired,
                                      requirement.Order,
                                      requirement.StageOrder
                                  }).ToListAsync(ct);
        return requirements.Select(row =>
        {
            var stage = stages.FirstOrDefault(s => s.Order == row.StageOrder);
            return new
            {
                row.Id,
                row.DocumentTypeId,
                row.Name,
                row.IsRequired,
                row.Order,
                row.StageOrder,
                StageId = stage?.Id,
                StageName = stage?.Name,
                StageCode = stage is null ? null : $"{stage.Order:00}"
            };
        }).ToList();
    }

    public async Task<object> AddPracticeRequirementAsync(Guid practiceId, Guid stageId, AddRequirementInput input, CancellationToken ct)
    {
        var practice = await db.Practices.FirstOrDefaultAsync(p => p.Id == practiceId, ct)
                        ?? throw Errors.NotFound("Практика не найдена");
        if (!user.IsAdmin && practice.TeacherId != user.TeacherId) throw Errors.Forbidden("Практика недоступна");
        var stage = await db.PracticeStages.FirstOrDefaultAsync(s => s.Id == stageId && s.PracticeId == practiceId && !s.IsArchived, ct)
                     ?? throw Errors.NotFound("Этап практики не найден");
        if (practice.PracticeTypeId is not { } practiceTypeId)
            throw Errors.Unprocessable("У практики не задан вид практики");
        var name = input.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name)) throw Errors.BadRequest("Введите название документа");
        var type = await ResolveDocumentTypeAsync(name, ct);
        var row = await db.PracticeTypeDocumentRequirements.FirstOrDefaultAsync(
            r => r.PracticeTypeId == practiceTypeId && r.DocumentTypeId == type.Id, ct);
        if (row == null)
        {
            row = new PracticeTypeDocumentRequirement
            {
                Id = Guid.NewGuid(), PracticeTypeId = practiceTypeId, DocumentTypeId = type.Id
            };
            db.PracticeTypeDocumentRequirements.Add(row);
        }
        row.IsRequired = input.IsRequired;
        row.Order = input.Order > 0 ? input.Order : stage.Order;
        row.StageOrder = stage.Order;
        await db.SaveChangesAsync(ct);
        await EnsurePracticeDocumentsAsync(practiceId, practiceTypeId, ct);
        return await PracticeRequirementsAsync(practiceId, ct);
    }

    public async Task<object> RemovePracticeRequirementAsync(Guid practiceId, Guid stageId, Guid requirementId, CancellationToken ct)
    {
        var practice = await db.Practices.AsNoTracking().FirstOrDefaultAsync(p => p.Id == practiceId, ct)
                        ?? throw Errors.NotFound("Практика не найдена");
        if (!user.IsAdmin && practice.TeacherId != user.TeacherId) throw Errors.Forbidden("Практика недоступна");
        var stage = await db.PracticeStages.AsNoTracking().FirstOrDefaultAsync(s => s.Id == stageId && s.PracticeId == practiceId, ct)
                     ?? throw Errors.NotFound("Этап практики не найден");
        var requirement = await db.PracticeTypeDocumentRequirements.FirstOrDefaultAsync(
            r => r.Id == requirementId && r.PracticeTypeId == practice.PracticeTypeId, ct)
            ?? throw Errors.NotFound("Требование не найдено");
        var participantIds = await db.PracticeParticipants.Where(p => p.PracticeId == practiceId).Select(p => p.Id).ToListAsync(ct);
        var documents = await db.Documents.Where(d => participantIds.Contains(d.ParticipantId)
            && d.PracticeStageId == stageId && d.DocumentTypeId == requirement.DocumentTypeId).ToListAsync(ct);
        if (documents.Any(d => d.CurrentVersionId != null))
            throw Errors.Conflict("Нельзя исключить документ: студенты уже загрузили версии");
        db.Documents.RemoveRange(documents);
        db.PracticeTypeDocumentRequirements.Remove(requirement);
        await db.SaveChangesAsync(ct);
        return await PracticeRequirementsAsync(practiceId, ct);
    }

    private async Task<DocumentType> ResolveDocumentTypeAsync(string name, CancellationToken ct)
    {
        var normalized = name.Trim();
        var type = await db.DocumentTypes.FirstOrDefaultAsync(t => t.Name.ToLower() == normalized.ToLower(), ct);
        if (type != null) return type;
        type = new DocumentType
        {
            Id = Guid.NewGuid(),
            Code = "custom-" + Guid.NewGuid().ToString("N")[..8],
            Name = normalized
        };
        db.DocumentTypes.Add(type);
        return type;
    }

    private async Task EnsurePracticeDocumentsAsync(Guid practiceId, Guid? practiceTypeId, CancellationToken ct)
    {
        if (practiceTypeId is not { } typeId) return;
        var requirements = await db.PracticeTypeDocumentRequirements
            .Where(r => r.PracticeTypeId == typeId && r.IsRequired).ToListAsync(ct);
        var types = await db.DocumentTypes.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        var stages = await db.PracticeStages.AsNoTracking()
            .Where(s => s.PracticeId == practiceId && !s.IsArchived).ToListAsync(ct);
        var participantIds = await db.PracticeParticipants.Where(p => p.PracticeId == practiceId)
            .Select(p => p.Id).ToListAsync(ct);
        foreach (var participantId in participantIds)
        {
            foreach (var requirement in requirements)
            {
                var stage = requirement.StageOrder is { } order ? stages.FirstOrDefault(s => s.Order == order) : null;
                var stageId = stage?.Id;
                if (await db.Documents.AnyAsync(d => d.ParticipantId == participantId
                        && d.DocumentTypeId == requirement.DocumentTypeId
                        && d.PracticeStageId == stageId, ct)) continue;
                db.Documents.Add(new Document
                {
                    Id = Guid.NewGuid(), ParticipantId = participantId,
                    DocumentTypeId = requirement.DocumentTypeId, PracticeStageId = stage?.Id,
                    Name = types.GetValueOrDefault(requirement.DocumentTypeId, "Документ"),
                    Status = DocumentStatus.notUploaded,
                    CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
                });
            }
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<object> AddRequirementAsync(Guid id, AddRequirementInput input, CancellationToken ct)
    {
        if (!user.IsAdmin) throw Errors.Forbidden("Требования изменяет только учебная часть");
        if (!await db.PracticeTypes.AnyAsync(p => p.Id == id, ct)) throw Errors.NotFound("Вид практики не найден");
        var name = input.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name)) throw Errors.BadRequest("Введите название документа");
        if (input.StageOrder is not { } stageOrder || stageOrder < 1) throw Errors.BadRequest("Укажите номер этапа");
        var normalized = name.ToLowerInvariant();
        var type = await db.DocumentTypes.FirstOrDefaultAsync(t => t.Name.ToLower() == normalized, ct);
        if (type == null)
        {
            type = new DocumentType
            {
                Id = Guid.NewGuid(),
                Code = "custom-" + Guid.NewGuid().ToString("N")[..8],
                Name = name
            };
            db.DocumentTypes.Add(type);
        }
        var row = await db.PracticeTypeDocumentRequirements.FirstOrDefaultAsync(
            r => r.PracticeTypeId == id && r.DocumentTypeId == type.Id && r.StageOrder == stageOrder, ct);
        if (row == null)
        {
            row = new PracticeTypeDocumentRequirement
            {
                Id = Guid.NewGuid(), PracticeTypeId = id, DocumentTypeId = type.Id
            };
            db.PracticeTypeDocumentRequirements.Add(row);
        }
        row.IsRequired = input.IsRequired;
        row.Order = input.Order > 0 ? input.Order : stageOrder;
        row.StageOrder = stageOrder;
        await db.SaveChangesAsync(ct);
        await EnsureDocumentsAsync(id, ct);
        return await RequirementsAsync(id, ct);
    }

    private async Task EnsureDocumentsAsync(Guid practiceTypeId, CancellationToken ct)
    {
        var practiceIds = await db.Practices.Where(p => p.PracticeTypeId == practiceTypeId)
            .Select(p => p.Id).ToListAsync(ct);
        if (practiceIds.Count == 0) return;
        var requirements = await db.PracticeTypeDocumentRequirements
            .Where(r => r.PracticeTypeId == practiceTypeId && r.IsRequired).ToListAsync(ct);
        var types = await db.DocumentTypes.AsNoTracking()
            .ToDictionaryAsync(t => t.Id, t => t.Name, ct);
        var participantIds = await db.PracticeParticipants
            .Where(p => practiceIds.Contains(p.PracticeId)).Select(p => new { p.Id, p.PracticeId })
            .ToListAsync(ct);
        foreach (var practiceId in practiceIds)
        {
            var stages = await db.PracticeStages.AsNoTracking()
                .Where(s => s.PracticeId == practiceId && !s.IsArchived).ToListAsync(ct);
            foreach (var participant in participantIds.Where(p => p.PracticeId == practiceId))
            {
                foreach (var requirement in requirements)
                {
                    var stage = requirement.StageOrder is { } order
                        ? stages.FirstOrDefault(s => s.Order == order)
                        : null;
                    Guid? stageId = stage?.Id;
                    if (await db.Documents.AnyAsync(d => d.ParticipantId == participant.Id
                            && d.DocumentTypeId == requirement.DocumentTypeId
                            && d.PracticeStageId == stageId, ct)) continue;
                    db.Documents.Add(new Document
                    {
                        Id = Guid.NewGuid(), ParticipantId = participant.Id,
                        DocumentTypeId = requirement.DocumentTypeId, PracticeStageId = stageId,
                        Name = types.GetValueOrDefault(requirement.DocumentTypeId, "Документ"),
                        Status = DocumentStatus.notUploaded,
                        CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
                    });
                }
            }
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<object> SetRequirementsAsync(Guid id, RequirementsInput input, CancellationToken ct)
    {
        if (!user.IsAdmin) throw Errors.Forbidden("Требования изменяет только учебная часть");
        await RequirementsAsync(id, ct);
        if (input.Items == null || input.Items.Select(x => x.DocumentTypeId).Distinct().Count() != input.Items.Count || input.Items.Any(x => x.Order < 0 || x.StageOrder < 1)) throw Errors.BadRequest("Проверьте порядок и дубли типов документов");
        var types = input.Items.Select(x => x.DocumentTypeId).ToArray();
        if (await db.DocumentTypes.CountAsync(t => types.Contains(t.Id), ct) != types.Length) throw Errors.NotFound("Тип документа не найден");
        var old = await db.PracticeTypeDocumentRequirements.Where(r => r.PracticeTypeId == id).ToListAsync(ct);
        foreach (var row in old.Where(r => !types.Contains(r.DocumentTypeId))) db.PracticeTypeDocumentRequirements.Remove(row);
        foreach (var item in input.Items)
        {
            var row = old.SingleOrDefault(r => r.DocumentTypeId == item.DocumentTypeId);
            if (row == null) { row = new PracticeTypeDocumentRequirement { Id = Guid.NewGuid(), PracticeTypeId = id, DocumentTypeId = item.DocumentTypeId }; db.PracticeTypeDocumentRequirements.Add(row); }
            row.IsRequired = item.IsRequired;
            row.Order = item.Order;
            row.StageOrder = item.StageOrder;
        }
        await db.SaveChangesAsync(ct);
        return await RequirementsAsync(id, ct);
    }

    public async Task<object> SetStagesAsync(Guid id, StagesInput input, CancellationToken ct)
    {
        if (!user.IsAdmin) throw Errors.Forbidden("План изменяет только учебная часть");
        var practice = await db.Practices.SingleOrDefaultAsync(p => p.Id == id, ct) ?? throw Errors.NotFound("Практика не найдена");
        var stages = input.Stages;
        if (stages == null || stages.Count == 0 || stages.Any(s => s.Id == Guid.Empty || s.Order < 1 || string.IsNullOrWhiteSpace(s.Name) || s.PlannedHours < 0 || s.Course < 1 || s.Semester < 1)
            || stages.Select(s => s.Id).Distinct().Count() != stages.Count || stages.Select(s => s.Order).Distinct().Count() != stages.Count) throw Errors.BadRequest("Передайте этапы с уникальными UUID и положительным порядком");
        if (practice.Hours == null || stages.Sum(s => s.PlannedHours) != practice.Hours) throw Errors.BadRequest("Сумма часов этапов должна совпадать с часами практики");
        if (stages.Any(s => s.PlannedStart < practice.StartDate || s.PlannedEnd > practice.EndDate || s.PlannedStart > s.PlannedEnd)) throw Errors.BadRequest("Сроки этапов должны находиться в границах практики");
        var ids = stages.Select(s => s.Id).ToArray();
        if (await db.PracticeStages.AnyAsync(s => ids.Contains(s.Id) && s.PracticeId != id, ct)) throw Errors.BadRequest("Этап принадлежит другой практике");
        var old = await db.PracticeStages.Where(s => s.PracticeId == id).ToListAsync(ct);
        foreach (var item in stages)
        {
            if (await db.ParticipantStages.AnyAsync(s => s.StageId == item.Id && s.CompletedHours > item.PlannedHours, ct)) throw Errors.Conflict("Плановые часы меньше уже выполненных");
        }
        await using var transaction = await db.BeginTransactionAsync(ct);
        // Release unique order values before arbitrary reordering, without deleting stage history.
        foreach (var row in old) row.Order = int.MinValue + old.IndexOf(row);
        await db.SaveChangesAsync(ct);
        foreach (var row in old.Where(s => !ids.Contains(s.Id))) row.IsArchived = true;
        var participants = await db.PracticeParticipants.Where(p => p.PracticeId == id).Select(p => p.Id).ToListAsync(ct);
        foreach (var item in stages)
        {
            var row = old.SingleOrDefault(s => s.Id == item.Id);
            if (row == null)
            {
                row = new PracticeStage { Id = item.Id, PracticeId = id };
                db.PracticeStages.Add(row);
                foreach (var participant in participants) db.ParticipantStages.Add(new ParticipantStage { Id = Guid.NewGuid(), ParticipantId = participant, StageId = item.Id, CompletedHours = 0 });
            }
            row.IsArchived = false; row.Order = item.Order; row.Name = item.Name.Trim(); row.Description = item.Description;
            row.Course = item.Course; row.Semester = item.Semester; row.PlannedHours = item.PlannedHours; row.PlannedStart = item.PlannedStart; row.PlannedEnd = item.PlannedEnd;
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await db.PracticeStages.AsNoTracking().Where(s => s.PracticeId == id && !s.IsArchived).OrderBy(s => s.Order).ToListAsync(ct);
    }
}

public sealed record RequirementsInput(IReadOnlyList<RequirementInput> Items);
public sealed record RequirementInput(Guid DocumentTypeId, bool IsRequired, int Order, int? StageOrder);
public sealed record AddRequirementInput(string? Name, bool IsRequired, int Order, int? StageOrder);
public sealed record StagesInput(IReadOnlyList<PlannedStageInput> Stages);
public sealed record PlannedStageInput(Guid Id, int Order, string Name, string? Description, int? Course, int? Semester, DateOnly? PlannedStart, DateOnly? PlannedEnd, int PlannedHours);
