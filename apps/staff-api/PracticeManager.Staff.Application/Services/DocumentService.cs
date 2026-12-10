using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Application.Dtos;
using PracticeManager.Staff.Application.Json;
using PracticeManager.Staff.Application.Validation;
using PracticeManager.Staff.Domain.Entities;
using PracticeManager.Staff.Domain.Enums;

namespace PracticeManager.Staff.Application.Services;

public sealed class DocumentService : IDocumentService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IFileStorage _storage;
    private readonly TimeProvider _clock;

    public DocumentService(IAppDbContext db, ICurrentUser user, IFileStorage storage, TimeProvider clock)
    {
        _db = db;
        _user = user;
        _storage = storage;
        _clock = clock;
    }

    private IQueryable<Guid> VisibleIds()
    {
        if (_user.IsAdmin) return _db.Documents.Where(d => d.DeletedAt == null).Select(d => d.Id);
        return from d in _db.Documents.Where(d => d.DeletedAt == null)
               join p in _db.PracticeParticipants on d.ParticipantId equals p.Id
               join practice in _db.Practices.Where(x => x.TeacherId == _user.TeacherId) on p.PracticeId equals practice.Id
               select d.Id;
    }

    public async Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default)
    {
        var visible = VisibleIds();
        var query = _db.Documents.AsNoTracking().Where(d => visible.Contains(d.Id));
        if (filters.TryGetValue("participantId", out var participant) && Guid.TryParse(participant, out var pid)) query = query.Where(d => d.ParticipantId == pid);
        if (filters.TryGetValue("documentTypeId", out var type) && Guid.TryParse(type, out var tid)) query = query.Where(d => d.DocumentTypeId == tid);
        if (filters.TryGetValue("status", out var status) && !string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<DocumentStatus>(status, ignoreCase: true, out var parsedStatus))
            query = query.Where(d => d.Status == parsedStatus);
        if (filters.TryGetValue("practiceId", out var practice) && Guid.TryParse(practice, out var prid))
            query = query.Where(d => _db.PracticeParticipants.Any(p => p.Id == d.ParticipantId && p.PracticeId == prid));
        if (!string.IsNullOrWhiteSpace(paging.Search)) query = query.Where(d => d.Name.Contains(paging.Search));
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(d => d.Name).Skip(paging.Skip).Take(paging.Take)
            .Select(d => new
            {
                d.Id, d.ParticipantId, d.TemplateId, d.DocumentTypeId, d.PracticeStageId, d.Name,
                d.Status, d.PrintStatus, d.Content, d.CurrentVersionId, d.DueDate, d.IsRequired,
                d.CreatedAt, d.UpdatedAt, d.ReviewedAt, d.ReviewedByUserId, d.DeletedAt,
                CurrentVersionNumber = _db.DocumentVersions
                    .Where(v => v.DocumentId == d.Id)
                    .Select(v => (int?)v.VersionNumber)
                    .Max() ?? 0
            })
            .Cast<object>()
            .ToListAsync(cancellationToken);
        return new PagedResult<object>(items, Math.Max(paging.Page, 1), paging.Take, total);
    }

    public async Task<object> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var document = await VisibleDocuments().FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
                       ?? throw Errors.NotFound("Документ не найден");
        var versions = await _db.DocumentVersions.AsNoTracking().Where(v => v.DocumentId == id).OrderBy(v => v.VersionNumber).ToListAsync(cancellationToken);
        var reviews = await _db.DocumentReviews.AsNoTracking().Where(r => r.DocumentId == id).OrderBy(r => r.CreatedAt).ToListAsync(cancellationToken);
        var comments = await _db.TeacherComments.AsNoTracking().Where(r => r.DocumentId == id).OrderBy(r => r.CreatedAt).ToListAsync(cancellationToken);
        var completeness = await CompletenessDataAsync(document.ParticipantId, cancellationToken);
        return new
        {
            document,
            versions,
            reviews,
            comments,
            completeness,
            allowedActions = new
            {
                review = document.Status is DocumentStatus.submitted or DocumentStatus.returned or DocumentStatus.draft or DocumentStatus.accepted,
                upload = true,
                download = versions.Count > 0
            },
            statusLabel = StatusLabels.Get(document.Status)
        };
    }

    public async Task<PagedResult<object>> ListVersionsAsync(Guid id, Paging paging, CancellationToken cancellationToken = default)
    {
        if (!await VisibleIds().AnyAsync(x => x == id, cancellationToken)) throw Errors.NotFound("Документ не найден");
        var query = _db.DocumentVersions.AsNoTracking().Where(v => v.DocumentId == id);
        var total = await query.CountAsync(cancellationToken);
        var versions = await query.OrderBy(v => v.VersionNumber).Skip(paging.Skip).Take(paging.Take).Cast<object>().ToListAsync(cancellationToken);
        return new PagedResult<object>(versions, Math.Max(paging.Page, 1), paging.Take, total);
    }

    public async Task<StoredFile> DownloadVersionAsync(Guid id, Guid versionId, CancellationToken cancellationToken = default)
    {
        if (!await VisibleIds().AnyAsync(x => x == id, cancellationToken)) throw Errors.NotFound("Документ не найден");
        var version = await _db.DocumentVersions.AsNoTracking().FirstOrDefaultAsync(v => v.Id == versionId && v.DocumentId == id, cancellationToken)
                      ?? throw Errors.NotFound("Версия документа не найдена");
        var bytes = await _storage.ReadAsync(version.FilePath, cancellationToken);
        return new StoredFile(version.FilePath, version.FileName, version.ContentType, version.SizeBytes, version.Sha256 ?? string.Empty, bytes);
    }

    public async Task<object> UploadVersionAsync(Guid id, byte[] content, string fileName, string contentType, CancellationToken cancellationToken = default)
    {
        var document = await VisibleDocuments().FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
                       ?? throw Errors.NotFound("Документ не найден");
        var extension = UploadGuard.Validate(content, fileName, [".docx", ".pdf"], 10 * 1024 * 1024);
        var versionNumber = (await _db.DocumentVersions.Where(v => v.DocumentId == id).Select(v => (int?)v.VersionNumber).MaxAsync(cancellationToken) ?? 0) + 1;
        var stored = await _storage.SaveExactAsync(content, $"documents/{id}/v{versionNumber}{extension}", fileName, contentType, cancellationToken);
        var version = new DocumentVersion
        {
            Id = Guid.NewGuid(), DocumentId = id, VersionNumber = versionNumber, FileName = stored.FileName,
            FilePath = stored.RelativePath, ContentType = stored.ContentType, SizeBytes = stored.SizeBytes,
            Sha256 = stored.Sha256, Source = DocumentSource.uploaded, CreatedAt = _clock.GetUtcNow(), ReviewedByUserId = _user.UserId
        };
        _db.DocumentVersions.Add(version);
        document.CurrentVersionId = version.Id;
        document.Status = DocumentStatus.draft;
        document.UpdatedAt = _clock.GetUtcNow();
        await _db.SaveChangesAsync(cancellationToken);
        return new { version, status = document.Status, statusLabel = StatusLabels.Get(document.Status) };
    }

    public async Task<object> ReviewAsync(Guid id, string decision, string? comment, CancellationToken cancellationToken = default, int? expectedVersionNumber = null)
    {
        var userId = _user.UserId ?? throw Errors.Forbidden("Требуется авторизация");
        var document = await VisibleDocuments().FirstOrDefaultAsync(d => d.Id == id, cancellationToken)
                       ?? throw Errors.NotFound("Документ не найден");
        if (!Enum.TryParse<ReviewDecision>(decision, true, out var value)) throw Errors.BadRequest("Недопустимое решение проверки");
        if (value == ReviewDecision.@return && (string.IsNullOrWhiteSpace(comment) || comment.Trim().Length < 5))
            throw Errors.BadRequest("Возврат документа требует комментария не короче 5 символов");
        if (document.Status == DocumentStatus.notUploaded) throw Errors.Conflict("Нельзя проверить незагруженный документ");
        if (document.CurrentVersionId is null) throw Errors.Conflict("У документа нет загруженной версии");
        var version = await _db.DocumentVersions.FindAsync([document.CurrentVersionId.Value], cancellationToken)
                      ?? throw Errors.Conflict("Версия документа не найдена");
        if (expectedVersionNumber != null && version.VersionNumber != expectedVersionNumber) throw Errors.Conflict("Проверяемая версия уже заменена");

        document.Status = value == ReviewDecision.accept ? DocumentStatus.accepted : DocumentStatus.returned;
        document.ReviewedAt = _clock.GetUtcNow();
        document.ReviewedByUserId = userId;
        document.UpdatedAt = _clock.GetUtcNow();
        version.ReviewedByUserId = userId;
        _db.DocumentReviews.Add(new DocumentReview
        {
            Id = Guid.NewGuid(), DocumentId = id, DocumentVersionId = version.Id, ReviewerUserId = userId,
            Decision = value, Comment = comment?.Trim(), CreatedAt = _clock.GetUtcNow()
        });
        _db.TeacherComments.Add(new TeacherComment
        {
            Id = Guid.NewGuid(), DocumentId = id, VersionNumber = version.VersionNumber,
            AuthorUserId = userId, AuthorName = _user.DisplayName, AuthorRole = _user.Role,
            Kind = value == ReviewDecision.accept ? "acceptance" : "return",
            Summary = comment?.Trim() ?? "Документ принят", FullText = comment?.Trim() ?? "Документ принят", CreatedAt = _clock.GetUtcNow()
        });
        var participant = await _db.PracticeParticipants.FindAsync([document.ParticipantId], cancellationToken);
        if (participant is not null)
        {
            var student = await _db.Students.FindAsync([participant.StudentId], cancellationToken);
            if (student is not null)
                _db.Notifications.Add(new Notification
                {
                    Id = Guid.NewGuid(), StudentId = student.Id,
                    Title = value == ReviewDecision.accept ? "Документ принят" : "Документ возвращён на доработку",
                    Message = comment?.Trim() ?? "Документ проверен преподавателем.", Link = $"/documents/{id}",
                    CreatedAt = _clock.GetUtcNow()
                });
        }
        await _db.SaveChangesAsync(cancellationToken);
        return new { document.Id, status = document.Status, statusLabel = StatusLabels.Get(document.Status), reviewedAt = document.ReviewedAt };
    }

    public async Task<PagedResult<object>> ListReviewsAsync(Guid id, Paging paging, CancellationToken cancellationToken = default)
    {
        if (!await VisibleIds().AnyAsync(x => x == id, cancellationToken)) throw Errors.NotFound("Документ не найден");
        var query = _db.DocumentReviews.AsNoTracking().Where(r => r.DocumentId == id);
        var total = await query.CountAsync(cancellationToken);
        var reviews = await query.OrderBy(r => r.CreatedAt).Skip(paging.Skip).Take(paging.Take).Cast<object>().ToListAsync(cancellationToken);
        return new PagedResult<object>(reviews, Math.Max(paging.Page, 1), paging.Take, total);
    }

    public async Task<object> GetCompletenessAsync(Guid? practiceId, CancellationToken cancellationToken = default)
    {
        var visibleParticipants = VisibleParticipantIds();
        var query = from p in _db.PracticeParticipants.AsNoTracking()
                    where visibleParticipants.Contains(p.Id)
                    select p;
        if (practiceId is { } id) query = query.Where(p => p.PracticeId == id);
        var participants = await query.ToListAsync(cancellationToken);
        var result = new List<CompletenessRow>();
        foreach (var participant in participants)
            result.Add(await CompletenessRowAsync(participant, cancellationToken));
        return new { items = result, total = result.Count };
    }

    public async Task<PagedResult<object>> GetMissingAsync(Paging paging, CancellationToken cancellationToken = default)
    {
        var completeness = (object)await GetCompletenessAsync(null, cancellationToken);
        var rows = completeness.GetType().GetProperty("items")?.GetValue(completeness) as IReadOnlyList<CompletenessRow> ?? [];
        var items = rows.Where(r => r.NotUploaded > 0).Cast<object>().ToList();
        return new PagedResult<object>(items.Skip(paging.Skip).Take(paging.Take).ToList(), Math.Max(paging.Page, 1), paging.Take, items.Count);
    }

    private async Task<CompletenessRow> CompletenessRowAsync(PracticeParticipant participant, CancellationToken ct)
    {
        var data = await CompletenessDataAsync(participant.Id, ct);
        return new CompletenessRow(participant.Id, participant.PracticeId, participant.StudentId,
            data.Required, data.Accepted, data.Submitted, data.Returned, data.NotUploaded, data.Percent, data.Missing);
    }

    private IQueryable<Guid> VisibleParticipantIds()
    {
        if (_user.IsAdmin) return _db.PracticeParticipants.Select(p => p.Id);
        return from p in _db.PracticeParticipants
               join practice in _db.Practices.Where(x => x.TeacherId == _user.TeacherId) on p.PracticeId equals practice.Id
               select p.Id;
    }

    private IQueryable<Document> VisibleDocuments()
    {
        var ids = VisibleIds();
        return _db.Documents.Where(d => ids.Contains(d.Id));
    }

    private async Task<CompletenessData> CompletenessDataAsync(Guid participantId, CancellationToken ct)
    {
        var practice = await (from p in _db.PracticeParticipants.AsNoTracking()
                              join pr in _db.Practices.AsNoTracking() on p.PracticeId equals pr.Id
                              where p.Id == participantId
                              select pr).FirstOrDefaultAsync(ct);
        var required = practice is null ? 0 : await _db.PracticeTypeDocumentRequirements.CountAsync(r => r.PracticeTypeId == practice.PracticeTypeId && r.IsRequired, ct);
        var statuses = await _db.Documents.AsNoTracking().Where(d => d.ParticipantId == participantId)
            .GroupBy(d => d.Status).Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);
        var accepted = statuses.Where(s => s.Status == DocumentStatus.accepted).Sum(s => s.Count);
        var submitted = statuses.Where(s => s.Status == DocumentStatus.submitted).Sum(s => s.Count);
        var returned = statuses.Where(s => s.Status == DocumentStatus.returned).Sum(s => s.Count);
        var notUploaded = statuses.Where(s => s.Status == DocumentStatus.notUploaded).Sum(s => s.Count);
        var missing = await _db.Documents.AsNoTracking().Where(d => d.ParticipantId == participantId && d.Status == DocumentStatus.notUploaded)
            .Join(_db.DocumentTypes, d => d.DocumentTypeId, t => t.Id, (d, t) => t.Code).ToListAsync(ct);
        return new CompletenessData(required, accepted, submitted, returned, notUploaded,
            required == 0 ? 0 : (int)Math.Round(accepted * 100.0 / required), missing);
    }

    private sealed record CompletenessData(int Required, int Accepted, int Submitted, int Returned, int NotUploaded, int Percent, IReadOnlyList<string> Missing);

    private sealed record CompletenessRow(
        Guid ParticipantId, Guid PracticeId, Guid StudentId, int Required, int Accepted, int Submitted,
        int Returned, int NotUploaded, int Percent, IReadOnlyList<string> Missing);
}
