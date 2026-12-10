using Microsoft.EntityFrameworkCore;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Application.Dtos;
using PracticeManager.Staff.Domain.Entities;
using PracticeManager.Staff.Domain.Enums;

namespace PracticeManager.Staff.Application.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly TimeProvider _clock;

    public DashboardService(IAppDbContext db, ICurrentUser user, TimeProvider clock)
    {
        _db = db;
        _user = user;
        _clock = clock;
    }

    private IQueryable<Practice> ScopedPractices()
        => _user.IsAdmin ? _db.Practices : _db.Practices.Where(p => p.TeacherId == _user.TeacherId);

    private IQueryable<Guid> ScopedPracticeIds() => ScopedPractices().Select(p => p.Id);

    private IQueryable<Guid> ScopedParticipantIds()
        => _db.PracticeParticipants.Where(p => ScopedPracticeIds().Contains(p.PracticeId)).Select(p => p.Id);

    public async Task<object> SummaryAsync(CancellationToken cancellationToken = default)
    {
        var now = _clock.GetUtcNow();
        var practiceIds = ScopedPracticeIds();
        var participantIds = ScopedParticipantIds();
        var activeParticipants = _db.PracticeParticipants.Where(p => practiceIds.Contains(p.PracticeId)
            && _db.Practices.Any(x => x.Id == p.PracticeId && x.Status == PracticeStatus.active));
        var activePractices = await ScopedPractices().CountAsync(p => p.Status == PracticeStatus.active, cancellationToken);
        var totalStudents = await activeParticipants.CountAsync(cancellationToken);
        var completedStudents = await activeParticipants.CountAsync(p => p.Status == ParticipantStatus.completed, cancellationToken);
        var documentsOnReview = await _db.Documents.CountAsync(d => participantIds.Contains(d.ParticipantId)
            && d.Status == DocumentStatus.submitted
            && _db.PracticeParticipants.Any(p => p.Id == d.ParticipantId
                && _db.Practices.Any(x => x.Id == p.PracticeId && x.Status == PracticeStatus.active)), cancellationToken);
        var missingDocuments = await _db.Documents
            .Where(d => participantIds.Contains(d.ParticipantId) && d.Status == DocumentStatus.notUploaded)
            .Select(d => d.ParticipantId).Distinct().CountAsync(cancellationToken);
        var expiringFrom = DateOnly.FromDateTime(now.DateTime);
        var expiringTo = expiringFrom.AddDays(60);
        var expiringContracts = await _db.Contracts.CountAsync(c => c.Status == ContractStatus.active && c.ValidTo >= expiringFrom && c.ValidTo <= expiringTo, cancellationToken);
        return new
        {
            activePractices,
            totalStudents,
            completedStudents,
            documentsOnReview,
            missingDocuments,
            organizationsWithExpiringContracts = expiringContracts,
            generatedAt = now
        };
    }

    public async Task<object> CurrentPracticesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateOnly.FromDateTime(_clock.GetUtcNow().DateTime);
        var practices = await ScopedPractices().AsNoTracking().Where(p => p.StartDate <= now && p.EndDate >= now || p.Status == PracticeStatus.active)
            .OrderBy(p => p.EndDate).ToListAsync(cancellationToken);
        var result = new List<object>();
        foreach (var practice in practices)
        {
            var participants = await _db.PracticeParticipants.AsNoTracking().Where(p => p.PracticeId == practice.Id).ToListAsync(cancellationToken);
            var group = await _db.StudentGroups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == practice.GroupId, cancellationToken);
            var teacher = await _db.Teachers.AsNoTracking().FirstOrDefaultAsync(t => t.Id == practice.TeacherId, cancellationToken);
            result.Add(new
            {
                practice.Id, practice.Name, practice.Status, statusLabel = StatusLabels.Get(practice.Status),
                group = group?.Name, teacher = teacher is null ? null : string.Join(' ', teacher.LastName, teacher.FirstName, teacher.MiddleName),
                practice.StartDate, practice.EndDate,
                participants = participants.Count,
                completed = participants.Count(p => p.Status == ParticipantStatus.completed)
            });
        }
        return new PagedResult<object>(result, 1, Math.Max(result.Count, 1), result.Count);
    }

    public async Task<object> TeacherAsync(CancellationToken cancellationToken = default)
    {
        var summary = await SummaryAsync(cancellationToken);
        var practices = await ScopedPractices().AsNoTracking().OrderBy(p => p.StartDate).ToListAsync(cancellationToken);
        return new
        {
            summary,
            practices = practices.Select(p => new { p.Id, p.Name, p.Status, p.StartDate, p.EndDate }).ToList(),
            participants = await _db.PracticeParticipants.CountAsync(p => ScopedPracticeIds().Contains(p.PracticeId), cancellationToken),
            pendingReviews = await _db.Documents.CountAsync(d => d.Status == DocumentStatus.submitted && ScopedParticipantIds().Contains(d.ParticipantId), cancellationToken)
        };
    }

    public async Task<object> UpcomingDeadlinesAsync(CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(_clock.GetUtcNow().DateTime);
        var participantIds = ScopedParticipantIds();
        var practiceIds = ScopedPracticeIds();
        var tasks = await _db.Tasks.AsNoTracking()
            .Where(t => t.ParticipantId != null && participantIds.Contains(t.ParticipantId.Value)
                && t.Deadline != null && t.Deadline >= today && t.Status != TaskStatus.accepted)
            .OrderBy(t => t.Deadline).Take(50)
            .Select(t => new { t.Id, t.Title, t.Deadline, t.Status, participantId = t.ParticipantId!.Value })
            .ToListAsync(cancellationToken);
        var documents = await _db.Documents.AsNoTracking()
            .Where(d => participantIds.Contains(d.ParticipantId) && d.DeletedAt == null
                && d.DueDate != null && d.DueDate >= today && d.Status != DocumentStatus.accepted)
            .OrderBy(d => d.DueDate).Take(50)
            .Select(d => new { d.Id, d.Name, d.DueDate, d.Status, d.ParticipantId, d.PracticeStageId })
            .ToListAsync(cancellationToken);
        var practiceRows = await _db.Practices.AsNoTracking()
            .Where(p => practiceIds.Contains(p.Id) && p.EndDate >= today)
            .OrderBy(p => p.EndDate).Take(20)
            .Select(p => new { p.Id, p.Name, date = p.EndDate, p.Status }).ToListAsync(cancellationToken);
        var practices = practiceRows.Select(p => new { p.Id, p.Name, p.date, status = p.Status.ToString() }).ToList();
        return new { tasks, documents, practices, generatedAt = _clock.GetUtcNow() };
    }
}
