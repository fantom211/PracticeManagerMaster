using Microsoft.EntityFrameworkCore;
using PracticeManager.Api.Contracts;
using PracticeManager.Api.Data;
using PracticeManager.Api.Domain.Entities;
using PracticeManager.Api.Domain.Enums;

namespace PracticeManager.Api.Services.ExternalApis;

public sealed class ExternalWorkspaceSynchronizer(AppDbContext db, AcademicApiClient academic,
    TeacherApiClient teacher, DocumentStatusPolicy policy)
{
    public async System.Threading.Tasks.Task RefreshAsync(Guid studentId, CancellationToken ct)
    {
        var plan = await academic.GetStudentAsync(studentId, ct);
        var teaching = await teacher.GetStudentAsync(studentId, ct);
        if (plan.StudentId != studentId || teaching.StudentId != studentId || plan.Profile?.Id != studentId ||
            plan.Practices == null || teaching.Participants == null)
            throw new ExternalApiException("Внешний API вернул некорректный снимок студента.");

        var participants = await StudentWorkspaceService.Query(db, studentId).ToListAsync(ct);
        var ids = participants.Select(p => p.Id).ToHashSet();
        if (plan.Practices.Any(p => p == null) || teaching.Participants.Any(p => p == null) ||
            !ids.SetEquals(plan.Practices.Select(p => p.ParticipantId)) ||
            !ids.SetEquals(teaching.Participants.Select(p => p.ParticipantId)) ||
            plan.Practices.Count != ids.Count || teaching.Participants.Count != ids.Count)
            throw new ExternalApiException("Состав практик внешнего API не совпадает с локальными назначениями. Нужен импорт справочников и ID.");
        var student = await db.Students.Include(s => s.Group)!.ThenInclude(g => g!.Specialty)
            .FirstOrDefaultAsync(s => s.Id == studentId, ct)
            ?? throw new ExternalApiException("Не найден локальный профиль студента.");
        var profile = plan.Profile;
        if (student.GroupId != profile.GroupId || student.Group!.SpecialtyId != profile.SpecialtyId ||
            string.IsNullOrWhiteSpace(profile.LastName) || string.IsNullOrWhiteSpace(profile.FirstName))
            throw new ExternalApiException("Сначала необходимо импортировать группу и специальность студента.");

        student.LastName = profile.LastName;
        student.FirstName = profile.FirstName;
        student.MiddleName = profile.MiddleName;
        student.FullNameDative = profile.FullNameDative;
        student.FullNameGenitive = profile.FullNameGenitive;
        student.StudentNumber = profile.StudentNumber;
        student.Phone = profile.Phone;
        student.Email = profile.Email;
        student.Group.Name = profile.GroupName;
        student.Group.AdmissionYear = profile.AdmissionYear;
        student.Group.GraduationYear = profile.GraduationYear;
        student.Group.Specialty!.Code = profile.SpecialtyCode;
        student.Group.Specialty.Name = profile.SpecialtyName;

        foreach (var participant in participants)
        {
            ApplyPlan(participant, plan.Practices.Single(p => p.ParticipantId == participant.Id));
            ApplyTeaching(participant, teaching.Participants.Single(p => p.ParticipantId == participant.Id));
        }
        // Save the two external projections together, before student status checks and SQL filters.
        await db.SaveChangesAsync(ct);
    }

    private void ApplyPlan(PracticeParticipant participant, AcademicPracticePlan source)
    {
        var practice = participant.Practice!;
        if (source.PracticeId != practice.Id || source.StartDate > source.EndDate || source.Hours < 0 ||
            source.Stages == null || source.Stages.Any(s => s == null) ||
            source.Stages.Select(s => s.Order).Distinct().Count() != source.Stages.Count ||
            source.Stages.Select(s => s.Id).Distinct().Count() != source.Stages.Count ||
            source.Stages.Any(s => s.Id == Guid.Empty || s.Order < 1 || string.IsNullOrWhiteSpace(s.Name) ||
                s.PlannedHours < 0 || s.PlannedStart > s.PlannedEnd || s.PlannedStart < source.StartDate || s.PlannedEnd > source.EndDate) ||
            source.Stages.Sum(s => (long)s.PlannedHours) != source.Hours)
            throw new ExternalApiException("Учебная часть вернула некорректный план практики.");
        practice.Name = source.Name;
        practice.PracticeType!.Name = source.TypeName;
        practice.StartDate = source.StartDate;
        practice.EndDate = source.EndDate;
        practice.Hours = source.Hours;
        if (practice.Module != null)
        {
            practice.Module.Code = source.ModuleCode;
            practice.Module.Name = source.ModuleName;
            practice.ProfessionalModule = $"{source.ModuleCode} {source.ModuleName}";
        }
        foreach (var stage in practice.Stages) stage.IsArchived = !source.Stages.Any(s => s.Id == stage.Id);
        foreach (var item in source.Stages)
        {
            var stage = practice.Stages.FirstOrDefault(s => s.Id == item.Id);
            if (stage == null)
            {
                stage = new PracticeStage { Id = item.Id, PracticeId = practice.Id };
                practice.Stages.Add(stage);
                db.PracticeStages.Add(stage);
            }
            stage.IsArchived = false;
            stage.Order = item.Order;
            stage.Name = item.Name;
            stage.Course = item.Course;
            stage.Semester = item.Semester;
            stage.PlannedStart = item.PlannedStart;
            stage.PlannedEnd = item.PlannedEnd;
            stage.PlannedHours = item.PlannedHours;
        }
    }

    private void ApplyTeaching(PracticeParticipant participant, TeacherParticipantState source)
    {
        if (source.Stages == null || source.Documents == null || source.Tasks == null ||
            source.Organization == null || source.CollegeSupervisor == null || source.OrganizationSupervisor == null ||
            source.Stages.Any(s => s == null) || source.Documents.Any(d => d == null || d.Comments == null) ||
            source.Tasks.Any(t => t == null) ||
            source.Stages.Select(s => s.StageId).Distinct().Count() != source.Stages.Count ||
            source.Documents.Select(d => d.Id).Distinct().Count() != source.Documents.Count ||
            source.Tasks.Select(t => t.Id).Distinct().Count() != source.Tasks.Count ||
            source.Stages.Any(s => !participant.Practice!.Stages.Any(p => p.Id == s.StageId && !p.IsArchived && s.CompletedHours >= 0 && s.CompletedHours <= p.PlannedHours)) ||
            source.CurrentStageId.HasValue && !participant.Practice!.Stages.Any(s => s.Id == source.CurrentStageId && !s.IsArchived))
            throw new ExternalApiException("Преподаватель вернул некорректное состояние практики.");

        participant.Practice!.Status = Parse<ParticipantStatus>(source.Status);
        participant.Status = participant.Practice.Status;
        participant.CurrentStageId = source.CurrentStageId;
        foreach (var item in source.Stages)
        {
            var progress = participant.StageProgress.FirstOrDefault(s => s.StageId == item.StageId);
            if (progress == null)
            {
                progress = new ParticipantStage { Id = Guid.NewGuid(), ParticipantId = participant.Id, StageId = item.StageId };
                participant.StageProgress.Add(progress);
                db.ParticipantStages.Add(progress);
            }
            progress.Status = Parse<StageStatus>(item.Status);
            progress.CompletedHours = item.CompletedHours;
            progress.CompletedAt = progress.Status == StageStatus.Completed ? progress.CompletedAt ?? DateTimeOffset.UtcNow : null;
        }
        var plannedPracticeHours = participant.Practice.Hours ?? 0;
        participant.ProgressPercent = plannedPracticeHours > 0
            ? Math.Clamp((int)Math.Round(participant.StageProgress.Where(s => s.Stage?.IsArchived != true).Sum(s => (double)(s.CompletedHours ?? 0)) * 100 / plannedPracticeHours), 0, 100)
            : 0;
        participant.Organization!.Name = source.Organization.Name;
        participant.Organization.ActualAddress = source.Organization.Address;
        participant.Organization.Phone = source.Organization.Phone;
        participant.Organization.Email = source.Organization.Email;
        participant.Organization.Inn = source.Organization.Inn;
        participant.Organization.ContactPerson = source.Organization.ContactPerson;
        if (participant.Practice.TeacherId != source.CollegeSupervisor.Id)
            throw new ExternalApiException("Сначала необходимо импортировать назначение руководителя.");
        participant.Practice.Teacher!.LastName = source.CollegeSupervisor.LastName;
        participant.Practice.Teacher.FirstName = source.CollegeSupervisor.FirstName;
        participant.Practice.Teacher.MiddleName = source.CollegeSupervisor.MiddleName;
        participant.Practice.Teacher.Position = source.CollegeSupervisor.Position;
        participant.Practice.Teacher.Phone = source.CollegeSupervisor.Phone;
        participant.ExternalSupervisorName = source.OrganizationSupervisor.FullName;
        participant.ExternalSupervisorPosition = source.OrganizationSupervisor.Position;
        participant.ExternalSupervisorPhone = source.OrganizationSupervisor.Phone;

        if (source.Assignment is { } assignment)
        {
            if (participant.Assignment != null && participant.Assignment.Id != assignment.Id)
                throw new ExternalApiException("Задание изменило ID: требуется отдельная операция перевыдачи.");
            participant.Assignment ??= new ParticipantAssignment { Id = assignment.Id, ParticipantId = participant.Id };
            participant.Assignment.Title = assignment.Title;
            participant.Assignment.InstructorContent = assignment.InstructorContent;
            participant.Assignment.Requirements = assignment.Requirements;
            participant.Assignment.TemplateVersion = assignment.TemplateVersion;
            participant.Assignment.AssignedAt = assignment.AssignedAt;
            // CompletedTasks/AcquiredSkills/DidacticUnits and report timestamps belong to the student.
        }
        if (source.Assessment is { } assessment)
        {
            participant.Assessment ??= new Assessment { Id = Guid.NewGuid(), ParticipantId = participant.Id, TeacherId = participant.Practice.TeacherId };
            participant.Assessment.Grade = assessment.Grade;
            participant.Assessment.Result = Parse<AssessmentResult>(assessment.Result);
            participant.Assessment.Comment = assessment.Comment;
            if (participant.Assessment.AssessedAt == null ||
                DateOnly.FromDateTime(participant.Assessment.AssessedAt.Value.UtcDateTime) != assessment.Date)
                participant.Assessment.AssessedAt = assessment.Date?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            participant.Result = participant.Assessment.Result;
        }
        foreach (var item in source.Tasks)
        {
            var task = participant.Tasks.FirstOrDefault(t => t.Id == item.Id);
            if (task == null)
            {
                task = new Domain.Entities.Task { Id = item.Id, ParticipantId = participant.Id, CreatedAt = DateTimeOffset.UtcNow };
                participant.Tasks.Add(task);
                db.Tasks.Add(task);
            }
            task.Title = item.Title;
            task.Description = item.Description;
            task.Deadline = item.Deadline;
            task.Status = Parse<Domain.Enums.TaskStatus>(item.Status);
            task.TeacherComment = item.TeacherComment;
            task.IsGroup = item.IsGroup;
        }
        foreach (var item in source.Documents)
        {
            var document = participant.Documents.FirstOrDefault(d => d.Id == item.Id)
                ?? throw new ExternalApiException("Преподаватель вернул неизвестный документ.");
            if (document.DeletedAt != null) continue;
            // An old review must not overwrite a freshly uploaded or submitted student version.
            if (document.CurrentVersion?.VersionNumber == item.VersionNumber)
            {
                var status = Parse<DocumentStatus>(item.Status);
                if (document.Status == DocumentStatus.Submitted && status is DocumentStatus.Accepted or DocumentStatus.Returned)
                {
                    document.Status = policy.Apply(document.Status, status == DocumentStatus.Accepted
                        ? DocumentTransitionTrigger.Accept : DocumentTransitionTrigger.Return);
                    document.UpdatedAt = DateTimeOffset.UtcNow;
                }
                document.PrintStatus = Parse<PrintStatus>(item.PrintStatus);
            }
            document.DueDate = item.DueDate;
            foreach (var comment in item.Comments)
            {
                if (comment == null || comment.DocumentId != document.Id || comment.Id == Guid.Empty)
                    throw new ExternalApiException("Некорректный комментарий преподавателя.");
                if (document.Comments.Any(c => c.Id == comment.Id)) continue;
                document.Comments.Add(new TeacherComment
                {
                    Id = comment.Id, DocumentId = document.Id, VersionNumber = comment.VersionNumber,
                    AuthorName = comment.AuthorName, AuthorRole = comment.AuthorRole, Kind = comment.Kind,
                    Summary = comment.Summary, FullText = comment.FullText, CreatedAt = comment.CreatedAt
                });
            }
        }
    }

    private static T Parse<T>(string value) where T : struct, Enum
    {
        foreach (var item in Enum.GetValues<T>())
            if (StatusLabels.CamelCase(item) == value) return item;
        throw new ExternalApiException($"Внешний API вернул неизвестный статус {typeof(T).Name}.");
    }
}
