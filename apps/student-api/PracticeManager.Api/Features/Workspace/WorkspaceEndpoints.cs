using Microsoft.EntityFrameworkCore;
using PracticeManager.Api.Contracts;
using PracticeManager.Api.Data;
using PracticeManager.Api.Services;

namespace PracticeManager.Api.Features.Workspace;

public static class WorkspaceEndpoints
{
    public static void MapWorkspaceEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dashboard", async (AppDbContext db, CurrentStudentProvider current) =>
        {
            var today = Today();
            var participants = await StudentWorkspaceService.LoadAsync(db, current.StudentId);
            var notifications = await db.Notifications
                .Where(n => n.StudentId == current.StudentId)
                .OrderByDescending(n => n.CreatedAt)
                .Take(5)
                .ToListAsync();

            return Results.Ok(StudentWorkspaceService.BuildDashboard(participants, notifications, today));
        })
        .WithName("GetStudentDashboard")
        .WithTags("Workspace");

        app.MapGet("/api/internships", async (AppDbContext db, CurrentStudentProvider current) =>
        {
            var participants = await StudentWorkspaceService.LoadAsync(db, current.StudentId);
            return Results.Ok(StudentWorkspaceService.BuildInternships(participants, Today()));
        })
        .WithName("GetStudentInternships")
        .WithTags("Workspace");

        app.MapGet("/api/internships/{participantId:guid}", async (Guid participantId, AppDbContext db, CurrentStudentProvider current) =>
        {
            var participant = await StudentWorkspaceService.Query(db, current.StudentId)
                .FirstOrDefaultAsync(p => p.Id == participantId);
            if (participant == null)
            {
                return Results.NotFound(new { detail = "Практика не найдена." });
            }

            return Results.Ok(StudentWorkspaceService.BuildDetail(participant, Today()));
        })
        .WithName("GetStudentInternshipDetail")
        .WithTags("Workspace");

        app.MapPut("/api/internships/{participantId:guid}/assignment/report", async (
            Guid participantId,
            UpdateAssignmentReportRequest request,
            AppDbContext db,
            CurrentStudentProvider current,
            TeacherNotificationWriter notifications) =>
        {
            var participant = await db.PracticeParticipants
                .Include(p => p.Assignment)
                .FirstOrDefaultAsync(p => p.Id == participantId && p.StudentId == current.StudentId);
            if (participant == null)
            {
                return Results.NotFound(new { detail = "Практика не найдена." });
            }

            if (participant.Assignment == null)
            {
                return Results.NotFound(new { detail = "Задание не найдено." });
            }

            if (participant.Assignment.ReportSubmittedAt != null)
            {
                return Results.Problem(
                    detail: "Отчёт по заданию уже отправлен и не может быть изменён.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            participant.Assignment.CompletedTasks = Normalize(request.CompletedTasks);
            participant.Assignment.AcquiredSkills = Normalize(request.AcquiredSkills);
            participant.Assignment.DidacticUnits = Normalize(request.DidacticUnits);
            participant.Assignment.ReportUpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
            await notifications.WriteForParticipantAsync(participantId, "Отчёт по заданию обновлён",
                "Студент обновил отчёт по заданию", $"/participants/{participantId}");

            var reloaded = await StudentWorkspaceService.Query(db, current.StudentId)
                .FirstAsync(p => p.Id == participantId);
            return Results.Ok(StudentWorkspaceService.BuildDetail(reloaded, Today()).Assignment);
        })
        .WithName("UpdateAssignmentReport")
        .WithTags("Workspace");

        app.MapPost("/api/internships/{participantId:guid}/assignment/report/submit", async (
            Guid participantId,
            AppDbContext db,
            CurrentStudentProvider current,
            TeacherNotificationWriter notifications) =>
        {
            var participant = await db.PracticeParticipants
                .Include(p => p.Assignment)
                .FirstOrDefaultAsync(p => p.Id == participantId && p.StudentId == current.StudentId);
            if (participant == null)
            {
                return Results.NotFound(new { detail = "Практика не найдена." });
            }

            if (participant.Assignment == null)
            {
                return Results.NotFound(new { detail = "Задание не найдено." });
            }

            if (participant.Assignment.ReportSubmittedAt != null)
            {
                return Results.Problem(detail: "Отчёт по заданию уже отправлен.", statusCode: StatusCodes.Status409Conflict);
            }

            if (string.IsNullOrWhiteSpace(participant.Assignment.CompletedTasks)
                && string.IsNullOrWhiteSpace(participant.Assignment.AcquiredSkills)
                && string.IsNullOrWhiteSpace(participant.Assignment.DidacticUnits))
            {
                return Results.Problem(
                    detail: "Заполните хотя бы одно поле отчёта перед отправкой.",
                    statusCode: StatusCodes.Status409Conflict);
            }

            participant.Assignment.ReportSubmittedAt = DateTimeOffset.UtcNow;
            participant.Assignment.ReportUpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
            await notifications.WriteForParticipantAsync(participantId, "Отчёт по заданию отправлен",
                "Студент отправил отчёт по заданию на проверку", $"/participants/{participantId}");

            var reloaded = await StudentWorkspaceService.Query(db, current.StudentId)
                .FirstAsync(p => p.Id == participantId);
            return Results.Ok(StudentWorkspaceService.BuildDetail(reloaded, Today()).Assignment);
        })
        .WithName("SubmitAssignmentReport")
        .WithTags("Workspace");

        app.MapGet("/api/assignments", async (AppDbContext db, CurrentStudentProvider current) =>
        {
            var participants = await StudentWorkspaceService.LoadAsync(db, current.StudentId);
            return Results.Ok(StudentWorkspaceService.BuildAssignments(participants));
        })
        .WithName("GetStudentAssignments")
        .WithTags("Workspace");

        app.MapGet("/api/outstanding", async (AppDbContext db, CurrentStudentProvider current) =>
        {
            var participants = await StudentWorkspaceService.LoadAsync(db, current.StudentId);
            var items = await StudentWorkspaceService.BuildOutstandingAsync(db, participants, Today());
            return Results.Ok(new OutstandingResponse(items));
        })
        .WithName("GetOutstandingRequirements")
        .WithTags("Workspace");

        app.MapGet("/api/progress", async (AppDbContext db, CurrentStudentProvider current) =>
        {
            var participants = await StudentWorkspaceService.LoadAsync(db, current.StudentId);
            return Results.Ok(StudentWorkspaceService.BuildProgress(participants, Today()));
        })
        .WithName("GetStudentProgress")
        .WithTags("Workspace");
    }

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
