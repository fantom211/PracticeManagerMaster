using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Domain.Entities;
using PracticeManager.Staff.Domain.Enums;

namespace PracticeManager.Staff.Application.Services;

public sealed class TeachingWorkspaceService(IAppDbContext db, ICurrentUser user, TimeProvider clock)
{
    public async Task<PracticeParticipant> ParticipantAsync(Guid id, CancellationToken ct)
    {
        return await db.PracticeParticipants.FirstOrDefaultAsync(p => p.Id == id &&
            (user.IsAdmin || db.Practices.Any(pr => pr.Id == p.PracticeId && pr.TeacherId == user.TeacherId)), ct)
            ?? throw Errors.NotFound("Участник не найден");
    }

    public async Task<Document> DocumentAsync(Guid id, CancellationToken ct)
    {
        var doc = await db.Documents.FirstOrDefaultAsync(d => d.Id == id && d.DeletedAt == null, ct)
            ?? throw Errors.NotFound("Документ не найден");
        await ParticipantAsync(doc.ParticipantId, ct);
        return doc;
    }

    public async Task<object> CommentsAsync(Guid id, CancellationToken ct)
    {
        await DocumentAsync(id, ct);
        return await db.TeacherComments.AsNoTracking().Where(c => c.DocumentId == id).OrderBy(c => c.CreatedAt).ToListAsync(ct);
    }

    public async Task<object> AddCommentAsync(Guid id, CommentInput input, CancellationToken ct)
    {
        await DocumentAsync(id, ct);
        if (string.IsNullOrWhiteSpace(input.Kind) || string.IsNullOrWhiteSpace(input.Summary))
            throw Errors.BadRequest("Укажите вид и краткий текст комментария");
        if (input.VersionNumber is { } number && !await db.DocumentVersions.AnyAsync(v => v.DocumentId == id && v.VersionNumber == number, ct))
            throw Errors.Conflict("Версия документа не найдена");
        var comment = new TeacherComment { Id = Guid.NewGuid(), DocumentId = id, VersionNumber = input.VersionNumber,
            AuthorUserId = user.UserId ?? throw Errors.Forbidden("Требуется авторизация"), AuthorName = user.DisplayName,
            AuthorRole = user.Role, Kind = input.Kind.Trim(), Summary = input.Summary.Trim(), FullText = input.FullText?.Trim() ?? input.Summary.Trim(), CreatedAt = clock.GetUtcNow() };
        db.TeacherComments.Add(comment);
        await db.SaveChangesAsync(ct);
        return comment;
    }

    public async Task<object> DeadlineAsync(Guid id, DateOnly? date, CancellationToken ct)
    {
        var doc = await DocumentAsync(id, ct);
        doc.DueDate = date;
        doc.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return new { doc.Id, doc.DueDate };
    }

    public async Task<object> PrintAsync(Guid id, string status, CancellationToken ct)
    {
        if (status is not ("notSubmitted" or "submitted" or "accepted" or "returned")) throw Errors.BadRequest("Недопустимый статус печатного документа");
        var doc = await DocumentAsync(id, ct);
        doc.PrintStatus = status;
        doc.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return new { doc.Id, doc.PrintStatus };
    }

    public async Task<object> NotificationsAsync(CancellationToken ct)
        => await db.TeacherNotifications.AsNoTracking().Where(n => n.UserId == user.UserId).OrderByDescending(n => n.CreatedAt).ToListAsync(ct);

    public async Task<object> ReadNotificationsAsync(Guid? id, CancellationToken ct)
    {
        var rows = await db.TeacherNotifications.Where(n => n.UserId == user.UserId && (id == null || n.Id == id)).ToListAsync(ct);
        if (id != null && rows.Count == 0) throw Errors.NotFound("Уведомление не найдено");
        foreach (var row in rows) row.IsRead = true;
        await db.SaveChangesAsync(ct);
        return new { ok = true, updated = rows.Count };
    }

    public async Task<object> TemplatesAsync(Guid? practiceTypeId, Guid? curriculumPracticeId, CancellationToken ct)
        => await db.AssignmentTemplates.AsNoTracking().Where(t => (practiceTypeId == null || t.PracticeTypeId == practiceTypeId)
            && (curriculumPracticeId == null || t.CurriculumPracticeId == curriculumPracticeId)).OrderBy(t => t.Title).ThenBy(t => t.Version).ToListAsync(ct);

    public async Task<object> CreateTemplateAsync(AssignmentTemplateInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Title) || string.IsNullOrWhiteSpace(input.InstructorContent)) throw Errors.BadRequest("Укажите название и содержание задания");
        if (input.PracticeTypeId is { } type && !await db.PracticeTypes.AnyAsync(t => t.Id == type, ct)) throw Errors.NotFound("Вид практики не найден");
        if (input.CurriculumPracticeId is { } plan && !await db.CurriculumPractices.AnyAsync(t => t.Id == plan, ct)) throw Errors.NotFound("Строка плана не найдена");
        var version = (await db.AssignmentTemplates.Where(t => t.Title == input.Title && t.PracticeTypeId == input.PracticeTypeId && t.CurriculumPracticeId == input.CurriculumPracticeId)
            .Select(t => (int?)t.Version).MaxAsync(ct) ?? 0) + 1;
        var template = new AssignmentTemplate { Id = Guid.NewGuid(), Title = input.Title.Trim(), InstructorContent = input.InstructorContent,
            Requirements = input.Requirements ?? string.Empty, PracticeTypeId = input.PracticeTypeId, CurriculumPracticeId = input.CurriculumPracticeId,
            Version = version, CreatedAt = clock.GetUtcNow() };
        db.AssignmentTemplates.Add(template);
        await db.SaveChangesAsync(ct);
        return template;
    }

    public async Task<object?> AssignmentAsync(Guid id, CancellationToken ct)
    {
        await ParticipantAsync(id, ct);
        return await db.ParticipantAssignments.AsNoTracking().SingleOrDefaultAsync(a => a.ParticipantId == id, ct);
    }

    public async Task<object> AssignAsync(Guid id, Guid templateId, CancellationToken ct)
    {
        var participant = await ParticipantAsync(id, ct);
        var practice = await db.Practices.SingleAsync(p => p.Id == participant.PracticeId, ct);
        if (await db.ParticipantAssignments.AnyAsync(a => a.ParticipantId == id, ct)) throw Errors.Conflict("Задание уже выдано; существующий снимок нельзя перезаписать");
        var template = await db.AssignmentTemplates.SingleOrDefaultAsync(t => t.Id == templateId && t.IsActive, ct) ?? throw Errors.NotFound("Шаблон задания не найден");
        if ((template.PracticeTypeId != null && template.PracticeTypeId != practice.PracticeTypeId) ||
            (template.CurriculumPracticeId != null && template.CurriculumPracticeId != practice.CurriculumPracticeId)) throw Errors.Conflict("Шаблон не применим к практике");
        var assignment = new ParticipantAssignment { Id = Guid.NewGuid(), ParticipantId = id, TemplateId = template.Id, Title = template.Title,
            InstructorContent = template.InstructorContent, Requirements = template.Requirements, TemplateVersion = template.Version, AssignedAt = clock.GetUtcNow() };
        db.ParticipantAssignments.Add(assignment);
        await db.SaveChangesAsync(ct);
        return assignment;
    }

    public async Task<object> ReviewReportAsync(Guid id, ReportReviewInput input, CancellationToken ct)
    {
        await ParticipantAsync(id, ct);
        if (input.Decision is not ("accept" or "return")) throw Errors.BadRequest("Недопустимое решение проверки");
        if (input.Decision == "return" && (input.Comment?.Trim().Length ?? 0) < 5) throw Errors.BadRequest("Возврат отчёта требует комментария не короче 5 символов");
        var assignment = await db.ParticipantAssignments.SingleOrDefaultAsync(a => a.ParticipantId == id, ct) ?? throw Errors.NotFound("Задание не найдено");
        if (assignment.ReportSubmittedAt == null) throw Errors.Conflict("Отчёт не отправлен на проверку");
        assignment.ReviewDecision = input.Decision;
        assignment.ReviewComment = input.Comment;
        if (input.Decision == "return") assignment.ReportSubmittedAt = null;
        await db.SaveChangesAsync(ct);
        return assignment;
    }

    public async Task<object> ProgressAsync(Guid id, ProgressInput input, CancellationToken ct)
    {
        var p = await ParticipantAsync(id, ct);
        await using var transaction = await db.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({BitConverter.ToInt64(p.StudentId.ToByteArray())})", ct);
        if (!Enum.TryParse<ParticipantStatus>(input.Status, out var status) || !Enum.IsDefined(status)) throw Errors.BadRequest("Недопустимый статус участия");
        var plan = await db.PracticeStages.Where(s => s.PracticeId == p.PracticeId && !s.IsArchived).OrderBy(s => s.Order).ToListAsync(ct);
        if (input.Stages == null || input.Stages.Count != plan.Count || input.Stages.Select(s => s.StageId).Distinct().Count() != plan.Count || input.Stages.Any(s => plan.All(x => x.Id != s.StageId)))
            throw Errors.BadRequest("Передайте полный набор этапов практики без дублей");
        foreach (var stage in input.Stages)
        {
            var planned = plan.Single(s => s.Id == stage.StageId);
            if (planned.PlannedHours == null) throw Errors.Conflict("Сначала задайте плановые часы этапа");
            if (!Enum.TryParse<StageStatus>(stage.Status, out var ss) || !Enum.IsDefined(ss) || stage.CompletedHours < 0 || stage.CompletedHours > planned.PlannedHours ||
                (ss == StageStatus.notStarted && stage.CompletedHours != 0) || (ss == StageStatus.completed && stage.CompletedHours != planned.PlannedHours)) throw Errors.BadRequest("Статус или фактические часы этапа не соответствуют плану");
        }
        if (status is ParticipantStatus.assigned or ParticipantStatus.notStarted && input.Stages.Any(s => s.Status != "notStarted")) throw Errors.BadRequest("Не начатое участие не может иметь выполненные этапы");
        if (status == ParticipantStatus.completed && input.Stages.Any(s => s.Status != "completed")) throw Errors.BadRequest("Для завершения необходимо закончить все этапы");
        if (status == ParticipantStatus.inProgress && !input.Stages.Any(s => s.StageId == input.CurrentStageId && s.Status == "inProgress")) throw Errors.BadRequest("Выберите текущий этап со статусом inProgress");
        if (input.CurrentStageId != null && plan.All(s => s.Id != input.CurrentStageId)) throw Errors.BadRequest("Текущий этап не принадлежит практике");
        if (status == ParticipantStatus.inProgress && await db.PracticeParticipants.AnyAsync(x => x.StudentId == p.StudentId && x.Id != id && x.Status == ParticipantStatus.inProgress, ct)) throw Errors.Conflict("У студента уже есть текущая практика");
        var rows = await db.ParticipantStages.Where(s => s.ParticipantId == id).ToListAsync(ct);
        foreach (var stage in input.Stages)
        {
            var row = rows.SingleOrDefault(s => s.StageId == stage.StageId);
            if (row == null) { row = new ParticipantStage { Id = Guid.NewGuid(), ParticipantId = id, StageId = stage.StageId }; db.ParticipantStages.Add(row); }
            row.Status = Enum.Parse<StageStatus>(stage.Status);
            row.CompletedHours = stage.CompletedHours;
            row.CompletedAt = row.Status == StageStatus.completed ? row.CompletedAt ?? clock.GetUtcNow() : null;
        }
        p.Status = status;
        p.CurrentStageId = input.CurrentStageId;
        var total = plan.Sum(s => s.PlannedHours ?? 0);
        p.ProgressPercent = total == 0 ? 0 : (int)Math.Round(input.Stages.Sum(s => s.CompletedHours) * 100.0 / total);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new { p.Id, p.Status, p.CurrentStageId, p.ProgressPercent };
    }

    public async Task<object> PlacementAsync(Guid id, PlacementInput input, CancellationToken ct)
    {
        var p = await ParticipantAsync(id, ct);
        if (input.OrganizationId is { } org && !await db.Organizations.AnyAsync(o => o.Id == org, ct)) throw Errors.NotFound("Организация не найдена");
        p.OrganizationId = input.OrganizationId;
        p.ExternalSupervisorName = input.ExternalSupervisorName;
        p.ExternalSupervisorPosition = input.ExternalSupervisorPosition;
        p.ExternalSupervisorPhone = input.ExternalSupervisorPhone;
        await db.SaveChangesAsync(ct);
        return p;
    }

    public async Task<object> DiaryReviewAsync(Guid id, string? mark, CancellationToken ct)
    {
        var entry = await db.DiaryEntries.SingleOrDefaultAsync(e => e.Id == id, ct) ?? throw Errors.NotFound("Запись дневника не найдена");
        await ParticipantAsync(entry.ParticipantId, ct);
        entry.SupervisorMark = mark;
        await db.SaveChangesAsync(ct);
        return entry;
    }

    public async Task<object> TaskStatusAsync(Guid id, string status, CancellationToken ct)
    {
        var task = await db.Tasks.SingleOrDefaultAsync(t => t.Id == id, ct) ?? throw Errors.NotFound("Задание не найдено");
        if (task.ParticipantId is not { } participantId) throw Errors.NotFound("Участник задания не найден");
        var participant = await ParticipantAsync(participantId, ct);
        if (!Enum.TryParse<PracticeManager.Staff.Domain.Enums.TaskStatus>(status, out var target) || !Enum.IsDefined(target)) throw Errors.BadRequest("Недопустимый статус задания");
        if (target is PracticeManager.Staff.Domain.Enums.TaskStatus.accepted or PracticeManager.Staff.Domain.Enums.TaskStatus.returned)
            throw Errors.Conflict("Для решения проверки используйте review с комментарием");
        task.Status = target;
        var student = await db.Students.FirstOrDefaultAsync(s => s.Id == participant.StudentId, ct);
        if (student is not null)
            db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(), StudentId = student.Id, Title = "Статус задания изменён",
                Message = $"Задание «{task.Title}»: {StatusLabels.Get(target)}.", Link = "/tasks",
                CreatedAt = clock.GetUtcNow()
            });
        await db.SaveChangesAsync(ct);
        return new { ok = true, task.Id, task.Status, statusLabel = StatusLabels.Get(task.Status) };
    }
}

public sealed record CommentInput(string Kind, string Summary, string? FullText, int? VersionNumber);
public sealed record AssignmentTemplateInput(string Title, string InstructorContent, string? Requirements, Guid? PracticeTypeId, Guid? CurriculumPracticeId);
public sealed record ReportReviewInput(string Decision, string? Comment);
public sealed record ProgressInput(string Status, Guid? CurrentStageId, IReadOnlyList<StageProgressInput> Stages);
public sealed record StageProgressInput(Guid StageId, string Status, int CompletedHours);
public sealed record PlacementInput(Guid? OrganizationId, string? ExternalSupervisorName, string? ExternalSupervisorPosition, string? ExternalSupervisorPhone);
