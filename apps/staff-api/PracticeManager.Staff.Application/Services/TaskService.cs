using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Application.Dtos;
using PracticeManager.Staff.Application.Json;
using PracticeManager.Staff.Domain.Entities;
using PracticeManager.Staff.Domain.Enums;

namespace PracticeManager.Staff.Application.Services;

public sealed class TaskService : ITaskService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly TimeProvider _clock;

    public TaskService(IAppDbContext db, ICurrentUser user, TimeProvider clock)
    {
        _db = db;
        _user = user;
        _clock = clock;
    }

    private IQueryable<PracticeTask> Scoped()
    {
        if (_user.IsAdmin) return _db.Tasks;
        var visible = from p in _db.PracticeParticipants
                      join practice in _db.Practices.Where(x => x.TeacherId == _user.TeacherId) on p.PracticeId equals practice.Id
                      select p.Id;
        return _db.Tasks.Where(t => t.ParticipantId != null && visible.Contains(t.ParticipantId.Value));
    }

    private async Task<PracticeTask> ScopedTaskAsync(Guid id, CancellationToken ct)
        => await Scoped().FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw Errors.NotFound("Задание не найдено");

    private async Task<PracticeParticipant> ScopedParticipantAsync(Guid id, CancellationToken ct)
        => await (from p in _db.PracticeParticipants
                  join practice in _db.Practices on p.PracticeId equals practice.Id
                  where p.Id == id && (_user.IsAdmin || practice.TeacherId == _user.TeacherId)
                  select p).FirstOrDefaultAsync(ct) ?? throw Errors.NotFound("Участник практики не найден");

    public async Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default)
    {
        var query = Scoped().AsNoTracking().AsQueryable();
        if (filters.TryGetValue("participantId", out var participant) && Guid.TryParse(participant, out var pid)) query = query.Where(t => t.ParticipantId == pid);
        if (filters.TryGetValue("practiceId", out var practice) && Guid.TryParse(practice, out var prid)) query = query.Where(t => t.PracticeId == prid);
        if (filters.TryGetValue("status", out var status) && !string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<TaskStatus>(status, ignoreCase: true, out var parsedStatus))
            query = query.Where(t => t.Status == parsedStatus);
        if (filters.TryGetValue("teacherId", out var teacher) && Guid.TryParse(teacher, out var tid) && _user.IsAdmin) query = query.Where(t => _db.Practices.Any(p => p.Id == t.PracticeId && p.TeacherId == tid));
        if (filters.TryGetValue("overdue", out var overdue) && bool.TryParse(overdue, out var isOverdue))
        {
            var today = DateOnly.FromDateTime(_clock.GetUtcNow().DateTime);
            query = isOverdue ? query.Where(t => t.Deadline != null && t.Deadline < today && t.Status != TaskStatus.accepted)
                : query.Where(t => t.Deadline == null || t.Deadline >= today || t.Status == TaskStatus.accepted);
        }
        if (!string.IsNullOrWhiteSpace(paging.Search)) query = query.Where(t => t.Title.Contains(paging.Search));
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(t => t.CreatedAt).Skip(paging.Skip).Take(paging.Take).Cast<object>().ToListAsync(cancellationToken);
        return new PagedResult<object>(items, Math.Max(paging.Page, 1), paging.Take, total);
    }

    public async Task<object> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var task = await ScopedTaskAsync(id, cancellationToken);
        var participant = task.ParticipantId is { } pid
            ? await _db.PracticeParticipants.AsNoTracking().FirstOrDefaultAsync(p => p.Id == pid, cancellationToken) : null;
        var student = participant is null ? null : await _db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.Id == participant.StudentId, cancellationToken);
        return new
        {
            task,
            statusLabel = StatusLabels.Get(task.Status),
            participant = student is null ? null : new { participant!.Id, fullName = string.Join(' ', student.LastName, student.FirstName, student.MiddleName) }
        };
    }

    public async Task<object> CreateAsync(JsonElement body, CancellationToken cancellationToken = default)
    {
        var participantId = JsonMapper.Guid(body, "participantId");
        var participant = await ScopedParticipantAsync(participantId, cancellationToken);
        var task = new PracticeTask { Id = Guid.NewGuid(), CreatedAt = _clock.GetUtcNow(), Status = TaskStatus.assigned };
        JsonMapper.Apply(body, task, "Id", "CreatedAt", "Status", "GroupTaskId", "ReviewedAt", "ReviewedByUserId");
        task.ParticipantId = participant.Id;
        task.PracticeId = participant.PracticeId;
        task.IsGroup = false;
        Validate(task);
        _db.Tasks.Add(task);
        await NotifyParticipantsAsync([participant.Id], "Новое задание",
            $"Преподаватель назначил задание: {task.Title}", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return task;
    }

    public async Task<object> CreateGroupAsync(JsonElement body, CancellationToken cancellationToken = default)
    {
        var practiceId = JsonMapper.Guid(body, "practiceId");
        var practice = await _db.Practices.FindAsync([practiceId], cancellationToken) ?? throw Errors.NotFound("Практика не найдена");
        if (!_user.IsAdmin && practice.TeacherId != _user.TeacherId) throw Errors.NotFound("Практика не найдена");
        var participantIds = await _db.PracticeParticipants.Where(p => p.PracticeId == practiceId).Select(p => p.Id).ToListAsync(cancellationToken);
        if (participantIds.Count == 0) throw Errors.Unprocessable("В практике нет участников");
        var groupId = Guid.NewGuid();
        var tasks = new List<PracticeTask>();
        foreach (var participantId in participantIds)
        {
            var task = new PracticeTask
            {
                Id = Guid.NewGuid(), ParticipantId = participantId, PracticeId = practiceId,
                GroupTaskId = groupId, IsGroup = true, Status = TaskStatus.assigned, CreatedAt = _clock.GetUtcNow()
            };
            JsonMapper.Apply(body, task, "Id", "ParticipantId", "PracticeId", "GroupTaskId", "IsGroup", "Status", "CreatedAt", "ReviewedAt", "ReviewedByUserId");
            task.ParticipantId = participantId;
            task.PracticeId = practiceId;
            task.GroupTaskId = groupId;
            task.IsGroup = true;
            Validate(task);
            tasks.Add(task);
        }
        _db.Tasks.AddRange(tasks);
        await NotifyParticipantsAsync(participantIds, "Новое задание",
            $"Преподаватель назначил задание: {tasks[0].Title}", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return new { groupTaskId = groupId, count = tasks.Count, tasks };
    }

    public async Task<object> UpdateAsync(Guid id, JsonElement body, CancellationToken cancellationToken = default)
    {
        var task = await ScopedTaskAsync(id, cancellationToken);
        var related = await RelatedAsync(task, cancellationToken);
        foreach (var item in related)
        {
            JsonMapper.Apply(body, item, "Id", "ParticipantId", "PracticeId", "GroupTaskId", "IsGroup", "Status", "CreatedAt", "ReviewedAt", "ReviewedByUserId");
            Validate(item);
        }
        var participantIds = related.Where(t => t.ParticipantId != null).Select(t => t.ParticipantId!.Value).ToList();
        await NotifyParticipantsAsync(participantIds, "Задание обновлено",
            $"Преподаватель обновил задание: {task.Title}", cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return task.GroupTaskId is { } groupId
            ? new { groupTaskId = groupId, count = related.Count, tasks = related }
            : related[0];
    }

    public async Task<object> ReviewAsync(Guid id, string decision, string? comment, CancellationToken cancellationToken = default)
    {
        var task = await ScopedTaskAsync(id, cancellationToken);
        if (!Enum.TryParse<ReviewDecision>(decision, true, out var value)) throw Errors.BadRequest("Недопустимое решение проверки");
        if (value == ReviewDecision.@return && (string.IsNullOrWhiteSpace(comment) || comment.Trim().Length < 5))
            throw Errors.BadRequest("Возврат задания требует комментария не короче 5 символов");
        var related = await RelatedAsync(task, cancellationToken);
        var now = _clock.GetUtcNow();
        foreach (var item in related)
        {
            item.Status = value == ReviewDecision.accept ? TaskStatus.accepted : TaskStatus.returned;
            item.TeacherComment = comment?.Trim();
            item.ReviewedAt = now;
            item.ReviewedByUserId = _user.UserId;
        }
        await NotifyParticipantsAsync(related.Where(t => t.ParticipantId != null).Select(t => t.ParticipantId!.Value),
            value == ReviewDecision.accept ? "Задание принято" : "Задание возвращено",
            comment?.Trim() ?? (value == ReviewDecision.accept ? "Преподаватель принял задание." : "Преподаватель вернул задание на доработку."),
            cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return new { task.Id, status = task.Status, statusLabel = StatusLabels.Get(task.Status), updated = related.Count };
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var task = await ScopedTaskAsync(id, cancellationToken);
        var related = await RelatedAsync(task, cancellationToken);
        if (related.Any(t => t.Status != TaskStatus.assigned))
            throw Errors.Conflict("Удалять можно только задания в статусе assigned");
        _db.Tasks.RemoveRange(related);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<List<PracticeTask>> RelatedAsync(PracticeTask task, CancellationToken ct)
        => task.GroupTaskId is { } groupId
            ? await Scoped().Where(t => t.GroupTaskId == groupId).ToListAsync(ct)
            : [task];

    private async Task NotifyParticipantsAsync(IEnumerable<Guid> participantIds, string title, string message, CancellationToken ct)
    {
        var ids = participantIds.Distinct().ToArray();
        if (ids.Length == 0) return;
        var studentIds = await (from p in _db.PracticeParticipants
                                join s in _db.Students on p.StudentId equals s.Id
                                where ids.Contains(p.Id)
                                select s.Id).Distinct().ToListAsync(ct);
        foreach (var studentId in studentIds)
            _db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(), StudentId = studentId, Title = title, Message = message,
                Link = "/tasks", CreatedAt = _clock.GetUtcNow()
            });
    }

    private static void Validate(PracticeTask task)
    {
        if (string.IsNullOrWhiteSpace(task.Title)) throw Errors.BadRequest("Укажите название задания");
    }
}
