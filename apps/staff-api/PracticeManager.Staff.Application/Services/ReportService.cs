using Microsoft.EntityFrameworkCore;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Domain.Entities;
using PracticeManager.Staff.Domain.Enums;

namespace PracticeManager.Staff.Application.Services;

public sealed class ReportService : IReportService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IExcelService _excel;
    private readonly TimeProvider _clock;

    public ReportService(IAppDbContext db, ICurrentUser user, IExcelService excel, TimeProvider clock)
    {
        _db = db;
        _user = user;
        _excel = excel;
        _clock = clock;
    }

    private IQueryable<Practice> ScopedPractices()
        => _user.IsAdmin ? _db.Practices : _db.Practices.Where(p => p.TeacherId == _user.TeacherId);

    private IQueryable<Guid> ScopedPracticeIds() => ScopedPractices().Select(p => p.Id);

    private IQueryable<Guid> ScopedParticipantIds()
        => _db.PracticeParticipants.Where(p => ScopedPracticeIds().Contains(p.PracticeId)).Select(p => p.Id);

    public async Task<object> GetAsync(string report, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default)
        => new { report, items = await RowsAsync(report, filters, cancellationToken) };

    public async Task<(byte[] Content, string FileName)> ExportAsync(string report, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default)
    {
        var rows = await RowsAsync(report, filters, cancellationToken);
        var headers = report switch
        {
            "practices" => PracticeHeaders,
            "students" => StudentHeaders,
            "documents" => DocumentHeaders,
            "organizations" => OrganizationHeaders,
            "summary" => SummaryHeaders,
            _ => throw Errors.NotFound("Отчёт не найден")
        };
        var values = rows.Select(row => headers.Select(h => row.TryGetValue(h, out var value) ? value : null).ToArray()).ToArray();
        var footer = $"Сформировано: {_clock.GetUtcNow():dd.MM.yyyy HH:mm}, {_user.DisplayName}";
        var content = _excel.Export(headers, values, report switch
        {
            "practices" => "Практики",
            "students" => "Студенты",
            "documents" => "Документы",
            "organizations" => "Организации",
            _ => "Сводка"
        }, footer);
        return (content, $"{report}-report-{_clock.GetUtcNow():yyyy-MM-dd}.xlsx");
    }

    private static readonly string[] PracticeHeaders =
    [
        "Учебный год", "Специальность", "Группа", "Практика", "Вид практики", "Преподаватель",
        "Начало", "Окончание", "Часы", "Статус", "Участников", "Завершили"
    ];
    private static readonly string[] StudentHeaders =
    [
        "Студент", "Группа", "Практика", "Организация", "Статус", "Прогресс, %", "Документов принято", "Оценка"
    ];
    private static readonly string[] DocumentHeaders =
    [
        "Студент", "Группа", "Практика", "Документ", "Статус", "Версий", "Проверено", "Комментарий"
    ];
    private static readonly string[] OrganizationHeaders =
    [
        "Организация", "ИНН", "Договор", "Статус договора", "Действует с", "Действует по", "Практик", "Студентов"
    ];
    private static readonly string[] SummaryHeaders = ["Раздел", "Показатель", "Значение"];

    private async Task<List<Dictionary<string, object?>>> RowsAsync(string report, IReadOnlyDictionary<string, string?> filters, CancellationToken ct)
    {
        var practicesQuery = ScopedPractices().AsNoTracking().AsQueryable();
        if (filters.TryGetValue("academicYear", out var academicYear) && !string.IsNullOrWhiteSpace(academicYear))
            practicesQuery = practicesQuery.Where(p => p.AcademicYear == academicYear);
        if (filters.TryGetValue("groupId", out var group) && Guid.TryParse(group, out var gid)) practicesQuery = practicesQuery.Where(p => p.GroupId == gid);
        if (filters.TryGetValue("practiceTypeId", out var type) && Guid.TryParse(type, out var tid)) practicesQuery = practicesQuery.Where(p => p.PracticeTypeId == tid);
        if (filters.TryGetValue("status", out var status) && !string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<PracticeStatus>(status, ignoreCase: true, out var parsedStatus))
            practicesQuery = practicesQuery.Where(p => p.Status == parsedStatus);
        if (filters.TryGetValue("teacherId", out var teacher) && Guid.TryParse(teacher, out var tea) && _user.IsAdmin) practicesQuery = practicesQuery.Where(p => p.TeacherId == tea);
        if (filters.TryGetValue("specialtyId", out var specialty) && Guid.TryParse(specialty, out var sid))
            practicesQuery = practicesQuery.Where(p => _db.StudentGroups.Any(g => g.Id == p.GroupId && g.SpecialtyId == sid));
        var practices = await practicesQuery.ToListAsync(ct);
        var practiceIds = practices.Select(p => p.Id).ToList();
        var groups = await _db.StudentGroups.AsNoTracking().ToListAsync(ct);
        var specialties = await _db.Specialties.AsNoTracking().ToListAsync(ct);
        var teachers = await _db.Teachers.AsNoTracking().ToListAsync(ct);
        var types = await _db.PracticeTypes.AsNoTracking().ToListAsync(ct);
        var participants = await _db.PracticeParticipants.AsNoTracking().Where(p => practiceIds.Contains(p.PracticeId)).ToListAsync(ct);
        var students = await _db.Students.AsNoTracking().Where(s => participants.Select(p => p.StudentId).Contains(s.Id)).ToListAsync(ct);
        var documents = await _db.Documents.AsNoTracking().Where(d => participants.Select(p => p.Id).Contains(d.ParticipantId)).ToListAsync(ct);
        var assessments = await _db.Assessments.AsNoTracking().Where(a => participants.Select(p => p.Id).Contains(a.ParticipantId)).ToListAsync(ct);
        var organizations = await _db.Organizations.AsNoTracking().ToListAsync(ct);

        return report switch
        {
            "practices" => practices.Select(p => new Dictionary<string, object?>
            {
                ["Учебный год"] = p.AcademicYear,
                ["Специальность"] = specialties.FirstOrDefault(s => s.Id == groups.FirstOrDefault(g => g.Id == p.GroupId)?.SpecialtyId)?.Code,
                ["Группа"] = groups.FirstOrDefault(g => g.Id == p.GroupId)?.Name,
                ["Практика"] = p.Name,
                ["Вид практики"] = types.FirstOrDefault(t => t.Id == p.PracticeTypeId)?.Name,
                ["Преподаватель"] = TeacherName(teachers.FirstOrDefault(t => t.Id == p.TeacherId)),
                ["Начало"] = p.StartDate,
                ["Окончание"] = p.EndDate,
                ["Часы"] = p.Hours,
                ["Статус"] = StatusLabels.Get(p.Status),
                ["Участников"] = participants.Count(x => x.PracticeId == p.Id),
                ["Завершили"] = participants.Count(x => x.PracticeId == p.Id && x.Status == ParticipantStatus.completed)
            }).ToList(),
            "students" => participants.Select(p =>
            {
                var student = students.FirstOrDefault(s => s.Id == p.StudentId);
                var practice = practices.FirstOrDefault(x => x.Id == p.PracticeId);
                return new Dictionary<string, object?>
                {
                    ["Студент"] = student is null ? string.Empty : StudentName(student),
                    ["Группа"] = groups.FirstOrDefault(g => g.Id == student?.GroupId)?.Name,
                    ["Практика"] = practice?.Name,
                    ["Организация"] = organizations.FirstOrDefault(o => o.Id == p.OrganizationId)?.Name ?? "Образовательное учреждение",
                    ["Статус"] = StatusLabels.Get(p.Status),
                    ["Прогресс, %"] = p.ProgressPercent,
                    ["Документов принято"] = documents.Count(d => d.ParticipantId == p.Id && d.Status == DocumentStatus.accepted),
                    ["Оценка"] = assessments.FirstOrDefault(a => a.ParticipantId == p.Id)?.Grade
                };
            }).ToList(),
            "documents" => documents.Select(d =>
            {
                var participant = participants.FirstOrDefault(p => p.Id == d.ParticipantId);
                var student = students.FirstOrDefault(s => s.Id == participant?.StudentId);
                var review = _db.DocumentReviews.AsNoTracking().FirstOrDefault(r => r.DocumentId == d.Id);
                return new Dictionary<string, object?>
                {
                    ["Студент"] = student is null ? string.Empty : StudentName(student),
                    ["Группа"] = groups.FirstOrDefault(g => g.Id == student?.GroupId)?.Name,
                    ["Практика"] = practices.FirstOrDefault(x => x.Id == participant?.PracticeId)?.Name,
                    ["Документ"] = d.Name,
                    ["Статус"] = StatusLabels.Get(d.Status),
                    ["Версий"] = _db.DocumentVersions.AsNoTracking().Count(v => v.DocumentId == d.Id),
                    ["Проверено"] = d.ReviewedAt,
                    ["Комментарий"] = review?.Comment
                };
            }).ToList(),
            "organizations" => await OrganizationRowsAsync(practiceIds, participants, ct),
            "summary" => await SummaryRowsAsync(practices, participants, documents, ct),
            _ => throw Errors.NotFound("Отчёт не найден")
        };
    }

    private async Task<List<Dictionary<string, object?>>> OrganizationRowsAsync(List<Guid> practiceIds, List<PracticeParticipant> participants, CancellationToken ct)
    {
        var contracts = await _db.Contracts.AsNoTracking().ToListAsync(ct);
        var links = await _db.PracticeContracts.AsNoTracking().Where(l => practiceIds.Contains(l.PracticeId)).ToListAsync(ct);
        var rows = new List<Dictionary<string, object?>>();
        foreach (var contract in contracts)
        {
            var linkedPractices = links.Where(l => l.ContractId == contract.Id).Select(l => l.PracticeId).ToList();
            rows.Add(new Dictionary<string, object?>
            {
                ["Организация"] = _db.Organizations.AsNoTracking().FirstOrDefault(o => o.Id == contract.OrganizationId)?.Name,
                ["ИНН"] = _db.Organizations.AsNoTracking().FirstOrDefault(o => o.Id == contract.OrganizationId)?.Inn,
                ["Договор"] = contract.Number,
                ["Статус договора"] = StatusLabels.Get(contract.Status),
                ["Действует с"] = contract.ValidFrom,
                ["Действует по"] = contract.ValidTo,
                ["Практик"] = linkedPractices.Count,
                ["Студентов"] = participants.Count(p => linkedPractices.Contains(p.PracticeId))
            });
        }
        return rows;
    }

    private async Task<List<Dictionary<string, object?>>> SummaryRowsAsync(List<Practice> practices, List<PracticeParticipant> participants, List<Document> documents, CancellationToken ct)
    {
        var rows = new List<Dictionary<string, object?>>();
        foreach (var group in practices.GroupBy(p => p.Status))
            rows.Add(Row("Практики", StatusLabels.Get(group.Key), group.Count()));
        foreach (var group in await _db.PracticeTypes.AsNoTracking().ToListAsync(ct))
            rows.Add(Row("Виды практик", group.Name, practices.Count(p => p.PracticeTypeId == group.Id)));
        foreach (var group in await _db.Organizations.AsNoTracking().ToListAsync(ct))
            rows.Add(Row("Организации", group.Name, participants.Count(p => p.OrganizationId == group.Id)));
        foreach (var month in documents.GroupBy(d => new { d.CreatedAt.Year, d.CreatedAt.Month }).OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month))
        {
            rows.Add(Row("Документы за месяц", $"{month.Key.Month:00}.{month.Key.Year} подано", month.Count(d => d.Status == DocumentStatus.submitted || d.Status == DocumentStatus.accepted)));
            rows.Add(Row("Документы за месяц", $"{month.Key.Month:00}.{month.Key.Year} принято", month.Count(d => d.Status == DocumentStatus.accepted)));
        }
        return rows;
    }

    private static Dictionary<string, object?> Row(string section, string name, object? value)
        => new() { ["Раздел"] = section, ["Показатель"] = name, ["Значение"] = value };

    private static string TeacherName(Teacher? teacher)
        => teacher is null ? string.Empty : string.Join(' ', teacher.LastName, teacher.FirstName, teacher.MiddleName);

    private static string StudentName(Student student)
        => string.Join(' ', student.LastName, student.FirstName, student.MiddleName);
}
