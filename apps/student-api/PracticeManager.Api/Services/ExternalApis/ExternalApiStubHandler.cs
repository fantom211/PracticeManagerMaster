using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using PracticeManager.Api.Contracts;
using PracticeManager.Api.Data;

namespace PracticeManager.Api.Services.ExternalApis;

// DB-backed fixtures stay behind the HTTP boundary; clients never bypass their transport.
public sealed class ExternalApiStubHandler(IServiceScopeFactory scopes, string source,
    ILogger<ExternalApiStubHandler> logger) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var segments = request.RequestUri!.AbsolutePath.Trim('/').Split('/');
        logger.LogInformation("External API STUB {Source}: {Method} {Path}", source, request.Method, request.RequestUri.AbsolutePath);
        if (source == "Teacher" && request.Method == HttpMethod.Post && request.RequestUri.AbsolutePath == "/api/v1/student-events")
        {
            var change = await request.Content!.ReadFromJsonAsync<StudentChangeEvent>(cancellationToken: ct);
            if (change == null) return new HttpResponseMessage(HttpStatusCode.BadRequest);
            logger.LogInformation("Teacher STUB acknowledged event {EventId} ({Kind}); no external backend was called.", change.EventId, change.Kind);
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        }
        if (request.Method != HttpMethod.Get || segments.Length != 5 || segments[0] != "api" || segments[1] != "v1" ||
            segments[2] != "students" || !Guid.TryParse(segments[3], out var studentId))
            return new HttpResponseMessage(HttpStatusCode.NotFound);

        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var participants = await StudentWorkspaceService.Query(db, studentId).AsNoTracking().ToListAsync(ct);
        if (source == "Academic" && segments[4] == "academic-snapshot")
        {
            var student = await db.Students.Include(s => s.Group)!.ThenInclude(g => g!.Specialty)
                .AsNoTracking().FirstOrDefaultAsync(s => s.Id == studentId, ct);
            if (student == null) return new HttpResponseMessage(HttpStatusCode.NotFound);
            var g = student.Group!;
            var profile = new AcademicProfile(student.Id, student.LastName, student.FirstName, student.MiddleName,
                student.FullNameDative, student.FullNameGenitive, student.StudentNumber, student.Phone, student.Email,
                g.Id, g.Name, g.AdmissionYear, g.GraduationYear, g.SpecialtyId, g.Specialty!.Code, g.Specialty.Name);
            var plans = participants.Select(p => new AcademicPracticePlan(p.Id, p.PracticeId, p.Practice!.Name,
                p.Practice.PracticeType?.Name ?? "", p.Practice.Module?.Code ?? "", p.Practice.Module?.Name ?? "",
                p.Practice.StartDate, p.Practice.EndDate, p.Practice.Hours ?? 0,
                p.Practice.Stages.Where(s => !s.IsArchived).Select(s => new AcademicStageInput(s.Id, s.Order, s.Name, s.Course ?? 0, s.Semester ?? 0,
                    s.PlannedStart, s.PlannedEnd, s.PlannedHours ?? 0)).ToList())).ToList();
            return Json(new AcademicStudentSnapshot(studentId, profile, plans));
        }
        if (source == "Teacher" && segments[4] == "teaching-snapshot")
        {
            var states = participants.Select(p =>
            {
                var detail = StudentWorkspaceService.BuildDetail(p, DateOnly.FromDateTime(DateTime.UtcNow));
                return new TeacherParticipantState(p.Id, StatusLabels.CamelCase(p.Practice!.Status), p.CurrentStageId,
                    p.StageProgress.Where(s => s.Stage?.IsArchived != true).Select(s => new TeacherStageInput(s.StageId, StatusLabels.CamelCase(s.Status), s.CompletedHours ?? 0)).ToList(),
                    detail.Organization, new ExternalTeacherProfile(p.Practice.TeacherId ?? Guid.Empty, p.Practice.Teacher!.LastName,
                        p.Practice.Teacher.FirstName, p.Practice.Teacher.MiddleName, p.Practice.Teacher.Position, p.Practice.Teacher.Phone),
                    detail.OrganizationSupervisor, detail.Assignment, detail.Assessment,
                    p.Tasks.Select(t => new TaskItem(t.Id, t.Title, t.Description, t.Deadline ?? default, StatusLabels.CamelCase(t.Status),
                        StatusLabels.Task(t.Status), t.TeacherComment, t.IsGroup)).ToList(),
                    p.Documents.Where(d => d.DeletedAt == null).Select(d => new TeacherDocumentState(d.Id, d.CurrentVersion?.VersionNumber,
                        StatusLabels.CamelCase(d.Status), StatusLabels.CamelCase(d.PrintStatus), d.DueDate,
                        DocumentDtoMapper.ToCommentDtos(d.Comments))).ToList());
            }).ToList();
            return Json(new TeacherStudentSnapshot(studentId, states));
        }
        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private static HttpResponseMessage Json<T>(T value) => new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };
}
