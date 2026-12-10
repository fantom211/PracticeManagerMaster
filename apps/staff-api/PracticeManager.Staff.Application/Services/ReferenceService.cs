using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Application.Dtos;
using PracticeManager.Staff.Application.Json;
using PracticeManager.Staff.Domain.Entities;

namespace PracticeManager.Staff.Application.Services;

public sealed class ReferenceService : IReferenceService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly TimeProvider _clock;

    public ReferenceService(IAppDbContext db, ICurrentUser user, TimeProvider clock)
    {
        _db = db;
        _user = user;
        _clock = clock;
    }

    private IQueryable<object> Query(string entity) => entity.ToLowerInvariant() switch
    {
        "specialties" => _db.Specialties,
        "groups" => _db.StudentGroups,
        "students" => _db.Students,
        "teachers" => _db.Teachers,
        "professional-modules" => _db.ProfessionalModules,
        "practice-types" => _db.PracticeTypes,
        "document-types" => _db.DocumentTypes,
        "practice-catalog" => _db.PracticeCatalog,
        _ => throw Errors.NotFound($"Неизвестный справочник {entity}")
    };

    public async Task<PagedResult<object>> ListAsync(string entity, Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default)
    {
        var items = await Query(entity).AsNoTracking().ToListAsync(cancellationToken);
        var result = items.Cast<object>().Where(item => Matches(item, paging.Search, filters)).ToList();

        if (!string.IsNullOrWhiteSpace(paging.Sort))
        {
            var parts = paging.Sort.Split(':', 2);
            var property = FindProperty(result.FirstOrDefault(), parts[0]);
            if (property is not null)
            {
                result = parts.Length == 2 && parts[1].Equals("desc", StringComparison.OrdinalIgnoreCase)
                    ? result.OrderByDescending(x => property.GetValue(x)).ToList()
                    : result.OrderBy(x => property.GetValue(x)).ToList();
            }
        }

        return new PagedResult<object>(result.Skip(paging.Skip).Take(paging.Take).ToList(),
            Math.Max(paging.Page, 1), paging.Take, result.Count);
    }

    public async Task<object> GetAsync(string entity, Guid id, CancellationToken cancellationToken = default)
        => await FindAsync(entity, id, cancellationToken) ?? throw Errors.NotFound("Запись не найдена");

    public async Task<object> CreateAsync(string entity, JsonElement body, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var type = Query(entity).ElementType;
        var instance = Activator.CreateInstance(type) ?? throw Errors.BadRequest("Не удалось создать запись");
        JsonMapper.Apply(body, instance, "Id", "CreatedAt", "UpdatedAt");
        if (instance is DocumentType documentType)
        {
            if (string.IsNullOrWhiteSpace(documentType.Name))
                throw Errors.BadRequest("Укажите название вида документа");
            documentType.Name = documentType.Name.Trim();
            if (string.IsNullOrWhiteSpace(documentType.Code))
                documentType.Code = "custom-" + Guid.NewGuid().ToString("N")[..8];
        }
        if (instance is StudentGroup group)
        {
            if (string.IsNullOrWhiteSpace(group.Name)) throw Errors.BadRequest("Укажите название группы");
            group.Name = group.Name.Trim();
            if (group.SpecialtyId == Guid.Empty) throw Errors.BadRequest("Выберите специальность");
            if (group.AdmissionYear <= 0) throw Errors.BadRequest("Укажите год набора");
            if (group.GraduationYear <= group.AdmissionYear) group.GraduationYear = group.AdmissionYear + 4;
            if (await _db.StudentGroups.AnyAsync(g => g.Name == group.Name, cancellationToken))
                throw Errors.Conflict("Группа с таким названием уже существует");
        }
        if (instance is PracticeType practiceType)
        {
            if (string.IsNullOrWhiteSpace(practiceType.Name))
                throw Errors.BadRequest("Укажите название вида практики");
            if (string.IsNullOrWhiteSpace(practiceType.Code))
                practiceType.Code = PracticeCodes.Prefix(practiceType);
        }
        ValidateRequired(entity, instance);
        if (type.GetProperty("Id")?.GetValue(instance) is not Guid id || id == Guid.Empty)
            type.GetProperty("Id")?.SetValue(instance, Guid.NewGuid());
        _db.Entry(instance).State = EntityState.Added;
        await _db.SaveChangesAsync(cancellationToken);
        return instance;
    }

    public async Task<object> UpdateAsync(string entity, Guid id, JsonElement body, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var instance = await FindAsync(entity, id, cancellationToken) ?? throw Errors.NotFound("Запись не найдена");
        JsonMapper.Apply(body, instance, "Id", "CreatedAt");
        await _db.SaveChangesAsync(cancellationToken);
        return instance;
    }

    public async Task DeleteAsync(string entity, Guid id, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var instance = await FindAsync(entity, id, cancellationToken) ?? throw Errors.NotFound("Запись не найдена");
        var referenced = entity.ToLowerInvariant() switch
        {
            "specialties" => await _db.StudentGroups.AnyAsync(g => g.SpecialtyId == id, cancellationToken)
                             || await _db.ProfessionalModules.AnyAsync(m => m.SpecialtyId == id, cancellationToken)
                             || await _db.CurriculumPlans.AnyAsync(p => p.SpecialtyId == id, cancellationToken),
            "groups" => await _db.Students.AnyAsync(s => s.GroupId == id, cancellationToken)
                        || await _db.Practices.AnyAsync(p => p.GroupId == id, cancellationToken)
                        || await _db.PracticeGroups.AnyAsync(g => g.GroupId == id, cancellationToken)
                        || await _db.StageGroups.AnyAsync(g => g.GroupId == id, cancellationToken),
            "students" => await _db.PracticeParticipants.AnyAsync(p => p.StudentId == id, cancellationToken),
            "teachers" => await _db.Practices.AnyAsync(p => p.TeacherId == id, cancellationToken)
                          || await _db.Users.AnyAsync(u => u.TeacherId == id, cancellationToken),
            "practice-types" => await _db.Practices.AnyAsync(p => p.PracticeTypeId == id, cancellationToken)
                                || await _db.CurriculumPractices.AnyAsync(p => p.PracticeTypeId == id, cancellationToken),
            "document-types" => await _db.Documents.AnyAsync(d => d.DocumentTypeId == id, cancellationToken),
            "professional-modules" => await _db.CurriculumPractices.AnyAsync(p => p.ProfessionalModuleId == id, cancellationToken),
            _ => false
        };
        if (referenced) throw Errors.Conflict("Нельзя удалить запись, на неё ссылаются другие данные");
        _db.Remove(instance);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<object> GetGroupStudentsAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        var group = await _db.StudentGroups.FindAsync([groupId], cancellationToken)
                    ?? throw Errors.NotFound("Группа не найдена");
        var students = await _db.Students.AsNoTracking().Where(s => s.GroupId == groupId)
            .OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ToListAsync(cancellationToken);
        return new { group, students };
    }

    public async Task<object> AddGroupStudentsAsync(Guid groupId, IReadOnlyList<Guid> studentIds, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        _ = await _db.StudentGroups.FindAsync([groupId], cancellationToken)
            ?? throw Errors.NotFound("Группа не найдена");
        var students = await _db.Students.Where(s => studentIds.Contains(s.Id)).ToListAsync(cancellationToken);
        if (students.Count != studentIds.Distinct().Count())
            throw Errors.Unprocessable("Один из студентов не найден");
        foreach (var student in students) student.GroupId = groupId;
        await _db.SaveChangesAsync(cancellationToken);
        return await GetGroupStudentsAsync(groupId, cancellationToken);
    }

    public async Task RemoveGroupStudentAsync(Guid groupId, Guid studentId, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var student = await _db.Students.FirstOrDefaultAsync(s => s.Id == studentId && s.GroupId == groupId, cancellationToken)
                      ?? throw Errors.NotFound("Студент не найден в группе");
        if (await _db.PracticeParticipants.AnyAsync(p => p.StudentId == studentId, cancellationToken))
            throw Errors.Conflict("Нельзя убрать студента из группы: он участвует в практике");
        throw Errors.Conflict("У студента должна быть учебная группа; переведите его в другую группу");
    }

    public async Task<object> GetCollegeSettingsAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _db.CollegeSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken)
                       ?? throw Errors.NotFound("Настройки колледжа не найдены");
        return settings;
    }

    public async Task<object> UpdateCollegeSettingsAsync(JsonElement body, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var settings = await _db.CollegeSettings.FirstOrDefaultAsync(cancellationToken)
                       ?? throw Errors.NotFound("Настройки колледжа не найдены");
        JsonMapper.Apply(body, settings, "Id");
        settings.UpdatedAt = _clock.GetUtcNow();
        await _db.SaveChangesAsync(cancellationToken);
        return settings;
    }

    public async Task<object> GetContextAsync(string entity, Guid id, CancellationToken cancellationToken = default)
    {
        switch (entity.ToLowerInvariant())
        {
            case "organizations":
            {
                var organization = await _db.Organizations.FindAsync([id], cancellationToken)
                                   ?? throw Errors.NotFound("Организация не найдена");
                var contracts = await _db.Contracts.AsNoTracking().Where(c => c.OrganizationId == id)
                    .OrderByDescending(c => c.ValidFrom).ToListAsync(cancellationToken);
                return new { organization, contracts };
            }
            case "teachers":
            {
                var teacher = await _db.Teachers.FindAsync([id], cancellationToken)
                              ?? throw Errors.NotFound("Преподаватель не найден");
                var practices = await (from p in _db.Practices.AsNoTracking()
                                       join g in _db.StudentGroups.AsNoTracking() on p.GroupId equals g.Id into groups
                                       from g in groups.DefaultIfEmpty()
                                       where p.TeacherId == id
                                       orderby p.StartDate descending
                                       select new { p.Id, p.Name, p.GroupId, GroupName = g == null ? null : g.Name, p.StartDate, p.EndDate, p.Status, p.Hours, p.Course })
                    .ToListAsync(cancellationToken);
                return new { teacher, practices };
            }
            case "students":
            {
                var student = await _db.Students.FindAsync([id], cancellationToken)
                              ?? throw Errors.NotFound("Студент не найден");
                var participations = await (from p in _db.PracticeParticipants.AsNoTracking()
                                            join pr in _db.Practices.AsNoTracking() on p.PracticeId equals pr.Id
                                            join o in _db.Organizations.AsNoTracking() on p.OrganizationId equals o.Id into orgs
                                            from o in orgs.DefaultIfEmpty()
                                            where p.StudentId == id
                                            orderby pr.StartDate descending
                                            select new { ParticipantId = p.Id, p.PracticeId, PracticeName = pr.Name, pr.StartDate, pr.EndDate,
                                                p.Status, p.ProgressPercent, OrganizationId = p.OrganizationId, OrganizationName = o == null ? null : o.Name })
                    .ToListAsync(cancellationToken);
                return new { student, participations };
            }
            default:
                throw Errors.NotFound("Для этого справочника связанные данные не поддерживаются");
        }
    }

    private async Task<object?> FindAsync(string entity, Guid id, CancellationToken cancellationToken)
        => entity.ToLowerInvariant() switch
        {
            "specialties" => await _db.Specialties.FindAsync([id], cancellationToken),
            "groups" => await _db.StudentGroups.FindAsync([id], cancellationToken),
            "students" => await _db.Students.FindAsync([id], cancellationToken),
            "teachers" => await _db.Teachers.FindAsync([id], cancellationToken),
            "professional-modules" => await _db.ProfessionalModules.FindAsync([id], cancellationToken),
            "practice-types" => await _db.PracticeTypes.FindAsync([id], cancellationToken),
            "document-types" => await _db.DocumentTypes.FindAsync([id], cancellationToken),
            "practice-catalog" => await _db.PracticeCatalog.FindAsync([id], cancellationToken),
            _ => throw Errors.NotFound($"Неизвестный справочник {entity}")
        };

    private static bool Matches(object item, string? search, IReadOnlyDictionary<string, string?> filters)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            var haystack = string.Join(" ", item.GetType().GetProperties()
                .Where(p => p.PropertyType == typeof(string))
                .Select(p => p.GetValue(item)?.ToString()).Where(v => v is not null));
            if (!haystack.Contains(search, StringComparison.OrdinalIgnoreCase)) return false;
        }

        foreach (var (key, value) in filters)
        {
            if (string.IsNullOrWhiteSpace(value)) continue;
            var property = FindProperty(item, key);
            if (property is null) continue;
            var actual = property.GetValue(item)?.ToString();
            if (!string.Equals(actual, value, StringComparison.OrdinalIgnoreCase)) return false;
        }
        return true;
    }

    private static System.Reflection.PropertyInfo? FindProperty(object? item, string name)
        => string.IsNullOrWhiteSpace(name) ? null : item?.GetType().GetProperties().FirstOrDefault(p =>
            string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)
            || string.Equals(p.Name, char.ToUpperInvariant(name[0]) + name[1..], StringComparison.OrdinalIgnoreCase));

    private static void ValidateRequired(string entity, object instance)
    {
        if (entity == "students")
        {
            var lastName = instance.GetType().GetProperty("LastName")?.GetValue(instance) as string;
            var firstName = instance.GetType().GetProperty("FirstName")?.GetValue(instance) as string;
            if (string.IsNullOrWhiteSpace(lastName) || string.IsNullOrWhiteSpace(firstName))
                throw Errors.BadRequest("Укажите фамилию и имя студента");
        }
    }

    private void RequireAdmin()
    {
        if (!_user.IsAdmin) throw Errors.Forbidden("Операция доступна только учебной части");
    }
}