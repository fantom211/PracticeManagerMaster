using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Application.Dtos;
using PracticeManager.Staff.Application.Json;
using PracticeManager.Staff.Application.Validation;
using PracticeManager.Staff.Domain.Entities;
using PracticeManager.Staff.Domain.Enums;

namespace PracticeManager.Staff.Application.Services;

public sealed class ContractService : IContractService
{
    private static readonly string[] Months =
    [
        "января", "февраля", "марта", "апреля", "мая", "июня",
        "июля", "августа", "сентября", "октября", "ноября", "декабря"
    ];

    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IFileStorage _storage;
    private readonly IDocumentRenderer _renderer;
    private readonly TimeProvider _clock;

    public ContractService(IAppDbContext db, ICurrentUser user, IFileStorage storage, IDocumentRenderer renderer, TimeProvider clock)
    {
        _db = db;
        _user = user;
        _storage = storage;
        _renderer = renderer;
        _clock = clock;
    }

    private IQueryable<Guid> VisibleIds()
    {
        if (_user.IsAdmin) return _db.Contracts.Select(c => c.Id);
        return _db.PracticeContracts
            .Join(_db.Practices.Where(p => p.TeacherId == _user.TeacherId), l => l.PracticeId, p => p.Id,
                (l, _) => l.ContractId).Distinct();
    }

    public async Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default)
    {
        var visible = VisibleIds();
        var query = _db.Contracts.AsNoTracking().Where(c => visible.Contains(c.Id));
        if (filters.TryGetValue("organizationId", out var org) && Guid.TryParse(org, out var oid)) query = query.Where(c => c.OrganizationId == oid);
        if (filters.TryGetValue("status", out var status) && !string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<ContractStatus>(status, ignoreCase: true, out var parsedStatus))
            query = query.Where(c => c.Status == parsedStatus);
        if (filters.TryGetValue("year", out var year) && int.TryParse(year, out var y)) query = query.Where(c => c.ValidFrom.Year == y);
        if (filters.TryGetValue("number", out var number) && !string.IsNullOrWhiteSpace(number)) query = query.Where(c => c.Number.Contains(number));
        if (filters.TryGetValue("practiceId", out var practice) && Guid.TryParse(practice, out var pid))
            query = query.Where(c => _db.PracticeContracts.Any(l => l.ContractId == c.Id && l.PracticeId == pid));
        if (filters.TryGetValue("inn", out var inn) && !string.IsNullOrWhiteSpace(inn))
            query = query.Where(c => _db.Organizations.Any(o => o.Id == c.OrganizationId && o.Inn != null && o.Inn.Contains(inn)));
        if (filters.TryGetValue("organizationName", out var orgName) && !string.IsNullOrWhiteSpace(orgName))
            query = query.Where(c => _db.Organizations.Any(o => o.Id == c.OrganizationId &&
                ((o.Name != null && o.Name.Contains(orgName)) || (o.FullName != null && o.FullName.Contains(orgName)))));
        if (!string.IsNullOrWhiteSpace(paging.Search))
            query = query.Where(c => c.Number.Contains(paging.Search)
                || _db.Organizations.Any(o => o.Id == c.OrganizationId &&
                    ((o.Name != null && o.Name.Contains(paging.Search)) || (o.FullName != null && o.FullName.Contains(paging.Search)) || (o.Inn != null && o.Inn.Contains(paging.Search)))));
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(c => c.ValidFrom).Skip(paging.Skip).Take(paging.Take).Cast<object>().ToListAsync(cancellationToken);
        return new PagedResult<object>(items, Math.Max(paging.Page, 1), paging.Take, total);
    }

    public async Task<object> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!await VisibleIds().AnyAsync(x => x == id, cancellationToken)) throw Errors.NotFound("Договор не найден");
        var contract = await _db.Contracts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
                       ?? throw Errors.NotFound("Договор не найден");
        var premises = await _db.ContractPremises.AsNoTracking().Where(p => p.ContractId == id).OrderBy(p => p.SortOrder).ToListAsync(cancellationToken);
        var files = await _db.ContractFiles.AsNoTracking().Where(f => f.ContractId == id).OrderBy(f => f.Version).ToListAsync(cancellationToken);
        var practiceIds = await _db.PracticeContracts.AsNoTracking().Where(l => l.ContractId == id).Select(l => l.PracticeId).ToListAsync(cancellationToken);
        var practices = await _db.Practices.AsNoTracking().Where(p => practiceIds.Contains(p.Id)).ToListAsync(cancellationToken);
        var organization = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == contract.OrganizationId, cancellationToken);
        var participantRows = await (from cp in _db.ContractParticipants.AsNoTracking()
                                      join p in _db.PracticeParticipants.AsNoTracking() on cp.ParticipantId equals p.Id
                                      join s in _db.Students.AsNoTracking() on p.StudentId equals s.Id
                                      join pr in _db.Practices.AsNoTracking() on p.PracticeId equals pr.Id
                                      where cp.ContractId == id
                                      select new { p.Id, p.PracticeId, PracticeName = pr.Name, s.LastName, s.FirstName, s.MiddleName, p.Status, p.ProgressPercent })
            .ToListAsync(cancellationToken);
        var participants = participantRows.Select(r => new
        {
            r.Id, r.PracticeId, r.PracticeName,
            fullName = string.Join(" ", new[] { r.LastName, r.FirstName, r.MiddleName }.Where(x => !string.IsNullOrWhiteSpace(x))),
            r.Status, r.ProgressPercent
        }).ToList();
        return new { contract, organization, premises, files, practices, participants, statusLabel = StatusLabel(contract.Status) };
    }

    public async Task<object> CreateAsync(JsonElement body, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var contract = new ContractEntity
        {
            Id = Guid.NewGuid(), Status = ContractStatus.draft, City = "Янтарный",
            ProgramLevel = "среднее профессиональное образование",
            ProgramKind = "программа подготовки специалистов среднего звена",
            CreatedAt = _clock.GetUtcNow(), UpdatedAt = _clock.GetUtcNow(), CreatedByUserId = _user.UserId,
            ValidFrom = DateOnly.FromDateTime(_clock.GetUtcNow().DateTime),
            ValidTo = DateOnly.FromDateTime(_clock.GetUtcNow().DateTime.AddYears(1))
        };
        JsonMapper.Apply(body, contract, "Id", "Status", "CreatedAt", "UpdatedAt", "CreatedByUserId", "RenderedValuesJson");
        if (contract.OrganizationId == Guid.Empty) throw Errors.BadRequest("Укажите организацию");
        if (contract.ValidFrom > contract.ValidTo) throw Errors.Unprocessable("Дата окончания договора раньше даты начала");
        if (string.IsNullOrWhiteSpace(contract.Number)) contract.Number = await NextNumberAsync("contract", contract.ValidFrom.Year, cancellationToken);
        if (await _db.Contracts.AnyAsync(c => c.OrganizationId == contract.OrganizationId && c.Number == contract.Number, cancellationToken))
            throw Errors.Conflict("Договор с таким номером уже существует для организации");

        _db.Contracts.Add(contract);
        var practiceIds = JsonMapper.GuidList(body, "practiceIds");
        var participantIds = JsonMapper.GuidList(body, "participantIds");
        var studentIds = JsonMapper.GuidList(body, "studentIds");
        if (participantIds.Count + studentIds.Count > 0 && practiceIds.Count == 0)
            throw Errors.BadRequest("Сначала выберите практику договора, затем студентов");
        var linkedPractices = await LinkPracticesCoreAsync(contract.Id, practiceIds, cancellationToken);
        await ReplacePremisesAsync(contract.Id, body, cancellationToken);
        await AddParticipantsCoreAsync(contract.Id, linkedPractices, participantIds, studentIds, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(contract.Id, cancellationToken);
    }

    public async Task<object> SetParticipantsAsync(Guid id, IReadOnlyList<Guid> participantIds, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var contract = await _db.Contracts.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Договор не найден");
        if (contract.Status is not (ContractStatus.draft or ContractStatus.onApproval))
            throw Errors.Conflict("Состав студентов можно менять только до активации договора");
        var practiceIds = await _db.PracticeContracts.Where(l => l.ContractId == id).Select(l => l.PracticeId).ToListAsync(cancellationToken);
        if (practiceIds.Count == 0) throw Errors.Unprocessable("Сначала свяжите договор с практикой");
        var existing = await _db.ContractParticipants.Where(cp => cp.ContractId == id).ToListAsync(cancellationToken);
        _db.ContractParticipants.RemoveRange(existing);
        await AddParticipantsCoreAsync(id, practiceIds, participantIds, [], cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    private async Task<List<Guid>> LinkPracticesCoreAsync(Guid contractId, IReadOnlyList<Guid> practiceIds, CancellationToken ct)
    {
        if (practiceIds.Count == 0) return [];
        var practices = await _db.Practices.Where(p => practiceIds.Contains(p.Id)).ToListAsync(ct);
        if (practices.Count != practiceIds.Distinct().Count()) throw Errors.Unprocessable("Среди выбранных практик есть несуществующие");
        foreach (var practice in practices)
        {
            if (await _db.PracticeContracts.AnyAsync(l => l.ContractId == contractId && l.PracticeId == practice.Id, ct)) continue;
            _db.PracticeContracts.Add(new PracticeContract { PracticeId = practice.Id, ContractId = contractId, CreatedAt = _clock.GetUtcNow() });
        }
        return practices.Select(p => p.Id).ToList();
    }

    private async Task AddParticipantsCoreAsync(Guid contractId, IReadOnlyList<Guid> practiceIds, IReadOnlyList<Guid> participantIds, IReadOnlyList<Guid> studentIds, CancellationToken ct)
    {
        if (participantIds.Count + studentIds.Count == 0) return;
        var participants = await _db.PracticeParticipants
            .Where(p => participantIds.Contains(p.Id) || (studentIds.Contains(p.StudentId) && practiceIds.Contains(p.PracticeId)))
            .ToListAsync(ct);
        var selected = participants.GroupBy(p => p.Id).Select(g => g.First()).ToList();
        if (selected.Count == 0) throw Errors.Unprocessable("Среди выбранных студентов нет участников практики");
        var foreign = selected.Where(p => !practiceIds.Contains(p.PracticeId)).Select(p => p.Id).ToList();
        if (foreign.Count > 0) throw Errors.Unprocessable("Студенты должны быть участниками практик договора");
        foreach (var participant in selected)
        {
            if (await _db.ContractParticipants.AnyAsync(cp => cp.ContractId == contractId && cp.ParticipantId == participant.Id, ct)) continue;
            _db.ContractParticipants.Add(new ContractParticipant
            {
                Id = Guid.NewGuid(), ContractId = contractId, ParticipantId = participant.Id, CreatedAt = _clock.GetUtcNow()
            });
        }
    }

    public async Task<object> UpdateAsync(Guid id, JsonElement body, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var contract = await _db.Contracts.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Договор не найден");
        if (contract.Status is not (ContractStatus.draft or ContractStatus.onApproval))
            throw Errors.Conflict("Изменять можно только черновик или договор на согласовании");
        JsonMapper.Apply(body, contract, "Id", "Status", "CreatedAt", "UpdatedAt", "CreatedByUserId", "RenderedValuesJson");
        if (contract.ValidFrom > contract.ValidTo) throw Errors.Unprocessable("Дата окончания договора раньше даты начала");
        if (await _db.Contracts.AnyAsync(c => c.Id != id && c.OrganizationId == contract.OrganizationId && c.Number == contract.Number, cancellationToken))
            throw Errors.Conflict("Договор с таким номером уже существует для организации");
        contract.UpdatedAt = _clock.GetUtcNow();
        if (body.ValueKind == JsonValueKind.Object && body.TryGetProperty("premises", out _))
            await ReplacePremisesAsync(id, body, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var contract = await _db.Contracts.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Договор не найден");
        if (contract.Status != ContractStatus.draft) throw Errors.Conflict("Удалять можно только черновик договора");
        if (await _db.ContractFiles.AnyAsync(f => f.ContractId == id, cancellationToken)
            || await _db.PracticeContracts.AnyAsync(l => l.ContractId == id, cancellationToken))
            throw Errors.Conflict("Договор имеет файлы или связанные практики и не может быть удалён");
        var premises = await _db.ContractPremises.Where(p => p.ContractId == id).ToListAsync(cancellationToken);
        _db.ContractPremises.RemoveRange(premises);
        _db.Contracts.Remove(contract);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<object> ChangeStatusAsync(Guid id, string status, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var contract = await _db.Contracts.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Договор не найден");
        if (!Enum.TryParse<ContractStatus>(status, true, out var target)) throw Errors.BadRequest("Недопустимый статус договора");
        var allowed = new Dictionary<ContractStatus, ContractStatus[]>
        {
            [ContractStatus.draft] = [ContractStatus.onApproval],
            [ContractStatus.onApproval] = [ContractStatus.active, ContractStatus.draft],
            [ContractStatus.active] = [ContractStatus.expired, ContractStatus.terminated],
            [ContractStatus.expired] = [ContractStatus.terminated],
            [ContractStatus.terminated] = []
        };
        if (!allowed[contract.Status].Contains(target))
            throw Errors.Conflict($"Переход из статуса {contract.Status} в {target} запрещён");
        if (target == ContractStatus.active)
        {
            if (!await _db.ContractFiles.AnyAsync(f => f.ContractId == id && f.Kind == ContractFileKind.generated, cancellationToken))
                throw Errors.Unprocessable("Для активного договора необходим сгенерированный файл");
            if (!await _db.PracticeContracts.AnyAsync(l => l.ContractId == id, cancellationToken))
                throw Errors.Unprocessable("Для активного договора необходима хотя бы одна практика");
        }
        contract.Status = target;
        contract.UpdatedAt = _clock.GetUtcNow();
        await _db.SaveChangesAsync(cancellationToken);
        return new { contract.Id, status = target, statusLabel = StatusLabel(target) };
    }

    public async Task<object> GenerateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var contract = await _db.Contracts.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Договор не найден");
        if (contract.Status is ContractStatus.expired or ContractStatus.terminated)
            throw Errors.Conflict("Нельзя генерировать файл расторгнутого или истёкшего договора");
        var data = await BuildContractDataAsync(contract, cancellationToken);
        var rendered = await _renderer.RenderContractAsync(data, cancellationToken);
        var version = (await _db.ContractFiles.Where(f => f.ContractId == id).Select(f => (int?)f.Version).MaxAsync(cancellationToken) ?? 0) + 1;
        var relative = $"contracts/{id}/v{version}.docx";
        var stored = await _storage.SaveExactAsync(rendered.Content, relative, $"contract-{contract.Number}-{version}.docx", rendered.ContentType, cancellationToken);
        var file = new ContractFile
        {
            Id = Guid.NewGuid(), ContractId = id, Kind = ContractFileKind.generated, Version = version,
            FileName = stored.FileName, FilePath = stored.RelativePath, ContentType = stored.ContentType,
            SizeBytes = stored.SizeBytes, Sha256 = stored.Sha256, UploadedByUserId = _user.UserId, CreatedAt = _clock.GetUtcNow()
        };
        _db.ContractFiles.Add(file);
        contract.RenderedValuesJson = JsonSerializer.Serialize(rendered.Values);
        contract.UpdatedAt = _clock.GetUtcNow();
        await _db.SaveChangesAsync(cancellationToken);
        return new { file, values = rendered.Values, warnings = Array.Empty<string>() };
    }

    public async Task<object> GenerateDirectionAsync(Guid participantId, JsonElement? body, CancellationToken cancellationToken = default)
    {
        var participant = await ScopedParticipantAsync(participantId, cancellationToken);
        var practice = await _db.Practices.FindAsync([participant.PracticeId], cancellationToken) ?? throw Errors.NotFound("Практика не найдена");
        var student = await _db.Students.FindAsync([participant.StudentId], cancellationToken) ?? throw Errors.NotFound("Студент не найден");
        var group = await _db.StudentGroups.FindAsync([student.GroupId], cancellationToken) ?? throw Errors.NotFound("Группа не найдена");
        var specialty = await _db.Specialties.FindAsync([group.SpecialtyId], cancellationToken) ?? throw Errors.NotFound("Специальность не найдена");
        var organization = participant.OrganizationId is { } oid
            ? await _db.Organizations.FindAsync([oid], cancellationToken)
            : null;
        var teacher = practice.TeacherId is { } tid ? await _db.Teachers.FindAsync([tid], cancellationToken) : null;
        var college = await _db.CollegeSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken)
                      ?? throw Errors.Unprocessable("Настройки колледжа не найдены");

        var now = _clock.GetUtcNow();
        var number = await NextNumberAsync("direction", now.Year, cancellationToken);
        var dative = student.FullNameDative is { Length: > 0 } provided
            ? (provided, false)
            : RussianValidators.ToDative(string.Join(' ', student.LastName, student.FirstName, student.MiddleName));
        var dateText = body is { ValueKind: JsonValueKind.Object } b && b.TryGetProperty("date", out var dt) && dt.ValueKind == JsonValueKind.String
            ? dt.GetString() ?? FormatDate(DateOnly.FromDateTime(now.DateTime)) : FormatDate(DateOnly.FromDateTime(now.DateTime));

        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["college_full_name"] = college.FullName,
            ["college_legal_address"] = college.LegalAddress,
            ["college_director_position"] = college.DirectorPosition,
            ["college_director_short_name"] = college.DirectorShortName,
            ["direction_number"] = number,
            ["direction_date"] = dateText,
            ["student_dative_full_name"] = dative.Item1,
            ["student_genitive_full_name"] = student.FullNameGenitive ?? string.Empty,
            ["student_group"] = group.Name,
            ["specialty_code"] = specialty.Code,
            ["specialty_name"] = specialty.Name,
            ["student_course"] = (practice.Course ?? Math.Max(1, now.Year - group.AdmissionYear)).ToString(CultureInfo.InvariantCulture),
            ["education_form"] = group.EducationForm ?? "очная",
            ["practice_name"] = practice.Name,
            ["practice_type"] = await _db.PracticeTypes.Where(t => t.Id == practice.PracticeTypeId).Select(t => t.Name).FirstOrDefaultAsync(cancellationToken) ?? string.Empty,
            ["professional_module"] = practice.ProfessionalModule ?? string.Empty,
            ["practice_hours"] = (practice.Hours ?? 0).ToString(CultureInfo.InvariantCulture),
            ["date_start"] = FormatDate(practice.StartDate),
            ["date_end"] = FormatDate(practice.EndDate),
            ["organization_full_name"] = organization?.FullName ?? "на базе образовательного учреждения",
            ["organization_legal_address"] = organization?.LegalAddress ?? college.ActualAddress,
            ["organization_inn"] = organization?.Inn ?? string.Empty,
            ["organization_supervisor_full_name"] = participant.ExternalSupervisorName ?? string.Empty,
            ["organization_supervisor_position"] = participant.ExternalSupervisorPosition ?? string.Empty,
            ["college_supervisor_full_name"] = teacher == null ? string.Empty :FullName(teacher),
            ["college_supervisor_position"] = teacher?.Position ?? "Преподаватель",
            ["college_supervisor_short_name"] = ShortName(teacher),
            ["city"] = college.City,
            ["year"] = now.Year.ToString(CultureInfo.InvariantCulture)
        };

        var rendered = await _renderer.RenderDirectionAsync(new DirectionRenderData(values), cancellationToken);
        var stored = await _storage.SaveExactAsync(rendered.Content, $"directions/{participantId}", rendered.FileName, rendered.ContentType, cancellationToken);
        var warnings = new List<string>();
        if (dative.Item2) warnings.Add("Фамилия, имя и отчество студента не указаны в дательном падеже; использовано правило склонения");
        if (organization is null) warnings.Add("Организация не назначена; в направлении указана база колледжа");
        return new { file = stored, values = rendered.Values, warnings };
    }

    public async Task<PagedResult<object>> ListFilesAsync(Guid id, Paging paging, CancellationToken cancellationToken = default)
    {
        var visible = VisibleIds();
        if (!await visible.AnyAsync(x => x == id, cancellationToken)) throw Errors.NotFound("Договор не найден");
        var query = _db.ContractFiles.AsNoTracking().Where(f => f.ContractId == id);
        var total = await query.CountAsync(cancellationToken);
        var files = await query.OrderBy(f => f.Version).Skip(paging.Skip).Take(paging.Take).Cast<object>().ToListAsync(cancellationToken);
        return new PagedResult<object>(files, Math.Max(paging.Page, 1), paging.Take, total);
    }

    public async Task<StoredFile> DownloadFileAsync(Guid id, Guid fileId, CancellationToken cancellationToken = default)
    {
        if (!await VisibleIds().AnyAsync(x => x == id, cancellationToken)) throw Errors.NotFound("Договор не найден");
        var file = await _db.ContractFiles.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fileId && f.ContractId == id, cancellationToken)
                   ?? throw Errors.NotFound("Файл договора не найден");
        var bytes = await _storage.ReadAsync(file.FilePath, cancellationToken);
        return new StoredFile(file.FilePath, file.FileName, file.ContentType, file.SizeBytes, file.Sha256 ?? string.Empty, bytes);
    }

    public async Task<object> UploadFileAsync(Guid id, byte[] content, string fileName, string contentType, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var contract = await _db.Contracts.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Договор не найден");
        var extension = UploadGuard.Validate(content, fileName, [".pdf", ".docx"], 10 * 1024 * 1024);
        var version = (await _db.ContractFiles.Where(f => f.ContractId == id).Select(f => (int?)f.Version).MaxAsync(cancellationToken) ?? 0) + 1;
        var stored = await _storage.SaveExactAsync(content, $"contracts/{id}/v{version}{extension}", fileName, contentType, cancellationToken);
        var file = new ContractFile
        {
            Id = Guid.NewGuid(), ContractId = id, Kind = ContractFileKind.signedScan, Version = version,
            FileName = stored.FileName, FilePath = stored.RelativePath, ContentType = stored.ContentType,
            SizeBytes = stored.SizeBytes, Sha256 = stored.Sha256, UploadedByUserId = _user.UserId, CreatedAt = _clock.GetUtcNow()
        };
        _db.ContractFiles.Add(file);
        contract.UpdatedAt = _clock.GetUtcNow();
        await _db.SaveChangesAsync(cancellationToken);
        return file;
    }

    public async Task DeleteFileAsync(Guid id, Guid fileId, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var contract = await _db.Contracts.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Договор не найден");
        if (contract.Status != ContractStatus.draft) throw Errors.Conflict("Файлы можно удалять только из черновика договора");
        var file = await _db.ContractFiles.FirstOrDefaultAsync(f => f.Id == fileId && f.ContractId == id, cancellationToken)
                   ?? throw Errors.NotFound("Файл не найден");
        if (await _db.ContractFiles.CountAsync(f => f.ContractId == id, cancellationToken) <= 1)
            throw Errors.Conflict("Нельзя удалить последнюю версию файла договора");
        _db.ContractFiles.Remove(file);
        await _db.SaveChangesAsync(cancellationToken);
        await _storage.DeleteAsync(file.FilePath, cancellationToken);
    }

    public async Task<object> GetPreviewValuesAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!await VisibleIds().AnyAsync(x => x == id, cancellationToken)) throw Errors.NotFound("Договор не найден");
        var contract = await _db.Contracts.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Договор не найден");
        var data = await BuildContractDataAsync(contract, cancellationToken);
        return new { values = data.Values, components = data.Components, premises = data.Premises };
    }

    public async Task<object> LinkPracticesAsync(Guid id, IReadOnlyList<Guid> practiceIds, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        _ = await _db.Contracts.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Договор не найден");
        if (practiceIds.Count == 0) throw Errors.BadRequest("Укажите хотя бы одну практику");
        await LinkPracticesCoreAsync(id, practiceIds, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task UnlinkPracticeAsync(Guid id, Guid practiceId, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var link = await _db.PracticeContracts.FirstOrDefaultAsync(l => l.ContractId == id && l.PracticeId == practiceId, cancellationToken)
                   ?? throw Errors.NotFound("Связь договора и практики не найдена");
        _db.PracticeContracts.Remove(link);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<ContractRenderData> BuildContractDataAsync(ContractEntity contract, CancellationToken ct)
    {
        var college = await _db.CollegeSettings.AsNoTracking().FirstOrDefaultAsync(ct)
                      ?? throw Errors.Unprocessable("Настройки колледжа не найдены");
        var organization = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == contract.OrganizationId, ct)
                           ?? throw Errors.Unprocessable("Организация договора не найдена");
        var premises = await _db.ContractPremises.AsNoTracking().Where(p => p.ContractId == contract.Id)
            .OrderBy(p => p.SortOrder).ToListAsync(ct);
        if (premises.Count == 0) throw Errors.Unprocessable("Для генерации договора добавьте хотя бы одно помещение");

        var practiceIds = await _db.PracticeContracts.AsNoTracking().Where(l => l.ContractId == contract.Id)
            .Select(l => l.PracticeId).ToListAsync(ct);
        if (practiceIds.Count == 0) throw Errors.Unprocessable("Для генерации договора привяжите хотя бы одну практику");
        var practices = await _db.Practices.AsNoTracking().Where(p => practiceIds.Contains(p.Id)).ToListAsync(ct);
        var typeIds = practices.Select(p => p.PracticeTypeId).OfType<Guid>().Distinct().ToList();
        var types = await _db.PracticeTypes.AsNoTracking().Where(t => typeIds.Contains(t.Id)).ToListAsync(ct);
        var specialty = await _db.Specialties.AsNoTracking().FirstOrDefaultAsync(s => s.Code == contract.ProgramCode, ct);
        var groups = await _db.StudentGroups.AsNoTracking().ToListAsync(ct);
        var components = new List<Dictionary<string, string>>();
        foreach (var practice in practices)
        {
            var count = await _db.PracticeParticipants.CountAsync(p => p.PracticeId == practice.Id, ct);
            var group = groups.FirstOrDefault(g => g.Id == practice.GroupId);
            components.Add(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["component_name"] = practice.Name,
                ["component_program"] = $"{contract.ProgramCode} {contract.ProgramName}".Trim(),
                ["component_practice_type"] = types.FirstOrDefault(t => t.Id == practice.PracticeTypeId)?.Name ?? string.Empty,
                ["component_course_form"] = $"{practice.Course ?? 0} курс, {group?.EducationForm ?? "очная"}",
                ["component_students_count"] = count.ToString(CultureInfo.InvariantCulture),
                ["component_period"] = $"{FormatDate(practice.StartDate)} – {FormatDate(practice.EndDate)}"
            });
        }
        var premiseRows = premises.Select(p => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["premises_name"] = p.Name,
            ["premises_address"] = p.Address
        }).ToList();

        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["college_full_name"] = college.FullName,
            ["college_short_name"] = college.ShortName,
            ["college_legal_address"] = college.LegalAddress,
            ["college_actual_address"] = college.ActualAddress,
            ["college_phone"] = college.Phone,
            ["college_email"] = college.Email,
            ["college_director_position"] = college.DirectorPosition,
            ["college_director_position_genitive"] = college.DirectorPositionGenitive,
            ["college_director_full_name"] = college.DirectorFullName,
            ["college_director_name_genitive"] = college.DirectorNameGenitive,
            ["college_director_short_name"] = college.DirectorShortName,
            ["college_director_authority"] = college.DirectorAuthority,
            ["college_director_acting_form"] = college.DirectorActingForm,
            ["contract_number"] = contract.Number,
            ["contract_date"] = contract.SignDate is { } sign ? FormatDate(sign) : string.Empty,
            ["contract_date_long"] = contract.SignDate is { } longSign ? FormatLongDate(longSign) : string.Empty,
            ["contract_city"] = contract.City,
            ["contract_valid_from"] = FormatDate(contract.ValidFrom),
            ["contract_valid_to"] = FormatDate(contract.ValidTo),
            ["organization_full_name"] = organization.FullName ?? organization.Name,
            ["organization_name_quoted"] = organization.Name,
            ["organization_legal_form_genitive"] = organization.LegalFormGenitive ?? string.Empty,
            ["organization_inn"] = organization.Inn ?? string.Empty,
            ["organization_kpp"] = organization.Kpp ?? string.Empty,
            ["organization_ogrn"] = organization.Ogrn ?? string.Empty,
            ["organization_okpo"] = organization.Okpo ?? string.Empty,
            ["organization_okved"] = organization.Okved ?? string.Empty,
            ["organization_legal_address"] = organization.LegalAddress ?? string.Empty,
            ["organization_postal_address"] = organization.PostalAddress ?? organization.LegalAddress ?? string.Empty,
            ["organization_phone"] = organization.Phone ?? string.Empty,
            ["organization_email"] = organization.Email ?? string.Empty,
            ["organization_contact_person"] = organization.ContactPerson ?? string.Empty,
            ["organization_contact_person_position"] = organization.ContactPersonPosition ?? string.Empty,
            ["organization_contact_person_phone"] = organization.ContactPersonPhone ?? string.Empty,
            ["organization_director_position"] = organization.DirectorPosition ?? string.Empty,
            ["organization_director_position_genitive"] = organization.DirectorPositionGenitive ?? string.Empty,
            ["organization_director_full_name"] = organization.DirectorFullName ?? string.Empty,
            ["organization_director_name_genitive"] = organization.DirectorNameGenitive ?? string.Empty,
            ["organization_director_short_name"] = organization.DirectorShortName ?? string.Empty,
            ["organization_director_authority"] = organization.DirectorAuthority ?? string.Empty,
            ["organization_director_acting_form"] = organization.DirectorActingForm ?? string.Empty,
            ["program_level"] = contract.ProgramLevel,
            ["program_kind"] = contract.ProgramKind,
            ["program_code"] = contract.ProgramCode,
            ["program_name"] = contract.ProgramName,
            ["qualification"] = contract.Qualification,
            ["year"] = contract.ValidFrom.Year.ToString(CultureInfo.InvariantCulture),
            ["city"] = contract.City
        };
        foreach (var (key, value) in components[0]) values[key] = value;
        foreach (var (key, value) in premiseRows[0]) values[key] = value;
        if (specialty?.Qualification is { Length: > 0 } qualification && string.IsNullOrWhiteSpace(values["qualification"]))
            values["qualification"] = qualification;
        return new ContractRenderData(values, components, premiseRows);
    }

    private async Task ReplacePremisesAsync(Guid contractId, JsonElement body, CancellationToken ct)
    {
        if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("premises", out var premises)
            || premises.ValueKind != JsonValueKind.Array) return;
        var existing = await _db.ContractPremises.Where(p => p.ContractId == contractId).ToListAsync(ct);
        _db.ContractPremises.RemoveRange(existing);
        var index = 0;
        foreach (var item in premises.EnumerateArray())
        {
            index++;
            var name = JsonMapper.String(item, "name");
            var address = JsonMapper.String(item, "address");
            _db.ContractPremises.Add(new ContractPremise
            {
                Id = Guid.NewGuid(), ContractId = contractId, Name = name, Address = address, SortOrder = index
            });
        }
        if (index == 0) throw Errors.Unprocessable("Укажите хотя бы одно помещение");
    }

    private async Task<string> NextNumberAsync(string scope, int year, CancellationToken ct)
    {
        var counter = await _db.Counters.FirstOrDefaultAsync(c => c.Scope == scope && c.Year == year, ct);
        if (counter is null)
        {
            counter = new Counter { Id = Guid.NewGuid(), Scope = scope, Year = year, Value = 1 };
            _db.Counters.Add(counter);
        }
        else counter.Value++;
        await _db.SaveChangesAsync(ct);
        return $"{counter.Value}/{year}";
    }

    private async Task<PracticeParticipant> ScopedParticipantAsync(Guid id, CancellationToken ct)
    {
        var query = from p in _db.PracticeParticipants
                    join practice in _db.Practices on p.PracticeId equals practice.Id
                    where p.Id == id && (_user.IsAdmin || practice.TeacherId == _user.TeacherId)
                    select p;
        return await query.FirstOrDefaultAsync(ct) ?? throw Errors.NotFound("Участник практики не найден");
    }

    private static string FullName(Teacher teacher)
        => string.Join(' ', new[] { teacher.LastName, teacher.FirstName, teacher.MiddleName }.Where(x => !string.IsNullOrWhiteSpace(x)));

    private static string ShortName(Teacher? teacher)
    {
        if (teacher is null) return string.Empty;
        var initials = new[] { teacher.FirstName, teacher.MiddleName }
            .OfType<string>().Where(x => x.Length > 0).Select(x => char.ToUpperInvariant(x[0]) + ". ");
        return string.Concat(initials) + teacher.LastName;
    }

    internal static string FormatDate(DateOnly date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    internal static string FormatLongDate(DateOnly date) => $"{date.Day} {Months[date.Month - 1]} {date.Year} г.";

    private static string StatusLabel(ContractStatus status) => status switch
    {
        ContractStatus.draft => "Черновик",
        ContractStatus.onApproval => "На согласовании",
        ContractStatus.active => "Действует",
        ContractStatus.expired => "Истёк",
        _ => "Расторгнут"
    };

    private void RequireAdmin()
    {
        if (!_user.IsAdmin) throw Errors.Forbidden("Операция доступна только учебной части");
    }
}