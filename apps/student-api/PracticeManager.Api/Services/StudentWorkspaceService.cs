using Microsoft.EntityFrameworkCore;
using PracticeManager.Api.Contracts;
using PracticeManager.Api.Data;
using PracticeManager.Api.Domain.Entities;
using PracticeManager.Api.Domain.Enums;

namespace PracticeManager.Api.Services;

/// <summary>
/// Read model for the reworked student workspace. All numbers are derived from persisted
/// stages, documents, hours and assignments; nothing is invented on the client.
/// </summary>
public static class StudentWorkspaceService
{
    private sealed record ModuleInfo(Guid? Id, string Code, string Name, int Order);

    public static IQueryable<PracticeParticipant> Query(AppDbContext db, Guid studentId)
    {
        return db.PracticeParticipants
            .Where(p => p.StudentId == studentId)
            .Include(p => p.Practice).ThenInclude(pr => pr!.PracticeType)
            .Include(p => p.Practice).ThenInclude(pr => pr!.Teacher)
            .Include(p => p.Practice).ThenInclude(pr => pr!.Group).ThenInclude(g => g!.Specialty)
            .Include(p => p.Practice).ThenInclude(pr => pr!.Stages)
            .Include(p => p.Practice).ThenInclude(pr => pr!.CurriculumPractice)
                .ThenInclude(cp => cp!.ProfessionalModule)
            .Include(p => p.Organization)
            .Include(p => p.StageProgress).ThenInclude(sp => sp.Stage)
            .Include(p => p.Assessment)
            .Include(p => p.CurrentStage)
            .Include(p => p.Assignment)
            .Include(p => p.Tasks)
            .Include(p => p.Documents).ThenInclude(d => d.DocumentType)
            .Include(p => p.Documents).ThenInclude(d => d.PracticeStage)
            .Include(p => p.Documents).ThenInclude(d => d.CurrentVersion)
            .Include(p => p.Documents).ThenInclude(d => d.Comments)
            .AsSplitQuery();
    }

    public static async Task<List<PracticeParticipant>> LoadAsync(AppDbContext db, Guid studentId)
    {
        var participants = await Query(db, studentId).ToListAsync();
        return participants
            .OrderByDescending(p => p.Practice!.EndDate)
            .ThenBy(p => p.Practice!.Name)
            .ToList();
    }

    /// <summary>
    /// A practice is current only when the instructor has started it. Calendar dates and
    /// curriculum membership alone do not make a practice current.
    /// </summary>
    public static bool IsCurrent(PracticeParticipant participant) =>
        participant.Status == ParticipantStatus.InProgress;

    public static bool IsUpcoming(PracticeParticipant participant) =>
        participant.Status is ParticipantStatus.Assigned or ParticipantStatus.NotStarted;

    public static bool IsActive(PracticeParticipant participant) =>
        IsCurrent(participant) || IsUpcoming(participant);

    public static bool IsCompleted(PracticeParticipant participant) =>
        participant.Status is ParticipantStatus.Completed or ParticipantStatus.Failed;

    public static InternshipSummary BuildSummary(PracticeParticipant participant, DateOnly today)
    {
        var practice = participant.Practice!;
        var module = ResolveModule(practice);
        var stages = StageRows(participant, today);
        var completedStages = stages.Count(s => s.Status == StageStatus.Completed);
        var documents = VisibleDocuments(participant);
        var outstanding = documents.Count(d => IsOutstanding(d, participant));
        var practiceCode = ResolvePracticeCode(practice);
        var currentStage = stages.FirstOrDefault(s => s.Status == StageStatus.InProgress)?.Name;
        currentStage ??= IsActive(participant) ? stages.FirstOrDefault()?.Name : null;

        return new InternshipSummary(
            participant.Id,
            practice.Name,
            practice.PracticeType?.Name ?? "—",
            practiceCode.Code,
            practiceCode.Kind,
            practiceCode.Index,
            module.Id,
            module.Code,
            module.Name,
            practice.StartDate,
            practice.EndDate,
            participant.Organization?.Name ?? "—",
            StatusLabels.CamelCase(participant.Status),
            StatusLabels.Participant(participant.Status),
            ProgressPercent(participant),
            stages.Count,
            completedStages,
            stages.Count(s => s.Status == StageStatus.InProgress),
            stages.Count(s => s.HasProblems),
            documents.Count,
            documents.Count(d => d.Status == DocumentStatus.Accepted),
            outstanding,
            IsActive(participant) ? currentStage : null,
            participant.Assessment?.Grade,
            participant.Assessment == null ? null : StatusLabels.Result(participant.Assessment.Result));
    }

    public static InternshipsResponse BuildInternships(IEnumerable<PracticeParticipant> participants, DateOnly today)
    {
        var summaries = participants.Select(p => BuildSummary(p, today)).ToList();
        var groups = summaries
            .Where(s => s.ModuleId.HasValue || !string.IsNullOrWhiteSpace(s.ModuleCode))
            .GroupBy(s => new { s.ModuleId, s.ModuleCode, s.ModuleName })
            .Select(g =>
            {
                var items = g.OrderByDescending(s => s.DateEnd).ToList();
                return new InternshipModuleGroup(
                    g.Key.ModuleId,
                    g.Key.ModuleCode,
                    g.Key.ModuleName,
                    ModuleOrder(g.Key.ModuleCode),
                    items.Count > 0 && items.All(s => s.Status == "completed"),
                    items.Count,
                    items.Count(s => s.Status == "completed"),
                    items);
            })
            .OrderBy(g => g.Order)
            .ThenBy(g => g.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var groupedIds = groups.SelectMany(g => g.Internships).Select(s => s.ParticipantId).ToHashSet();
        var ungrouped = summaries.Where(s => !groupedIds.Contains(s.ParticipantId)).ToList();
        return new InternshipsResponse(groups, ungrouped);
    }

    public static InternshipDetailResponse BuildDetail(PracticeParticipant participant, DateOnly today)
    {
        var practice = participant.Practice!;
        var module = ResolveModule(practice);
        var stages = StageRows(participant, today);
        var completedStages = stages.Count(s => s.Status == StageStatus.Completed);
        var documents = VisibleDocuments(participant);
        var practiceCode = ResolvePracticeCode(practice);

        var otherDocuments = documents
            .Where(d => d.PracticeStageId == null)
            .OrderByDescending(d => d.IsRequired)
            .ThenBy(d => d.DueDate ?? DateOnly.MaxValue)
            .ThenBy(d => d.DocumentType?.Name)
            .Select(ToStageDocument)
            .ToList();

        var organization = participant.Organization;
        var teacher = practice.Teacher;

        List<StageDocumentDto> StageDocuments(StageRow stage) =>
            documents.Where(d => d.PracticeStageId == stage.Id)
                .Select(ToStageDocument)
                .ToList();

        return new InternshipDetailResponse(
            participant.Id,
            practice.Name,
            practice.PracticeType?.Name ?? "—",
            practiceCode.Code,
            practiceCode.Kind,
            practiceCode.Index,
            module.Id,
            module.Code,
            module.Name,
            practice.Group?.Specialty?.Code ?? "—",
            practice.Group?.Specialty?.Name ?? "—",
            practice.StartDate,
            practice.EndDate,
            new OrganizationDetails(
                organization?.Name ?? "—",
                organization?.ActualAddress ?? organization?.LegalAddress,
                organization?.Phone,
                organization?.Email,
                organization?.Inn,
                organization?.ContactPerson),
            new SupervisorInfo(teacher?.FullName ?? "—", teacher?.Position, teacher?.Phone),
            new SupervisorInfo(
                string.IsNullOrWhiteSpace(participant.ExternalSupervisorName) ? "—" : participant.ExternalSupervisorName!,
                participant.ExternalSupervisorPosition,
                participant.ExternalSupervisorPhone),
            StatusLabels.CamelCase(participant.Status),
            StatusLabels.Participant(participant.Status),
            ProgressPercent(participant),
            stages.Count,
            completedStages,
            stages.Count(s => s.Status == StageStatus.InProgress),
            stages.Count(s => s.HasProblems),
            stages.Sum(s => s.PlannedHours),
            stages.Sum(s => s.CompletedHours),
            documents.Count,
            documents.Count(d => d.Status == DocumentStatus.Accepted),
            documents.Count(d => IsOutstanding(d, participant)),
            stages.FirstOrDefault(s => s.Status == StageStatus.InProgress) is { } current
                ? new InternshipStageDto(current.Id, current.Order, current.Course, current.Semester, current.Name, current.Description, current.PlannedStart, current.PlannedEnd, current.PlannedHours, current.CompletedHours, StatusLabels.CamelCase(current.Status), StatusLabels.Stage(current.Status), current.IsOverdue, current.HasProblems, StageDocuments(current))
                : null,
            stages.Select(stage => new InternshipStageDto(
                stage.Id,
                stage.Order,
                stage.Course,
                stage.Semester,
                stage.Name,
                stage.Description,
                stage.PlannedStart,
                stage.PlannedEnd,
                stage.PlannedHours,
                stage.CompletedHours,
                StatusLabels.CamelCase(stage.Status),
                StatusLabels.Stage(stage.Status),
                stage.IsOverdue,
                stage.HasProblems,
                StageDocuments(stage))).ToList(),
            otherDocuments,
            participant.Assignment == null ? null : ToAssignment(participant.Assignment),
            participant.Assessment == null
                ? null
                : new AssessmentInfo(
                    participant.Assessment.Grade,
                    StatusLabels.CamelCase(participant.Assessment.Result),
                    StatusLabels.Result(participant.Assessment.Result),
                    participant.Assessment.AssessedAt == null
                        ? null
                        : DateOnly.FromDateTime(participant.Assessment.AssessedAt.Value.Date),
                    participant.Assessment.Comment));
    }

    public static async Task<List<OutstandingItemDto>> BuildOutstandingAsync(
        AppDbContext db,
        IReadOnlyList<PracticeParticipant> participants,
        DateOnly today)
    {
        var requirements = await db.PracticeTypeDocumentTypes
            .Include(r => r.DocumentType)
            .Where(r => r.IsRequired)
            .ToListAsync();

        var result = new List<OutstandingItemDto>();
        foreach (var participant in participants)
        {
            // Only the practice the instructor has started has actionable requirements.
            if (!IsCurrent(participant))
            {
                continue;
            }

            var practice = participant.Practice!;
            var module = ResolveModule(practice);
            var practiceCode = ResolvePracticeCode(practice);
            var stageName = $"{module.Code} · {practiceCode.Code}";
            var documents = VisibleDocuments(participant);

            foreach (var document in documents.Where(d => IsOutstanding(d, participant)))
            {
                result.Add(new OutstandingItemDto(
                    participant.Id,
                    practice.Name,
                    module.Code,
                    document.Id,
                    document.Name,
                    document.DocumentType?.Code ?? "—",
                    document.DocumentType?.Name ?? document.Name,
                    null,
                    stageName,
                    OutstandingReason(document),
                    StatusLabels.CamelCase(document.Status),
                    StatusLabels.Document(document.Status),
                    StatusLabels.CamelCase(document.PrintStatus),
                    StatusLabels.Print(document.PrintStatus),
                    document.IsRequired));
            }

            // A required type may have no row at all (for example, a newly created active practice).
            if (!IsCurrent(participant))
            {
                continue;
            }

            var existingTypeIds = documents.Select(d => d.DocumentTypeId).ToHashSet();
            foreach (var requirement in requirements.Where(r => r.PracticeTypeId == practice.PracticeTypeId
                         && !existingTypeIds.Contains(r.DocumentTypeId)))
            {
                result.Add(new OutstandingItemDto(
                    participant.Id,
                    practice.Name,
                    module.Code,
                    null,
                    requirement.DocumentType?.Name ?? "Документ",
                    requirement.DocumentType?.Code ?? "—",
                    requirement.DocumentType?.Name ?? "Документ",
                    null,
                    stageName,
                    "Документ не создан",
                    StatusLabels.CamelCase(DocumentStatus.NotUploaded),
                    StatusLabels.Document(DocumentStatus.NotUploaded),
                    StatusLabels.CamelCase(PrintStatus.NotSubmitted),
                    StatusLabels.Print(PrintStatus.NotSubmitted),
                    true));
            }
        }

        return result
            .OrderByDescending(i => i.DocumentId != null)
            .ThenBy(i => i.PracticeName)
            .ThenBy(i => i.StageName)
            .ThenBy(i => i.TypeName)
            .ToList();
    }

    public static AssignmentsResponse BuildAssignments(IReadOnlyList<PracticeParticipant> participants)
    {
        var items = participants
            .Where(p => p.Assignment != null)
            .Select(p =>
            {
                var assignment = p.Assignment!;
                var practice = p.Practice!;
                var module = ResolveModule(practice);
                var hasReport = !string.IsNullOrWhiteSpace(assignment.CompletedTasks)
                    || !string.IsNullOrWhiteSpace(assignment.AcquiredSkills)
                    || !string.IsNullOrWhiteSpace(assignment.DidacticUnits);
                var status = assignment.ReportSubmittedAt != null
                    ? "submitted"
                    : hasReport || assignment.ReportUpdatedAt != null
                        ? "draft"
                        : "notStarted";
                return new AssignmentListItem(
                    p.Id,
                    practice.Name,
                    module.Code,
                    module.Name,
                    p.Organization?.Name ?? "—",
                    practice.StartDate,
                    practice.EndDate,
                    assignment.Id,
                    assignment.Title,
                    assignment.TemplateVersion,
                    assignment.AssignedAt,
                    status,
                    AssignmentStatusLabel(status),
                    hasReport,
                    assignment.ReportUpdatedAt,
                    assignment.ReportSubmittedAt,
                    assignment.ReportSubmittedAt == null);
            })
            .OrderByDescending(i => i.ReportSubmittedAt != null)
            .ThenByDescending(i => i.DateEnd)
            .ToList();

        return new AssignmentsResponse(items);
    }

    private static string AssignmentStatusLabel(string status) => status switch
    {
        "submitted" => "Отправлен",
        "draft" => "Черновик",
        _ => "Не начат"
    };

    public static ProgressResponse BuildProgress(IReadOnlyList<PracticeParticipant> participants, DateOnly today)
    {
        var internships = participants
            .Select(p =>
            {
                var summary = BuildSummary(p, today);
                var stages = StageRows(p, today);
                return new ProgressInternshipDto(
                    p.Id,
                    summary.PracticeName,
                    summary.ModuleCode,
                    summary.ModuleName,
                    summary.Status,
                    summary.StatusLabel,
                    summary.ProgressPercent,
                    summary.StagesTotal,
                    summary.StagesCompleted,
                    summary.StagesInProgress,
                    summary.StagesProblem,
                    summary.DocumentsTotal,
                    summary.DocumentsAccepted,
                    summary.DocumentsOutstanding,
                    stages.Sum(s => s.PlannedHours),
                    stages.Sum(s => s.CompletedHours),
                    summary.Grade,
                    summary.ResultLabel,
                    p.Practice!.StartDate,
                    p.Practice.EndDate);
            })
            .OrderByDescending(i => i.DateEnd)
            .ToList();

        var overall = new ProgressOverallDto(
            internships.Count,
            internships.Count(i => i.Status is "completed" or "failed"),
            internships.Sum(i => i.StagesTotal),
            internships.Sum(i => i.StagesCompleted),
            internships.Sum(i => i.StagesInProgress),
            internships.Sum(i => i.StagesProblem),
            internships.Sum(i => i.DocumentsTotal),
            internships.Sum(i => i.DocumentsAccepted),
            participants.SelectMany(VisibleDocuments).Count(d => d.Status == DocumentStatus.Submitted),
            participants.SelectMany(VisibleDocuments).Count(d => d.Status == DocumentStatus.Returned),
            internships.Sum(i => i.DocumentsOutstanding),
            internships.Sum(i => i.PlannedHours),
            internships.Sum(i => i.CompletedHours),
            ProgressPercent(internships.Sum(i => i.CompletedHours), internships.Sum(i => i.PlannedHours)));

        return new ProgressResponse(overall, internships);
    }

    public static DashboardResponse BuildDashboard(
        IReadOnlyList<PracticeParticipant> participants,
        IReadOnlyList<Notification> notifications,
        DateOnly today)
    {
        var active = participants.Where(IsActive).ToList();
        var current = participants.Where(IsCurrent).ToList();
        var history = participants.Where(IsCompleted).ToList();

        var upcoming = current
            .SelectMany(p => DeadlinesForParticipant(p, today))
            .OrderBy(d => d.Date)
            .Take(8)
            .ToList();

        var problemStages = current
            .SelectMany(p => ProblemStagesForParticipant(p, today))
            .OrderBy(p => p.PlannedEnd ?? DateOnly.MaxValue)
            .ToList();

        var outstandingCount = current
            .SelectMany(p => VisibleDocuments(p).Where(d => IsOutstanding(d, p)))
            .Count();

        var progress = BuildProgress(participants, today);

        var notificationDtos = notifications
            .OrderByDescending(n => n.CreatedAt)
            .Take(5)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.IsRead, n.Link, n.CreatedAt))
            .ToList();

        return new DashboardResponse(
            active.Select(p => BuildDashboardInternship(p, today)).ToList(),
            history.Select(p => BuildDashboardInternship(p, today)).ToList(),
            upcoming,
            notificationDtos,
            problemStages,
            outstandingCount,
            notifications.Count(n => !n.IsRead),
            progress.Overall);
    }

    public static int ProgressPercent(PracticeParticipant participant)
    {
        var stages = StageRows(participant, DateOnly.FromDateTime(DateTime.UtcNow));
        var planned = stages.Sum(s => s.PlannedHours);
        var completed = stages.Sum(s => s.CompletedHours);
        if (planned > 0)
        {
            return ProgressPercent(completed, planned);
        }

        return stages.Count == 0
            ? participant.ProgressPercent
            : (int)Math.Round(stages.Count(s => s.Status == StageStatus.Completed) * 100d / stages.Count);
    }

    private static int ProgressPercent(int completed, int planned) =>
        planned > 0 ? (int)Math.Round(Math.Clamp(completed, 0, planned) * 100d / planned) : 0;

    private static DashboardInternshipDto BuildDashboardInternship(PracticeParticipant participant, DateOnly today)
    {
        var summary = BuildSummary(participant, today);
        var problems = ProblemStagesForParticipant(participant, today).ToList();
        var deadlines = DeadlinesForParticipant(participant, today)
            .OrderBy(d => d.Date)
            .ToList();

        return new DashboardInternshipDto(
            summary.ParticipantId,
            summary.PracticeName,
            summary.ModuleCode,
            summary.ModuleName,
            summary.Organization,
            summary.DateStart,
            summary.DateEnd,
            StageRows(participant, today).Sum(s => s.PlannedHours),
            StageRows(participant, today).Sum(s => s.CompletedHours),
            summary.Status,
            summary.StatusLabel,
            summary.ProgressPercent,
            summary.CurrentStage,
            summary.StagesCompleted,
            summary.StagesTotal,
            summary.DocumentsAccepted,
            VisibleDocuments(participant).Count(d => d.Status == DocumentStatus.Submitted),
            summary.DocumentsTotal,
            summary.DocumentsOutstanding,
            deadlines.FirstOrDefault(),
            problems,
            summary.Grade,
            summary.ResultLabel);
    }

    private static IEnumerable<DeadlineDto> DeadlinesForParticipant(PracticeParticipant participant, DateOnly today)
    {
        var practice = participant.Practice!;

        foreach (var document in VisibleDocuments(participant)
                     .Where(d => d.DueDate.HasValue
                         && d.Status != DocumentStatus.Accepted
                         && d.PrintStatus != PrintStatus.Accepted)
                     .OrderBy(d => d.DueDate))
        {
            yield return new DeadlineDto(
                document.DueDate!.Value,
                document.Name,
                document.DueDate.Value.DayNumber - today.DayNumber,
                participant.Id,
                practice.Name,
                "document");
        }
    }

    private static IEnumerable<ProblemStageDto> ProblemStagesForParticipant(PracticeParticipant participant, DateOnly today)
    {
        var practice = participant.Practice!;
        foreach (var document in VisibleDocuments(participant))
        {
            var returned = document.Status == DocumentStatus.Returned || document.PrintStatus == PrintStatus.Returned;
            var overdue = document.DueDate.HasValue
                && document.DueDate.Value < today
                && document.Status != DocumentStatus.Accepted;

            if (!overdue && !returned) continue;

            var reason = overdue && returned
                ? "Срок истёк, документ возвращён на доработку"
                : overdue
                    ? "Срок сдачи документа истёк"
                    : "Документ возвращён на доработку";

            yield return new ProblemStageDto(
                participant.Id,
                practice.Name,
                document.Id,
                document.PracticeStage is { } stage
                    ? $"{ResolvePracticeCode(practice).Code}.{stage.Order}"
                    : ResolvePracticeCode(practice).Code,
                document.Name,
                reason,
                document.DueDate);
        }
    }

    /// <summary>
    /// Practice sub-tab code such as "УП01" or "ПП02". The kind comes from the practice
    /// type and the number matches the professional module: ПМ01 contains УП01 and ПП01.
    /// </summary>
    private static (string Kind, int Index, string Code) ResolvePracticeCode(Practice practice)
    {
        var typeName = practice.PracticeType?.Name ?? "";
        var kind = typeName.StartsWith("Учеб", StringComparison.OrdinalIgnoreCase) ? "УП" : "ПП";

        var index = 1;
        var curriculumPractice = practice.CurriculumPractice;
        var module = curriculumPractice?.ProfessionalModule;
        if (module != null)
        {
            var moduleDigits = new string(module.Code.Where(char.IsDigit).ToArray());
            if (int.TryParse(moduleDigits, out var moduleNumber)) index = moduleNumber;
        }

        return (kind, index, $"{kind}{index:00}");
    }

    private static ModuleInfo ResolveModule(Practice practice)
    {
        var module = practice.CurriculumPractice?.ProfessionalModule;
        if (module != null)
        {
            return new ModuleInfo(module.Id, module.Code, module.Name,
                practice.CurriculumPractice?.Order ?? ModuleOrder(module.Code));
        }

        var raw = practice.ProfessionalModule?.Trim() ?? "";
        var code = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "—";
        var name = raw.StartsWith(code, StringComparison.OrdinalIgnoreCase)
            ? raw[code.Length..].Trim()
            : raw;
        return new ModuleInfo(null, code, string.IsNullOrWhiteSpace(name) ? raw : name, ModuleOrder(code));
    }

    private static int ModuleOrder(string code)
    {
        var digits = new string(code.Where(char.IsDigit).ToArray());
        return int.TryParse(digits, out var value) ? value : 1000;
    }

    private static List<Document> VisibleDocuments(PracticeParticipant participant) =>
        participant.Documents
            .Where(d => d.DeletedAt == null)
            .OrderByDescending(d => d.IsRequired)
            .ThenBy(d => d.DocumentType?.Name)
            .ToList();

    private static bool IsOutstanding(Document document, PracticeParticipant participant) =>
        document.DeletedAt == null
        && document.IsRequired
        && IsCurrent(participant)
        && (document.Status != DocumentStatus.Accepted || document.PrintStatus != PrintStatus.Accepted);

    private static string OutstandingReason(Document document)
    {
        return document.Status switch
        {
            DocumentStatus.NotUploaded => "Документ не заполнен",
            DocumentStatus.Draft => "Документ не отправлен на проверку",
            DocumentStatus.Submitted => "Документ ожидает проверки",
            DocumentStatus.Returned => "Документ возвращён на доработку",
            _ => document.PrintStatus switch
            {
                PrintStatus.NotSubmitted => "Печатная копия не передана",
                PrintStatus.Submitted => "Печатная копия ожидает приёма",
                PrintStatus.Returned => "Печатная копия возвращена",
                _ => "Требование не закрыто"
            }
        };
    }

    private static StageDocumentDto ToStageDocument(Document document)
    {
        var (canGenerate, canUpload, canSubmit) = DocumentDtoMapper.ComputePermissions(document.Status, document.DocumentType?.GenerationEnabled ?? true);
        return new StageDocumentDto(
            document.Id,
            document.Name,
            document.DocumentType?.Code ?? "—",
            document.DocumentType?.Name ?? document.Name,
            StatusLabels.CamelCase(document.Status),
            StatusLabels.Document(document.Status),
            StatusLabels.CamelCase(document.PrintStatus),
            StatusLabels.Print(document.PrintStatus),
            document.IsRequired,
            document.DueDate,
            document.Status == DocumentStatus.NotUploaded ? null : document.UpdatedAt,
            DocumentDtoMapper.ResolveTeacherComment(document),
            canGenerate,
            canUpload,
            canSubmit);
    }

    private static AssignmentDto ToAssignment(ParticipantAssignment assignment) => new(
        assignment.Id,
        assignment.Title,
        assignment.InstructorContent,
        assignment.Requirements,
        assignment.TemplateVersion,
        assignment.AssignedAt,
        assignment.CompletedTasks,
        assignment.AcquiredSkills,
        assignment.DidacticUnits,
        assignment.ReportUpdatedAt,
        assignment.ReportSubmittedAt,
        assignment.ReportSubmittedAt == null);

    private static List<StageRow> StageRows(PracticeParticipant participant, DateOnly today)
    {
        var practice = participant.Practice!;
        var stages = practice.Stages.Where(s => !s.IsArchived).OrderBy(s => s.Order).ToList();
        if (stages.Count == 0)
        {
            return [];
        }

        return stages.Select(stage =>
        {
            var progress = participant.StageProgress.FirstOrDefault(p => p.StageId == stage.Id);
            var status = progress?.Status ?? StageStatus.NotStarted;
            var stageDocuments = VisibleDocuments(participant);
            var returned = stageDocuments.Any(d => d.Status == DocumentStatus.Returned || d.PrintStatus == PrintStatus.Returned);
            return new StageRow(stage.Id, stage.Order, stage.Course ?? 0, stage.Semester ?? 0, stage.Name, stage.Description, stage.PlannedStart, stage.PlannedEnd, stage.PlannedHours ?? 0, progress?.CompletedHours ?? 0, status, stage.PlannedEnd < today && status != StageStatus.Completed, returned);
        }).ToList();
    }

    private sealed record StageRow(
        Guid Id,
        int Order,
        int Course,
        int Semester,
        string Name,
        string? Description,
        DateOnly? PlannedStart,
        DateOnly? PlannedEnd,
        int PlannedHours,
        int CompletedHours,
        StageStatus Status,
        bool IsOverdue,
        bool HasProblems);
}
