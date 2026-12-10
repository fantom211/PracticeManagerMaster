using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Application.Dtos;
using PracticeManager.Staff.Application.Json;
using PracticeManager.Staff.Domain.Entities;

namespace PracticeManager.Staff.Application.Services;

public sealed class CurriculumService : ICurriculumService
{
    private readonly IAppDbContext _db;
    private readonly IExcelService _excel;
    private readonly IFileStorage _storage;
    private readonly ICurrentUser _user;
    private readonly TimeProvider _clock;

    public CurriculumService(IAppDbContext db, IExcelService excel, IFileStorage storage, ICurrentUser user, TimeProvider clock)
    {
        _db = db;
        _excel = excel;
        _storage = storage;
        _user = user;
        _clock = clock;
    }

    public async Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default)
    {
        var query = _db.CurriculumPlans.AsNoTracking().AsQueryable();
        if (filters.TryGetValue("academicYear", out var year) && !string.IsNullOrWhiteSpace(year)) query = query.Where(p => p.AcademicYear == year);
        if (filters.TryGetValue("specialtyId", out var specialty) && Guid.TryParse(specialty, out var sid)) query = query.Where(p => p.SpecialtyId == sid);
        if (filters.TryGetValue("admissionYear", out var admission) && int.TryParse(admission, out var ay)) query = query.Where(p => p.AdmissionYear == ay);
        if (filters.TryGetValue("status", out var status) && !string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<PlanStatus>(status, ignoreCase: true, out var parsedStatus))
            query = query.Where(p => p.Status == parsedStatus);
        if (!string.IsNullOrWhiteSpace(paging.Search)) query = query.Where(p => p.AcademicYear.Contains(paging.Search) || p.Notes!.Contains(paging.Search));
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(p => p.UpdatedAt).Skip(paging.Skip).Take(paging.Take).Cast<object>().ToListAsync(cancellationToken);
        return new PagedResult<object>(items, Math.Max(paging.Page, 1), paging.Take, total);
    }

    public async Task<object> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var plan = await _db.CurriculumPlans.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Учебный план не найден");
        var rows = await _db.CurriculumPractices.Where(r => r.CurriculumPlanId == id)
            .OrderBy(r => r.SortOrder).AsNoTracking().ToListAsync(cancellationToken);
        return new { plan, rows, importSummary = plan.ImportRowsJson is null ? (object?)null : JsonDocument.Parse(plan.ImportRowsJson).RootElement.Clone() };
    }

    public async Task<object> CreateAsync(JsonElement body, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var plan = new CurriculumPlan
        {
            Id = Guid.NewGuid(),
            CreatedAt = _clock.GetUtcNow(),
            UpdatedAt = _clock.GetUtcNow(),
            CreatedByUserId = _user.UserId
        };
        JsonMapper.Apply(body, plan, "Id", "CreatedAt", "UpdatedAt", "CreatedByUserId");
        if (plan.SpecialtyId == Guid.Empty || string.IsNullOrWhiteSpace(plan.AcademicYear))
            throw Errors.BadRequest("Укажите специальность и учебный год");
        _db.CurriculumPlans.Add(plan);
        await _db.SaveChangesAsync(cancellationToken);
        return plan;
    }

    public async Task<object> UpdateAsync(Guid id, JsonElement body, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var plan = await _db.CurriculumPlans.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Учебный план не найден");
        JsonMapper.Apply(body, plan, "Id", "CreatedAt", "CreatedByUserId");
        plan.UpdatedAt = _clock.GetUtcNow();
        await _db.SaveChangesAsync(cancellationToken);
        return plan;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var plan = await _db.CurriculumPlans.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Учебный план не найден");
        var rowIds = await _db.CurriculumPractices.Where(r => r.CurriculumPlanId == id)
            .Select(r => r.Id).ToListAsync(cancellationToken);
        if (await _db.Practices.AnyAsync(p => p.CurriculumPracticeId != null && rowIds.Contains(p.CurriculumPracticeId.Value), cancellationToken))
            throw Errors.Conflict("План используется созданными практиками");
        _db.CurriculumPlans.Remove(plan);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<object>> ListRowsAsync(Guid planId, Paging paging, CancellationToken cancellationToken = default)
    {
        var query = _db.CurriculumPractices.AsNoTracking().Where(r => r.CurriculumPlanId == planId);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderBy(r => r.SortOrder).Skip(paging.Skip).Take(paging.Take).Cast<object>().ToListAsync(cancellationToken);
        return new PagedResult<object>(rows, Math.Max(paging.Page, 1), paging.Take, total);
    }

    public async Task<object> AddRowAsync(Guid planId, JsonElement body, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        _ = await _db.CurriculumPlans.FindAsync([planId], cancellationToken) ?? throw Errors.NotFound("Учебный план не найден");
        var row = new CurriculumPractice { Id = Guid.NewGuid(), CurriculumPlanId = planId };
        JsonMapper.Apply(body, row, "Id", "CurriculumPlanId");
        if (string.IsNullOrWhiteSpace(row.Name)) throw Errors.BadRequest("Укажите наименование практики");
        _db.CurriculumPractices.Add(row);
        await _db.SaveChangesAsync(cancellationToken);
        return row;
    }

    public async Task<object> UpdateRowAsync(Guid planId, Guid rowId, JsonElement body, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var row = await _db.CurriculumPractices.FirstOrDefaultAsync(r => r.Id == rowId && r.CurriculumPlanId == planId, cancellationToken)
                  ?? throw Errors.NotFound("Строка плана не найдена");
        JsonMapper.Apply(body, row, "Id", "CurriculumPlanId");
        await _db.SaveChangesAsync(cancellationToken);
        return row;
    }

    public async Task DeleteRowAsync(Guid planId, Guid rowId, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var row = await _db.CurriculumPractices.FirstOrDefaultAsync(r => r.Id == rowId && r.CurriculumPlanId == planId, cancellationToken)
                  ?? throw Errors.NotFound("Строка плана не найдена");
        _db.CurriculumPractices.Remove(row);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<byte[]> GetImportTemplateAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(_excel.CreateCurriculumTemplate());

    public async Task<CurriculumImportPreview> PreviewAsync(Stream file, Guid? planId, string? fileName,
        Guid? specialtyId, int? admissionYear, string? academicYear, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var safeFileName = fileName is null ? null : Path.GetFileName(fileName);
        if (safeFileName is null || !safeFileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            throw Errors.UnsupportedMedia("Допускается только файл .xlsx");

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length > 10 * 1024 * 1024) throw Errors.PayloadTooLarge("Файл импорта не должен превышать 10 МБ");
        buffer.Position = 0;
        if (buffer.Length < 4) throw Errors.UnsupportedMedia("Файл пуст или повреждён");
        var header = buffer.ReadByte();
        buffer.Position = 0;
        if (header != 'P') throw Errors.UnsupportedMedia("Ожидается ZIP-архив XLSX");

        var modules = await _db.ProfessionalModules.Select(m => m.Code + " " + m.Name).ToListAsync(cancellationToken);
        var types = await _db.PracticeTypes.Select(t => t.Name).ToListAsync(cancellationToken);
        var preview = _excel.Preview(buffer, modules, types);

        Guid targetPlanId;
        if (planId is { } existing)
        {
            _ = await _db.CurriculumPlans.FindAsync([existing], cancellationToken) ?? throw Errors.NotFound("Учебный план не найден");
            targetPlanId = existing;
        }
        else
        {
            var specialty = specialtyId ?? await _db.Specialties.Select(s => s.Id).FirstOrDefaultAsync(cancellationToken);
            if (specialty == Guid.Empty) throw Errors.Unprocessable("Сначала создайте специальность");
            var admission = admissionYear ?? 2024;
            var academic = academicYear ?? "2026/2027";
            var matchingPlan = await _db.CurriculumPlans.FirstOrDefaultAsync(p => p.SpecialtyId == specialty
                && p.AdmissionYear == admission && p.AcademicYear == academic, cancellationToken);
            if (matchingPlan is not null)
            {
                targetPlanId = matchingPlan.Id;
            }
            else
            {
                var plan = new CurriculumPlan
                {
                    Id = Guid.NewGuid(),
                    SpecialtyId = specialty,
                    AdmissionYear = admission,
                    AcademicYear = academic,
                    Status = PlanStatus.draft,
                    SourceFileName = safeFileName,
                    CreatedAt = _clock.GetUtcNow(),
                    UpdatedAt = _clock.GetUtcNow(),
                    CreatedByUserId = _user.UserId
                };
                _db.CurriculumPlans.Add(plan);
                targetPlanId = plan.Id;
            }
        }

        var stored = await _storage.SaveAsync(buffer.ToArray(), $"imports/{targetPlanId}", safeFileName,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", cancellationToken);
        var planEntity = await _db.CurriculumPlans.FindAsync([targetPlanId], cancellationToken);
        if (planEntity is not null)
        {
            planEntity.SourceFileName = safeFileName;
            planEntity.SourceFilePath = stored.RelativePath;
            planEntity.ImportRowsJson = JsonSerializer.Serialize(preview.Rows);
            planEntity.UpdatedAt = _clock.GetUtcNow();
        }
        await _db.SaveChangesAsync(cancellationToken);
        return preview with { PlanId = targetPlanId };
    }

    public async Task<object> ConfirmAsync(Guid planId, IReadOnlyList<CurriculumImportRow> rows, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        await using var transaction = await _db.BeginTransactionAsync(cancellationToken);
        var plan = await _db.CurriculumPlans.FindAsync([planId], cancellationToken) ?? throw Errors.NotFound("Учебный план не найден");
        if (rows.Count == 0) throw Errors.Unprocessable("Нет строк для подтверждения");
        if (rows.Any(r => r.Errors.Count > 0))
            throw Errors.Unprocessable("Исправьте ошибки в строках импорта", rows
                .Where(r => r.Errors.Count > 0)
                .ToDictionary(r => "row" + r.RowNumber, r => r.Errors.ToArray()));

        var moduleIds = await _db.ProfessionalModules.ToListAsync(cancellationToken);
        var typeIds = await _db.PracticeTypes.ToListAsync(cancellationToken);
        var errors = new Dictionary<string, string[]>();
        var prepared = new List<CurriculumPractice>();
        foreach (var row in rows)
        {
            var module = moduleIds.FirstOrDefault(m => string.Equals(m.Code + " " + m.Name, row.ProfessionalModule, StringComparison.OrdinalIgnoreCase))
                         ?? moduleIds.FirstOrDefault(m => string.Equals(m.Name, row.ProfessionalModule, StringComparison.OrdinalIgnoreCase));
            var type = typeIds.FirstOrDefault(t => string.Equals(t.Name, row.PracticeType, StringComparison.OrdinalIgnoreCase));
            if (module is null) errors["row" + row.RowNumber] = ["Неизвестный профессиональный модуль"];
            if (type is null) errors["row" + row.RowNumber] = ["Неизвестный вид практики"];
            if (module is null || type is null) continue;
            prepared.Add(new CurriculumPractice
            {
                Id = Guid.NewGuid(),
                CurriculumPlanId = planId,
                ProfessionalModuleId = module.Id,
                PracticeTypeId = type.Id,
                Name = row.Name,
                Semester = row.Semester ?? 1,
                Course = row.Course,
                Hours = row.Hours ?? 0,
                PlannedStart = row.PlannedStart,
                PlannedEnd = row.PlannedEnd,
                SortOrder = row.RowNumber
            });
        }
        if (errors.Count > 0) throw Errors.Unprocessable("Ошибки импорта", errors);

        var existing = await _db.CurriculumPractices.Where(r => r.CurriculumPlanId == planId).ToListAsync(cancellationToken);
        _db.CurriculumPractices.RemoveRange(existing);
        _db.CurriculumPractices.AddRange(prepared);

        var previous = await _db.CurriculumPlans.Where(p => p.Id != planId && p.SpecialtyId == plan.SpecialtyId
                            && p.AdmissionYear == plan.AdmissionYear && p.AcademicYear == plan.AcademicYear
                            && p.Status == PlanStatus.active).ToListAsync(cancellationToken);
        foreach (var item in previous) item.Status = PlanStatus.archived;
        plan.Status = PlanStatus.active;
        plan.ImportRowsJson = JsonSerializer.Serialize(rows);
        plan.UpdatedAt = _clock.GetUtcNow();
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await GetAsync(planId, cancellationToken);
    }

    private void RequireAdmin()
    {
        if (!_user.IsAdmin) throw Errors.Forbidden("Операция доступна только учебной части");
    }
}
