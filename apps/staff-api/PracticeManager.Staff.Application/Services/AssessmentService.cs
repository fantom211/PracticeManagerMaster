using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Application.Dtos;
using PracticeManager.Staff.Application.Json;
using PracticeManager.Staff.Domain.Entities;
using PracticeManager.Staff.Domain.Enums;

namespace PracticeManager.Staff.Application.Services;

public sealed class AssessmentService : IAssessmentService
{
    private static readonly string[] Grades = ["5", "4", "3", "2", "зачтено", "не зачтено"];
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly TimeProvider _clock;

    public AssessmentService(IAppDbContext db, ICurrentUser user, TimeProvider clock)
    {
        _db = db;
        _user = user;
        _clock = clock;
    }

    private IQueryable<Assessment> Scoped()
    {
        if (_user.IsAdmin) return _db.Assessments;
        var visible = from p in _db.PracticeParticipants
                      join practice in _db.Practices.Where(x => x.TeacherId == _user.TeacherId) on p.PracticeId equals practice.Id
                      select p.Id;
        return _db.Assessments.Where(a => visible.Contains(a.ParticipantId));
    }

    private async Task<PracticeParticipant> ScopedParticipantAsync(Guid id, CancellationToken ct)
        => await (from p in _db.PracticeParticipants
                  join practice in _db.Practices on p.PracticeId equals practice.Id
                  where p.Id == id && (_user.IsAdmin || practice.TeacherId == _user.TeacherId)
                  select p).FirstOrDefaultAsync(ct) ?? throw Errors.NotFound("Участник практики не найден");

    public async Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default)
    {
        var query = Scoped().AsNoTracking().AsQueryable();
        if (filters.TryGetValue("participantId", out var participant) && Guid.TryParse(participant, out var partId))
            query = query.Where(a => a.ParticipantId == partId);
        if (filters.TryGetValue("practiceId", out var practice) && Guid.TryParse(practice, out var pid))
            query = query.Where(a => _db.PracticeParticipants.Any(p => p.Id == a.ParticipantId && p.PracticeId == pid));
        if (filters.TryGetValue("teacherId", out var teacher) && Guid.TryParse(teacher, out var tid) && _user.IsAdmin)
            query = query.Where(a => _db.Practices.Any(p => p.TeacherId == tid
                && _db.PracticeParticipants.Any(part => part.Id == a.ParticipantId && part.PracticeId == p.Id)));
        if (filters.TryGetValue("result", out var result) && !string.IsNullOrWhiteSpace(result) &&
            Enum.TryParse<AssessmentResult>(result, ignoreCase: true, out var parsedResult))
            query = query.Where(a => a.Result == parsedResult);
        if (filters.TryGetValue("dateFrom", out var from) && DateOnly.TryParse(from, out var df)) query = query.Where(a => a.AssessedAt != null && DateOnly.FromDateTime(a.AssessedAt.Value.DateTime) >= df);
        if (filters.TryGetValue("dateTo", out var to) && DateOnly.TryParse(to, out var dt)) query = query.Where(a => a.AssessedAt != null && DateOnly.FromDateTime(a.AssessedAt.Value.DateTime) <= dt);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(a => a.AssessedAt).Skip(paging.Skip).Take(paging.Take).Cast<object>().ToListAsync(cancellationToken);
        return new PagedResult<object>(items, Math.Max(paging.Page, 1), paging.Take, total);
    }

    public async Task<object?> GetAsync(Guid participantId, CancellationToken cancellationToken = default)
    {
        _ = await ScopedParticipantAsync(participantId, cancellationToken);
        return await _db.Assessments.AsNoTracking().FirstOrDefaultAsync(a => a.ParticipantId == participantId, cancellationToken);
    }

    public async Task<object> UpsertAsync(Guid participantId, JsonElement body, CancellationToken cancellationToken = default)
    {
        var participant = await ScopedParticipantAsync(participantId, cancellationToken);
        var grade = JsonMapper.String(body, "grade");
        var resultText = JsonMapper.String(body, "result");
        if (!Grades.Contains(grade, StringComparer.OrdinalIgnoreCase))
            throw Errors.BadRequest("Допустимые оценки: 5, 4, 3, 2, зачтено, не зачтено", new Dictionary<string, string[]> { ["grade"] = ["Недопустимое значение оценки"] });
        if (!Enum.TryParse<AssessmentResult>(resultText, true, out var result) || result == AssessmentResult.notAssessed)
            throw Errors.BadRequest("Недопустимый результат аттестации");
        if (result == AssessmentResult.passed && grade is "2" or "не зачтено")
            throw Errors.Unprocessable("Положительный результат несовместим с оценкой " + grade);
        if (result == AssessmentResult.failed && grade is "5" or "4" or "зачтено")
            throw Errors.Unprocessable("Отрицательный результат несовместим с оценкой " + grade);

        var assessment = await _db.Assessments.FirstOrDefaultAsync(a => a.ParticipantId == participantId, cancellationToken);
        if (assessment is null)
        {
            assessment = new Assessment
            {
                Id = Guid.NewGuid(), ParticipantId = participantId,
                TeacherId = await _db.Practices.Where(p => p.Id == participant.PracticeId).Select(p => p.TeacherId).FirstOrDefaultAsync(cancellationToken),
                AssessedByUserId = _user.UserId
            };
            _db.Assessments.Add(assessment);
        }
        assessment.Grade = grade;
        assessment.Result = result;
        assessment.Comment = JsonMapper.OptionalString(body, "comment");
        var dateText = JsonMapper.OptionalString(body, "assessedAt");
        assessment.AssessedAt = dateText is null
            ? _clock.GetUtcNow()
            : DateOnly.TryParse(dateText, out var date)
                ? date.ToDateTime(TimeOnly.MinValue).ToUniversalTime()
                : throw Errors.BadRequest("Некорректная дата аттестации");
        assessment.AssessedByUserId = _user.UserId;
        await _db.SaveChangesAsync(cancellationToken);
        return assessment;
    }

    public async Task DeleteAsync(Guid participantId, CancellationToken cancellationToken = default)
    {
        if (!_user.IsAdmin) throw Errors.Forbidden("Удаление аттестации доступно только учебной части");
        var participant = await _db.PracticeParticipants.FindAsync([participantId], cancellationToken)
                          ?? throw Errors.NotFound("Участник практики не найден");
        var practice = await _db.Practices.FindAsync([participant.PracticeId], cancellationToken);
        if (practice?.Status == PracticeStatus.completed) throw Errors.Conflict("Нельзя удалить аттестацию завершённой практики");
        var assessment = await _db.Assessments.FirstOrDefaultAsync(a => a.ParticipantId == participantId, cancellationToken)
                         ?? throw Errors.NotFound("Аттестация не найдена");
        _db.Assessments.Remove(assessment);
        await _db.SaveChangesAsync(cancellationToken);
    }
}
