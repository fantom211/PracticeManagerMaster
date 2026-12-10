using Microsoft.EntityFrameworkCore;
using PracticeManager.Api.Domain.Entities;
using PracticeManager.Api.Domain.Enums;
using PracticeManager.Api.Services;
using PracticeManager.Api.Services.DocumentGeneration;
using Packaging = DocumentFormat.OpenXml.Packaging;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace PracticeManager.Api.Data.Seed;

/// <summary>
/// Seeds the demo student and baseline practices once, then idempotently ensures the revision-1
/// rows (teacher comments and the additional ПМ.03 practice). Existing rows and their GUIDs are
/// never reset, deleted or recreated: every step looks entities up by business key first.
/// </summary>
public class DemoDataSeeder(AppDbContext db, IConfiguration configuration, FileStorage fileStorage, DocxTemplateRenderer renderer, ILogger<DemoDataSeeder> logger)
{
    private static readonly Guid StudentId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    private static readonly Guid RevisionPracticeId = Guid.Parse("00000000-0000-0000-0000-000000000020");
    private static readonly Guid RevisionParticipantId = Guid.Parse("00000000-0000-0000-0000-000000000020");
    private static readonly Guid RevisionOrganizationId = Guid.Parse("00000000-0000-0000-0000-000000000025");
    private static readonly Guid RevisionCollegeTeacherId = Guid.Parse("00000000-0000-0000-0000-000000000026");
    private static readonly Guid RevisionSupervisorTeacherId = Guid.Parse("00000000-0000-0000-0000-000000000027");
    private static readonly Guid RevisionAssessmentId = Guid.Parse("00000000-0000-0000-0000-000000000060");
    private static readonly Guid RevisionReportDocumentId = Guid.Parse("00000000-0000-0000-0000-000000000021");
    private static readonly Guid RevisionDiaryDocumentId = Guid.Parse("00000000-0000-0000-0000-000000000022");
    private static readonly Guid RevisionCharacteristicDocumentId = Guid.Parse("00000000-0000-0000-0000-000000000023");
    private static readonly Guid RevisionPlanDocumentId = Guid.Parse("00000000-0000-0000-0000-000000000024");

    private static readonly Guid WorkspaceCurriculumId = Guid.Parse("00000000-0000-0000-0000-000000000101");
    private static readonly Guid WorkspaceModule01Id = Guid.Parse("00000000-0000-0000-0000-000000000102");
    private static readonly Guid WorkspaceModule02Id = Guid.Parse("00000000-0000-0000-0000-000000000103");
    private static readonly Guid WorkspaceModule03Id = Guid.Parse("00000000-0000-0000-0000-000000000104");
    private static readonly Guid WorkspaceCoverTypeId = Guid.Parse("00000000-0000-0000-0000-000000000121");
    private static readonly Guid WorkspaceAssignmentTypeId = Guid.Parse("00000000-0000-0000-0000-000000000122");
    private static readonly Guid WorkspaceFeedbackTypeId = Guid.Parse("00000000-0000-0000-0000-000000000123");
    private static readonly Guid WorkspaceRequirementCoverId = Guid.Parse("00000000-0000-0000-0000-000000000131");
    private static readonly Guid WorkspaceRequirementAssignmentId = Guid.Parse("00000000-0000-0000-0000-000000000132");
    private static readonly Guid WorkspaceRequirementFeedbackId = Guid.Parse("00000000-0000-0000-0000-000000000133");
    private static readonly Guid WorkspaceTemplate01Id = Guid.Parse("00000000-0000-0000-0000-000000000141");
    private static readonly Guid WorkspaceTemplate02Id = Guid.Parse("00000000-0000-0000-0000-000000000142");
    private static readonly Guid WorkspaceTemplate03Id = Guid.Parse("00000000-0000-0000-0000-000000000143");
    private static readonly Guid WorkspaceAssignment01Id = Guid.Parse("00000000-0000-0000-0000-000000000151");
    private static readonly Guid WorkspaceAssignment02Id = Guid.Parse("00000000-0000-0000-0000-000000000152");
    private static readonly Guid WorkspaceAssignment03Id = Guid.Parse("00000000-0000-0000-0000-000000000153");
    private static readonly Guid WorkspaceCurrentCoverId = Guid.Parse("00000000-0000-0000-0000-000000000161");
    private static readonly Guid WorkspaceCurrentAssignmentId = Guid.Parse("00000000-0000-0000-0000-000000000162");
    private static readonly Guid WorkspaceCurrentFeedbackId = Guid.Parse("00000000-0000-0000-0000-000000000163");
    private static readonly Guid WorkspaceHistoryCoverId = Guid.Parse("00000000-0000-0000-0000-000000000164");
    private static readonly Guid WorkspaceHistoryAssignmentId = Guid.Parse("00000000-0000-0000-0000-000000000165");
    private static readonly Guid WorkspaceHistoryFeedbackId = Guid.Parse("00000000-0000-0000-0000-000000000166");
    private static readonly Guid WorkspaceRevisionCoverId = Guid.Parse("00000000-0000-0000-0000-000000000167");
    private static readonly Guid WorkspaceRevisionAssignmentId = Guid.Parse("00000000-0000-0000-0000-000000000168");
    private static readonly Guid WorkspaceRevisionFeedbackId = Guid.Parse("00000000-0000-0000-0000-000000000169");

    public async System.Threading.Tasks.Task SeedAsync()
    {
        var demoStudentId = Guid.Parse(configuration["Demo:StudentId"] ?? StudentId.ToString());

        if (!await db.Students.AnyAsync(s => s.Id == demoStudentId))
        {
            logger.LogInformation("Seeding baseline demo data...");
            await SeedBaselineAsync(demoStudentId);
        }
        else
        {
            if (!configuration.GetValue<bool>("Demo:RefreshExistingData"))
            {
                logger.LogInformation("Demo data exists; preserving API-managed curriculum and teacher decisions.");
                return;
            }
            logger.LogInformation("Baseline demo data already present; ensuring revision rows.");
        }

        await EnsureRevisionDataAsync(demoStudentId);
        await EnsureWorkspaceDataAsync(demoStudentId);
        await EnsureOrganizationContactsAsync();
    }

    private async System.Threading.Tasks.Task EnsureOrganizationContactsAsync()
    {
        var contacts = new Dictionary<string, (string Phone, string Email, string ContactPerson)>
        {
            ["ООО «Альфа»"] = ("+7 (495) 123-45-67", "info@alfa.example", "Смирнов Алексей Викторович"),
            ["ООО «Бета»"] = ("+7 (495) 234-56-78", "office@beta.example", "Кузнецова Ольга Сергеевна"),
            ["ООО «Гамма»"] = ("+7 (812) 345-67-89", "hr@gamma.example", "Фёдоров Дмитрий Андреевич")
        };

        var organizations = await db.Organizations
            .Where(o => contacts.Keys.Contains(o.Name))
            .ToListAsync();

        foreach (var organization in organizations)
        {
            var contact = contacts[organization.Name];
            if (string.IsNullOrWhiteSpace(organization.Phone)) organization.Phone = contact.Phone;
            if (string.IsNullOrWhiteSpace(organization.Email)) organization.Email = contact.Email;
            if (string.IsNullOrWhiteSpace(organization.ContactPerson)) organization.ContactPerson = contact.ContactPerson;
        }

        await db.SaveChangesAsync();
    }

    private async System.Threading.Tasks.Task SeedBaselineAsync(Guid demoStudentId)
    {
        var specialty = new Specialty { Id = Guid.NewGuid(), Code = "09.02.07", Name = "Информационные системы и программирование" };
        var group = new StudentGroup { Id = Guid.NewGuid(), Name = "ИС-21", SpecialtyId = specialty.Id, AdmissionYear = 2024, GraduationYear = 2028 };

        var student = new Student
        {
            Id = demoStudentId,
            LastName = "Иванов",
            FirstName = "Максим",
            MiddleName = "Сергеевич",
            FullNameDative = "Иванову Максиму Сергеевичу",
            FullNameGenitive = "Иванова Максима Сергеевича",
            GroupId = group.Id,
            StudentNumber = "ИС-21-001",
            Phone = "+7 (900) 123-45-67",
            Email = "ivanov@example.com"
        };

        var teacher = new Teacher
        {
            Id = Guid.NewGuid(),
            LastName = "Иванов",
            FirstName = "Петр",
            MiddleName = "Петрович",
            Position = "Преподаватель"
        };

        var teacherPast = new Teacher
        {
            Id = Guid.NewGuid(),
            LastName = "Сидорова",
            FirstName = "Анна",
            MiddleName = "Викторовна",
            Position = "Преподаватель"
        };

        var practiceTypeProd = new PracticeType { Id = Guid.NewGuid(), Name = "Производственная", Description = "Производственная практика" };

        var orgAlfa = new Organization
        {
            Id = Guid.NewGuid(),
            Name = "ООО «Альфа»",
            Inn = "7701234567",
            LegalAddress = "г. Москва, ул. Примерная, д. 1",
            ActualAddress = "г. Москва, ул. Примерная, д. 1",
            Phone = "+7 (495) 123-45-67",
            Email = "info@alfa.example",
            ContactPerson = "Смирнов Алексей Викторович"
        };

        var orgBeta = new Organization
        {
            Id = Guid.NewGuid(),
            Name = "ООО «Бета»",
            Inn = "7709876543",
            LegalAddress = "г. Москва, ул. Вторая, д. 5",
            ActualAddress = "г. Москва, ул. Вторая, д. 5",
            Phone = "+7 (495) 234-56-78",
            Email = "office@beta.example",
            ContactPerson = "Кузнецова Ольга Сергеевна"
        };

        var documentTypes = new List<DocumentType>
        {
            new() { Id = Guid.NewGuid(), Code = "report", Name = "Отчёт по практике" },
            new() { Id = Guid.NewGuid(), Code = "diary", Name = "Дневник практики" },
            new() { Id = Guid.NewGuid(), Code = "characteristic", Name = "Характеристика от организации" },
            new() { Id = Guid.NewGuid(), Code = "individual-plan", Name = "Индивидуальный план" },
            new() { Id = WorkspaceAssignmentTypeId, Code = "internship-assignment", Name = "Задание на практику" },
        };

        // --- Current practice: ПМ.02, in progress ---
        var currentPractice = new Practice
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            TeacherId = teacher.Id,
            PracticeTypeId = practiceTypeProd.Id,
            Name = "Производственная практика (по профилю специальности)",
            ProfessionalModule = "ПМ.02 Осуществление интеграции программных модулей",
            // The curriculum plans this practice across two academic years, so the
            // participant studies it in four semester periods (2 course → 3 course).
            Course = 2,
            Hours = 288,
            StartDate = new DateOnly(2025, 9, 1),
            EndDate = new DateOnly(2027, 3, 14),
            Status = ParticipantStatus.InProgress,
            CreatedAt = DateTimeOffset.UtcNow
        };

        var stages = new List<PracticeStage>
        {
            new() { Id = Guid.NewGuid(), PracticeId = currentPractice.Id, Order = 1, Course = 2, Semester = 3,
                Name = "2 курс · 3 семестр", Description = "Период учебного плана: 2 курс, 3 семестр.",
                PlannedStart = new DateOnly(2025, 9, 1), PlannedEnd = new DateOnly(2026, 1, 31), PlannedHours = 72 },
            new() { Id = Guid.NewGuid(), PracticeId = currentPractice.Id, Order = 2, Course = 2, Semester = 4,
                Name = "2 курс · 4 семестр", Description = "Период учебного плана: 2 курс, 4 семестр.",
                PlannedStart = new DateOnly(2026, 2, 1), PlannedEnd = new DateOnly(2026, 6, 30), PlannedHours = 72 },
            new() { Id = Guid.NewGuid(), PracticeId = currentPractice.Id, Order = 3, Course = 3, Semester = 5,
                Name = "3 курс · 5 семестр", Description = "Период учебного плана: 3 курс, 5 семестр.",
                PlannedStart = new DateOnly(2026, 9, 1), PlannedEnd = new DateOnly(2027, 1, 31), PlannedHours = 72 },
            new() { Id = Guid.NewGuid(), PracticeId = currentPractice.Id, Order = 4, Course = 3, Semester = 6,
                Name = "3 курс · 6 семестр", Description = "Период учебного плана: 3 курс, 6 семестр.",
                PlannedStart = new DateOnly(2027, 2, 1), PlannedEnd = new DateOnly(2027, 3, 14), PlannedHours = 72 },
        };
        currentPractice.Stages = stages;

        var currentParticipant = new PracticeParticipant
        {
            Id = Guid.NewGuid(),
            PracticeId = currentPractice.Id,
            StudentId = student.Id,
            OrganizationId = orgAlfa.Id,
            ExternalSupervisorName = "Петров Сергей Александрович",
            ExternalSupervisorPosition = "Руководитель отдела разработки",
            Status = ParticipantStatus.InProgress,
            Result = AssessmentResult.NotAssessed,
            ProgressPercent = 63,
            CurrentStageId = stages[2].Id
        };

        var stageProgress = new List<ParticipantStage>
        {
            new() { Id = Guid.NewGuid(), ParticipantId = currentParticipant.Id, StageId = stages[0].Id, Status = StageStatus.Completed, CompletedHours = 72, CompletedAt = SeedTime("2026-01-31T18:00:00+03:00") },
            new() { Id = Guid.NewGuid(), ParticipantId = currentParticipant.Id, StageId = stages[1].Id, Status = StageStatus.Completed, CompletedHours = 72, CompletedAt = SeedTime("2026-06-30T18:00:00+03:00") },
            new() { Id = Guid.NewGuid(), ParticipantId = currentParticipant.Id, StageId = stages[2].Id, Status = StageStatus.InProgress, CompletedHours = 36 },
            new() { Id = Guid.NewGuid(), ParticipantId = currentParticipant.Id, StageId = stages[3].Id, Status = StageStatus.NotStarted },
        };

        var tasks = new List<Domain.Entities.Task>
        {
            new()
            {
                Id = Guid.NewGuid(), ParticipantId = currentParticipant.Id,
                Title = "Изучить документацию по проекту", Deadline = new DateOnly(2027, 3, 5),
                Status = Domain.Enums.TaskStatus.Accepted, IsGroup = false, CreatedAt = DateTimeOffset.UtcNow.AddDays(-15)
            },
            new()
            {
                Id = Guid.NewGuid(), ParticipantId = currentParticipant.Id,
                Title = "Разработать модуль авторизации", Deadline = new DateOnly(2027, 3, 10),
                Status = Domain.Enums.TaskStatus.Submitted, IsGroup = false, CreatedAt = DateTimeOffset.UtcNow.AddDays(-15)
            },
            new()
            {
                Id = Guid.NewGuid(), ParticipantId = currentParticipant.Id,
                Title = "Подготовить отчёт по практике", Deadline = new DateOnly(2027, 3, 13),
                Status = Domain.Enums.TaskStatus.InProgress, IsGroup = false, CreatedAt = DateTimeOffset.UtcNow.AddDays(-15)
            },
        };

        var diaryEntries = new List<DiaryEntry>
        {
            Entry(1, "2027-03-03", "Изучение документации по проекту, настройка среды разработки"),
            Entry(2, "2027-03-04", "Разработка модуля авторизации"),
            Entry(3, "2027-03-05", "Написание тестов и проверка API"),
            Entry(4, "2027-03-06", "Подготовка раздела отчёта о выполненных работах"),
            Entry(5, "2027-03-09", "Исправление замечаний руководителя"),
            Entry(6, "2027-03-10", "Оформление дневника практики"),
        };
        DiaryEntry Entry(int order, string date, string work) => new()
        {
            Id = Guid.NewGuid(),
            ParticipantId = currentParticipant.Id,
            Date = DateOnly.Parse(date),
            WorkDescription = work,
            SupervisorMark = "выполнено",
            SortOrder = order
        };

        const string reportContent =
            "В ходе производственной практики по модулю ПМ.02 я участвовал в разработке и интеграции программных " +
            "модулей информационной системы учёта практик. Были изучены требования к взаимодействию модулей, " +
            "разработан модуль авторизации пользователей, выполнено тестирование API и подготовлена техническая документация.\n\n" +
            "Также были выполнены задачи по настройке среды разработки, написанию unit-тестов и устранению замечаний " +
            "руководителя практики. Работа велась с использованием современных инструментов разработки и систем контроля версий.";

        // --- Past practice: ПМ.01, completed ---
        var pastPractice = new Practice
        {
            Id = Guid.NewGuid(),
            GroupId = group.Id,
            TeacherId = teacherPast.Id,
            PracticeTypeId = practiceTypeProd.Id,
            Name = "Производственная практика (по профилю специальности)",
            ProfessionalModule = "ПМ.01 Разработка модулей программного обеспечения для компьютерных систем",
            Course = 3,
            Hours = 144,
            StartDate = new DateOnly(2026, 10, 1),
            EndDate = new DateOnly(2026, 10, 14),
            Status = ParticipantStatus.Completed,
            CreatedAt = DateTimeOffset.UtcNow.AddMonths(-5)
        };

        var pastParticipant = new PracticeParticipant
        {
            Id = Guid.NewGuid(),
            PracticeId = pastPractice.Id,
            StudentId = student.Id,
            OrganizationId = orgBeta.Id,
            ExternalSupervisorName = "Кузнецова Ольга Игоревна",
            ExternalSupervisorPosition = "Руководитель практики от организации",
            Status = ParticipantStatus.Completed,
            Result = AssessmentResult.Passed,
            ProgressPercent = 100
        };

        var pastAssessment = new Assessment
        {
            Id = Guid.NewGuid(),
            ParticipantId = pastParticipant.Id,
            TeacherId = teacherPast.Id,
            Grade = "5 (отлично)",
            Result = AssessmentResult.Passed,
            Comment = "Практика пройдена в полном объёме, замечаний нет.",
            AssessedAt = SeedTime("2026-10-14T15:00:00+03:00")
        };

        // --- Documents for the current practice ---
        var reportType = documentTypes.First(t => t.Code == "report");
        var diaryType = documentTypes.First(t => t.Code == "diary");
        var characteristicType = documentTypes.First(t => t.Code == "characteristic");
        var planType = documentTypes.First(t => t.Code == "individual-plan");

        var reportDocument = new Document
        {
            Id = Guid.NewGuid(), ParticipantId = currentParticipant.Id, DocumentTypeId = reportType.Id,
            Name = "Отчёт по практике", Status = DocumentStatus.Submitted, Content = reportContent,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-20), UpdatedAt = SeedTime("2027-03-12T14:32:00+03:00")
        };

        var diaryDocument = new Document
        {
            Id = Guid.NewGuid(), ParticipantId = currentParticipant.Id, DocumentTypeId = diaryType.Id,
            Name = "Дневник практики", Status = DocumentStatus.Accepted,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-20), UpdatedAt = SeedTime("2027-03-10T16:20:00+03:00")
        };

        const string characteristicText =
            "Студент Иванов М. С. за время прохождения практики в ООО «Альфа» проявил себя как ответственный и " +
            "технически грамотный специалист. Порученные задачи выполнял в установленные сроки, демонстрировал " +
            "самостоятельность при решении технических вопросов и хорошее владение современным стеком разработки.";

        var characteristicDocument = new Document
        {
            Id = Guid.NewGuid(), ParticipantId = currentParticipant.Id, DocumentTypeId = characteristicType.Id,
            Name = "Характеристика от организации", Status = DocumentStatus.Returned, Content = characteristicText,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-20), UpdatedAt = SeedTime("2027-03-09T12:15:00+03:00")
        };

        var planDocument = new Document
        {
            Id = Guid.NewGuid(), ParticipantId = currentParticipant.Id, DocumentTypeId = planType.Id,
            Name = "Индивидуальный план", Status = DocumentStatus.NotUploaded,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-20), UpdatedAt = DateTimeOffset.UtcNow.AddDays(-20)
        };

        var notifications = new List<Notification>
        {
            new()
            {
                Id = Guid.NewGuid(), StudentId = student.Id,
                Title = "Документ «Характеристика от организации» возвращён на доработку",
                Message = "Необходимо добавить информацию о задачах.", IsRead = false,
                Link = $"/documents/{characteristicDocument.Id}",
                CreatedAt = SeedTime("2027-03-09T12:20:00+03:00")
            },
            new()
            {
                Id = Guid.NewGuid(), StudentId = student.Id,
                Title = "Практика началась. Удачной работы!",
                Message = "Производственная практика (по профилю специальности) началась 01.09.2025.", IsRead = false,
                CreatedAt = SeedTime("2025-09-01T09:00:00+03:00")
            },
            new()
            {
                Id = Guid.NewGuid(), StudentId = student.Id,
                Title = "Документ «Дневник практики» принят",
                Message = "Руководитель практики принял дневник практики без замечаний.", IsRead = true,
                Link = $"/documents/{diaryDocument.Id}",
                CreatedAt = SeedTime("2027-03-10T16:25:00+03:00")
            },
        };

        db.AddRange(specialty, group, student, teacher, teacherPast, practiceTypeProd, orgAlfa, orgBeta);
        db.AddRange(documentTypes);
        db.AddRange(currentPractice, pastPractice);
        db.AddRange(stages);
        db.Add(currentParticipant);
        db.AddRange(stageProgress);
        db.AddRange(tasks);
        db.AddRange(diaryEntries);
        db.Add(pastParticipant);
        db.Add(pastAssessment);
        db.AddRange(reportDocument, diaryDocument, characteristicDocument, planDocument);
        db.AddRange(notifications);

        await db.SaveChangesAsync();

        var typeIds = documentTypes.ToDictionary(t => t.Code, t => t.Id);
        await EnsureTemplatesAsync(typeIds);
        await db.SaveChangesAsync();

        await GenerateSeedVersionAsync(reportDocument, 1, null, null, null, reportDocument.UpdatedAt);
        await GenerateSeedVersionAsync(diaryDocument, 1, null, null, null, diaryDocument.UpdatedAt);
        await GenerateSeedVersionAsync(characteristicDocument, 1, null, null, "Необходимо добавить информацию о задачах", characteristicDocument.UpdatedAt);

        await db.SaveChangesAsync();
        logger.LogInformation("Baseline demo data seeded successfully.");
    }

    private async System.Threading.Tasks.Task EnsureRevisionDataAsync(Guid studentId)
    {
        var student = await db.Students.FirstOrDefaultAsync(s => s.Id == studentId);
        if (student == null)
        {
            logger.LogWarning("Demo student {StudentId} not found; revision seed skipped.", studentId);
            return;
        }

        var typeIds = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in new[] { "report", "diary", "characteristic", "individual-plan", "internship-assignment" })
        {
            typeIds[code] = await EnsureDocumentTypeAsync(code);
        }

        await EnsureTemplatesAsync(typeIds);
        await EnsureRevisionPracticeAsync(student, typeIds);
        await EnsureTeacherCommentsAsync(studentId);
        await SyncLegacyTeacherCommentsAsync();
        await db.SaveChangesAsync();
    }

    private async System.Threading.Tasks.Task EnsureWorkspaceDataAsync(Guid studentId)
    {
        var student = await db.Students
            .Include(s => s.Group).ThenInclude(g => g!.Specialty)
            .FirstOrDefaultAsync(s => s.Id == studentId);
        if (student?.Group?.Specialty == null)
        {
            logger.LogWarning("Demo student {StudentId} or group not found; workspace seed skipped.", studentId);
            return;
        }

        var coverTypeId = await EnsureWorkspaceDocumentTypeAsync("cover-page", WorkspaceCoverTypeId, "Титульный лист", false);
        var assignmentTypeId = await EnsureWorkspaceDocumentTypeAsync("internship-assignment", WorkspaceAssignmentTypeId, "Задание на практику", false);
        var feedbackTypeId = await EnsureWorkspaceDocumentTypeAsync("feedback-evaluation", WorkspaceFeedbackTypeId, "Отзыв и оценка", false);

        await EnsureCurriculumAsync(student);
        await RemoveDuplicatePracticesAsync(studentId);
        await EnsureModulePracticesAsync(studentId);
        await EnsureDemoPracticePeriodsAsync(studentId);
        await RemoveLegacyPracticeStagesAsync(studentId);
        await EnsureStagePlanAsync(studentId);
        await EnsureDocumentRequirementsAsync(coverTypeId, assignmentTypeId, feedbackTypeId);
        await EnsureAssignmentsAsync(studentId);
        await EnsureWorkspaceDocumentsAsync(studentId, coverTypeId, assignmentTypeId, feedbackTypeId);

        var templateTypes = await db.DocumentTypes.ToDictionaryAsync(t => t.Code, t => t.Id);
        await EnsureTemplatesAsync(templateTypes);

        await db.SaveChangesAsync();
        logger.LogInformation("Student workspace data ensured.");
    }

    private async System.Threading.Tasks.Task<Guid> EnsureWorkspaceDocumentTypeAsync(
        string code, Guid fallbackId, string name, bool generationEnabled)
    {
        var existing = await db.DocumentTypes.FirstOrDefaultAsync(t => t.Code == code);
        if (existing != null)
        {
            existing.GenerationEnabled = generationEnabled;
            return existing.Id;
        }

        db.DocumentTypes.Add(new DocumentType
        {
            Id = fallbackId,
            Code = code,
            Name = name,
            GenerationEnabled = generationEnabled
        });
        await db.SaveChangesAsync();
        return fallbackId;
    }

    private async System.Threading.Tasks.Task EnsureCurriculumAsync(Student student)
    {
        var specialty = student.Group!.Specialty!;
        var productionType = await EnsurePracticeTypeAsync(
            "Производственная", "Производственная практика", Guid.Parse("00000000-0000-0000-0000-000000000090"));
        var educationalType = await EnsurePracticeTypeAsync(
            "Учебная", "Учебная практика", Guid.Parse("00000000-0000-0000-0000-000000000091"));

        var curriculum = await db.Curricula
            .FirstOrDefaultAsync(c => c.SpecialtyId == specialty.Id && c.AdmissionYear == student.Group.AdmissionYear);
        if (curriculum == null)
        {
            curriculum = new Curriculum
            {
                Id = WorkspaceCurriculumId,
                SpecialtyId = specialty.Id,
                Name = $"Учебный план {specialty.Code}, набор {student.Group.AdmissionYear}",
                AdmissionYear = student.Group.AdmissionYear,
                GraduationYear = student.Group.GraduationYear
            };
            db.Curricula.Add(curriculum);
            await db.SaveChangesAsync();
        }

        var moduleDefs = new[]
        {
            (Id: WorkspaceModule01Id, Code: "ПМ.01", Order: 1,
                Name: "Разработка модулей программного обеспечения для компьютерных систем"),
            (Id: WorkspaceModule02Id, Code: "ПМ.02", Order: 2,
                Name: "Осуществление интеграции программных модулей"),
            (Id: WorkspaceModule03Id, Code: "ПМ.03", Order: 3,
                Name: "Ревьюирование программных продуктов")
        };

        var modules = new Dictionary<string, ProfessionalModule>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in moduleDefs)
        {
            var module = await db.ProfessionalModules
                .FirstOrDefaultAsync(m => m.CurriculumId == curriculum.Id && m.Code == def.Code);
            if (module == null)
            {
                module = new ProfessionalModule
                {
                    Id = def.Id,
                    CurriculumId = curriculum.Id,
                    Code = def.Code,
                    Name = def.Name,
                    Order = def.Order
                };
                db.ProfessionalModules.Add(module);
                await db.SaveChangesAsync();
            }
            else
            {
                module.Name = def.Name;
                module.Order = def.Order;
            }

            modules[def.Code] = module;
        }

        // The curriculum contains exactly two practice types per professional module:
        // one educational (УП) and one production (ПП). The three workflow stages belong
        // to each concrete practice and are created separately below.
        var curriculumDefs = new[]
        {
            (Module: "ПМ.01", Order: 1, Kind: "УП", Course: 2, Semester: 3, Hours: 108, Name: "УП01"),
            (Module: "ПМ.01", Order: 2, Kind: "ПП", Course: 3, Semester: 5, Hours: 216, Name: "ПП01"),
            (Module: "ПМ.02", Order: 1, Kind: "УП", Course: 2, Semester: 4, Hours: 36, Name: "УП02"),
            (Module: "ПМ.02", Order: 2, Kind: "ПП", Course: 2, Semester: 3, Hours: 288, Name: "ПП02"),
            (Module: "ПМ.03", Order: 1, Kind: "УП", Course: 3, Semester: 6, Hours: 36, Name: "УП03"),
            (Module: "ПМ.03", Order: 2, Kind: "ПП", Course: 3, Semester: 6, Hours: 144, Name: "ПП03")
        };

        var curriculumPractices = new List<CurriculumPractice>();
        foreach (var def in curriculumDefs)
        {
            var module = modules[def.Module];
            var practiceType = def.Kind == "УП" ? educationalType : productionType;
            var curriculumPractice = await db.CurriculumPractices
                .Where(cp => cp.ProfessionalModuleId == module.Id && cp.PracticeTypeId == practiceType.Id)
                .OrderBy(cp => cp.Order)
                .FirstOrDefaultAsync();
            if (curriculumPractice == null)
            {
                curriculumPractice = new CurriculumPractice
                {
                    Id = Guid.NewGuid(),
                    ProfessionalModuleId = module.Id,
                    Order = def.Order
                };
                db.CurriculumPractices.Add(curriculumPractice);
            }

            curriculumPractice.PracticeTypeId = practiceType.Id;
            curriculumPractice.Name = def.Name;
            curriculumPractice.Order = def.Order;
            curriculumPractice.Course = def.Course;
            curriculumPractice.Semester = def.Semester;
            curriculumPractice.TotalHours = def.Hours;
            curriculumPractices.Add(curriculumPractice);
        }

        var allEntries = await db.CurriculumPractices
            .Where(cp => cp.ProfessionalModule!.CurriculumId == curriculum.Id)
            .ToListAsync();
        foreach (var canonical in curriculumPractices)
        {
            var obsolete = allEntries
                .Where(cp => cp.ProfessionalModuleId == canonical.ProfessionalModuleId
                    && cp.PracticeTypeId == canonical.PracticeTypeId
                    && cp.Id != canonical.Id)
                .ToList();
            var canonicalVersions = await db.AssignmentTemplates
                .Where(t => t.CurriculumPracticeId == canonical.Id)
                .Select(t => t.Version)
                .ToListAsync();
            var takenVersions = canonicalVersions.ToHashSet();
            foreach (var entry in obsolete)
            {
                await db.Practices.Where(p => p.CurriculumPracticeId == entry.Id)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.CurriculumPracticeId, canonical.Id));

                var templates = await db.AssignmentTemplates
                    .Where(t => t.CurriculumPracticeId == entry.Id)
                    .ToListAsync();
                foreach (var template in templates)
                {
                    if (takenVersions.Add(template.Version))
                    {
                        template.CurriculumPracticeId = canonical.Id;
                        continue;
                    }

                    // The canonical entry already has a template with this version; re-point
                    // issued assignments to it before removing the duplicate template.
                    var existing = db.AssignmentTemplates.Local.FirstOrDefault(t =>
                            t.CurriculumPracticeId == canonical.Id
                            && t.Version == template.Version
                            && t.Id != template.Id)
                        ?? await db.AssignmentTemplates.FirstAsync(t =>
                            t.CurriculumPracticeId == canonical.Id && t.Version == template.Version);
                    await db.ParticipantAssignments
                        .Where(a => a.TemplateId == template.Id)
                        .ExecuteUpdateAsync(setters => setters.SetProperty(a => a.TemplateId, existing.Id));
                    db.AssignmentTemplates.Remove(template);
                }

                db.CurriculumPractices.Remove(entry);
            }
        }

        await db.SaveChangesAsync();

        // Link practices created by older seed revisions to the matching curriculum entry.
        // A practice is matched by module and practice kind, then by curriculum order.
        var practices = await db.Practices
            .Where(p => p.GroupId == student.GroupId)
            .Include(p => p.PracticeType)
            .ToListAsync();

        foreach (var practice in practices)
        {
            var code = practice.ProfessionalModule.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (code == null || !modules.TryGetValue(code, out var module))
            {
                continue;
            }

            var isEducational = practice.PracticeType?.Name.StartsWith("Учеб", StringComparison.OrdinalIgnoreCase) == true;
            var targetTypeId = isEducational ? educationalType.Id : productionType.Id;

            var current = curriculumPractices.FirstOrDefault(cp => cp.Id == practice.CurriculumPracticeId);
            if (current != null
                && current.ProfessionalModuleId == module.Id
                && current.PracticeTypeId == targetTypeId)
            {
                continue;
            }

            practice.ProfessionalModuleId = module.Id;
            var target = curriculumPractices
                .Where(cp => cp.ProfessionalModuleId == module.Id && cp.PracticeTypeId == targetTypeId)
                .OrderBy(cp => cp.Order)
                .FirstOrDefault();
            if (target != null)
            {
                practice.CurriculumPracticeId = target.Id;
            }
        }

        await db.SaveChangesAsync();
    }

    private async System.Threading.Tasks.Task<PracticeType> EnsurePracticeTypeAsync(
        string name, string description, Guid fallbackId)
    {
        var existing = await db.PracticeTypes.FirstOrDefaultAsync(p => p.Name == name);
        if (existing != null)
        {
            return existing;
        }

        var created = new PracticeType
        {
            Id = fallbackId,
            Name = name,
            Description = description
        };
        db.PracticeTypes.Add(created);
        await db.SaveChangesAsync();
        return created;
    }

    /// <summary>
    /// Older seed revisions linked several practices of one module to the same curriculum
    /// entry. Keep the practice that already owns the demo documents and remove the empty
    /// duplicates created by the rework, so every curriculum entry has exactly one practice.
    /// </summary>
    private async System.Threading.Tasks.Task RemoveDuplicatePracticesAsync(Guid studentId)
    {
        var groupId = await db.Students
            .Where(s => s.Id == studentId)
            .Select(s => s.GroupId)
            .FirstOrDefaultAsync();
        if (groupId == Guid.Empty)
        {
            return;
        }

        var practices = await db.Practices
            .Where(p => p.GroupId == groupId && p.CurriculumPracticeId != null)
            .Include(p => p.Stages)
            .Include(p => p.Participants).ThenInclude(pp => pp.Documents)
            .Include(p => p.Participants).ThenInclude(pp => pp.StageProgress)
            .Include(p => p.Participants).ThenInclude(pp => pp.Tasks)
            .Include(p => p.Participants).ThenInclude(pp => pp.DiaryEntries)
            .Include(p => p.Participants).ThenInclude(pp => pp.Assessment)
            .Include(p => p.Participants).ThenInclude(pp => pp.Assignment)
            .ToListAsync();

        var duplicateGroups = practices
            .GroupBy(p => p.CurriculumPracticeId!.Value)
            .Where(g => g.Count() > 1)
            .ToList();

        foreach (var group in duplicateGroups)
        {
            var ordered = group
                .OrderByDescending(DataScore)
                .ThenBy(p => p.CreatedAt)
                .ToList();

            foreach (var extra in ordered.Skip(1))
            {
                if (!IsDisposable(extra))
                {
                    continue;
                }

                foreach (var participant in extra.Participants)
                {
                    db.ParticipantStages.RemoveRange(participant.StageProgress);
                    db.PracticeParticipants.Remove(participant);
                }

                db.PracticeStages.RemoveRange(extra.Stages);
                db.Practices.Remove(extra);
            }
        }

        await db.SaveChangesAsync();
    }

    private static int DataScore(Practice practice) =>
        practice.Participants.Sum(p =>
            p.Documents.Count(d => d.DeletedAt == null) * 10
            + p.Tasks.Count
            + p.DiaryEntries.Count
            + (p.Assessment != null ? 5 : 0)
            + (p.Assignment != null ? 5 : 0));

    private static bool IsDisposable(Practice practice) =>
        practice.Participants.All(p =>
            p.Documents.Count(d => d.DeletedAt == null) == 0
            && p.Tasks.Count == 0
            && p.DiaryEntries.Count == 0
            && p.Assessment == null
            && p.Assignment == null);

    /// <summary>
    /// Creates the concrete practice delivery and the student's participation for every
    /// curriculum practice that does not have one yet. Existing practices keep their dates,
    /// status and documents; only their curriculum links are refreshed.
    /// </summary>
    private async System.Threading.Tasks.Task EnsureModulePracticesAsync(Guid studentId)
    {
        var student = await db.Students
            .Include(s => s.Group)
            .FirstOrDefaultAsync(s => s.Id == studentId);
        if (student?.Group == null)
        {
            return;
        }

        var curriculumPractices = await db.CurriculumPractices
            .Include(cp => cp.ProfessionalModule)
            .Include(cp => cp.PracticeType)
            .Where(cp => cp.ProfessionalModule != null && cp.ProfessionalModule.CurriculumId == WorkspaceCurriculumId)
            .OrderBy(cp => cp.ProfessionalModule!.Order)
            .ThenBy(cp => cp.Order)
            .ToListAsync();
        if (curriculumPractices.Count == 0)
        {
            return;
        }

        var organizations = await db.Organizations.OrderBy(o => o.Name).ToListAsync();
        var teacher = await db.Teachers.OrderBy(t => t.LastName).FirstOrDefaultAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var practices = await db.Practices
            .Where(p => p.GroupId == student.GroupId)
            .Include(p => p.Participants)
            .ToListAsync();

        var index = 0;
        foreach (var curriculumPractice in curriculumPractices)
        {
            index++;
            var module = curriculumPractice.ProfessionalModule!;
            var practice = practices.FirstOrDefault(p => p.CurriculumPracticeId == curriculumPractice.Id);
            if (practice == null)
            {
                var (start, end) = ResolvePracticePeriod(curriculumPractice, student.Group);
                // Calendar dates describe the academic plan. Only the instructor starts
                // or completes a concrete delivery of that plan.
                var status = ParticipantStatus.NotStarted;
                var organization = organizations.Count > 0
                    ? organizations[(index - 1) % organizations.Count]
                    : null;

                practice = new Practice
                {
                    Id = Guid.NewGuid(),
                    GroupId = student.GroupId,
                    TeacherId = teacher?.Id ?? Guid.Empty,
                    PracticeTypeId = curriculumPractice.PracticeTypeId,
                    ProfessionalModuleId = module.Id,
                    CurriculumPracticeId = curriculumPractice.Id,
                    Name = curriculumPractice.Name,
                    ProfessionalModule = $"{module.Code} {module.Name}",
                    Course = curriculumPractice.Course,
                    Hours = curriculumPractice.TotalHours,
                    StartDate = start,
                    EndDate = end,
                    Status = status,
                    CreatedAt = DateTimeOffset.UtcNow
                };
                db.Practices.Add(practice);
                practices.Add(practice);

                db.PracticeParticipants.Add(new PracticeParticipant
                {
                    Id = Guid.NewGuid(),
                    PracticeId = practice.Id,
                    StudentId = studentId,
                    OrganizationId = organization?.Id ?? Guid.Empty,
                    Status = status,
                    Result = status == ParticipantStatus.Completed
                        ? AssessmentResult.Passed
                        : AssessmentResult.NotAssessed,
                    ProgressPercent = 0
                });
            }
            else
            {
                practice.Name = curriculumPractice.Name;
                practice.PracticeTypeId = curriculumPractice.PracticeTypeId;
                practice.ProfessionalModuleId = module.Id;
                practice.ProfessionalModule = $"{module.Code} {module.Name}";
                practice.Course = curriculumPractice.Course;
                practice.Hours = curriculumPractice.TotalHours;
            }
        }

        await db.SaveChangesAsync();
    }

    private static (DateOnly Start, DateOnly End) ResolvePracticePeriod(
        CurriculumPractice curriculumPractice, StudentGroup group)
    {
        // The ПМ.02 production practice is planned across two academic years.
        if (curriculumPractice.TotalHours >= 288)
        {
            return (new DateOnly(2025, 9, 1), new DateOnly(2027, 3, 14));
        }

        var academicYear = group.AdmissionYear + Math.Max(0, (curriculumPractice.Course ?? 0) - 1);
        var semesterStart = (curriculumPractice.Semester ?? 0) % 2 == 1
            ? new DateOnly(academicYear, 9, 1)
            : new DateOnly(academicYear + 1, 2, 1);

        var isEducational = curriculumPractice.PracticeType?.Name
            .StartsWith("Учеб", StringComparison.OrdinalIgnoreCase) == true;
        var offset = isEducational
            ? 0
            : 30 + (curriculumPractice.Order - 1) % 3 * 14;

        var start = semesterStart.AddDays(offset);
        return (start, start.AddDays(13));
    }

    private static bool IsPrimaryPractice(Practice practice)
    {
        // Only the production practice of each module carries the demo document set;
        // educational practices and not-yet-started practices start empty.
        var isProduction = practice.PracticeType?.Name
                .StartsWith("Производственная", StringComparison.OrdinalIgnoreCase) == true
            || practice.Name.StartsWith("Производственная", StringComparison.OrdinalIgnoreCase);
        if (!isProduction)
        {
            return false;
        }

        var curriculumPractice = practice.CurriculumPractice;
        var module = practice.Module ?? curriculumPractice?.ProfessionalModule;
        if (curriculumPractice == null || module == null)
        {
            return true;
        }

        var first = module.CurriculumPractices
            .Where(cp => cp.PracticeTypeId == curriculumPractice.PracticeTypeId)
            .OrderBy(cp => cp.Order)
            .FirstOrDefault();
        return first == null || first.Id == curriculumPractice.Id;
    }

    /// <summary>
    /// Keeps the demo ПМ.02 practice aligned with the two-year curriculum plan. Baseline
    /// databases created before the curriculum rework keep their original short period, so
    /// the dates are refreshed idempotently on every start.
    /// </summary>
    private async System.Threading.Tasks.Task EnsureDemoPracticePeriodsAsync(Guid studentId)
    {
        var participant = await db.PracticeParticipants
            .Include(p => p.Practice).ThenInclude(p => p!.PracticeType)
            .FirstOrDefaultAsync(p => p.StudentId == studentId
                && p.Practice!.ProfessionalModule.StartsWith("ПМ.02")
                && p.Practice.PracticeType!.Name.StartsWith("Производственная"));

        var practice = participant?.Practice;
        if (practice == null)
        {
            return;
        }

        var start = new DateOnly(2025, 9, 1);
        var end = new DateOnly(2027, 3, 14);
        practice.StartDate = start;
        practice.EndDate = end;
        practice.Course = 2;
        practice.Hours = 288;

        // The demo starts its current practice only while the group has no practice started
        // by an instructor. Once a current practice exists, the teacher's choice is kept.
        var hasCurrent = await db.Practices
            .AnyAsync(p => p.GroupId == practice.GroupId && p.Status == ParticipantStatus.InProgress);
        if (!hasCurrent)
        {
            practice.Status = ParticipantStatus.InProgress;
            var participants = await db.PracticeParticipants
                .Where(p => p.PracticeId == practice.Id)
                .ToListAsync();
            foreach (var item in participants)
            {
                item.Status = ParticipantStatus.InProgress;
            }
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// The curriculum used to be stored as nested period stages inside every practice. A practice
    /// is now the internship stage itself (УП.01, ПП.01, ...), so the nested rows are removed and
    /// documents/participants are detached from them. The schedule still lives on the practice.
    /// </summary>
    private async System.Threading.Tasks.Task RemoveLegacyPracticeStagesAsync(Guid studentId)
    {
        var participants = await db.PracticeParticipants
            .Where(p => p.StudentId == studentId)
            .Include(p => p.Practice).ThenInclude(pr => pr!.Stages)
            .Include(p => p.StageProgress)
            .ToListAsync();

        var stages = participants
            .SelectMany(p => p.Practice!.Stages)
            .DistinctBy(s => s.Id)
            .ToList();
        if (stages.Count == 0)
        {
            return;
        }

        var stageIds = stages.Select(s => s.Id).ToHashSet();

        var progress = await db.ParticipantStages
            .Where(ps => stageIds.Contains(ps.StageId))
            .ToListAsync();
        db.ParticipantStages.RemoveRange(progress);

        var documents = await db.Documents
            .Where(d => d.PracticeStageId != null && stageIds.Contains(d.PracticeStageId.Value))
            .ToListAsync();
        foreach (var document in documents)
        {
            document.PracticeStageId = null;
        }

        foreach (var participant in participants)
        {
            if (participant.CurrentStageId is { } currentId && stageIds.Contains(currentId))
            {
                participant.CurrentStageId = null;
            }
        }

        db.PracticeStages.RemoveRange(stages);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Builds the practice stage plan from the curriculum periods covered by the practice.
    /// Each stage is an academic course/semester (for example, "2 курс · 3 семестр"), so a
    /// multi-year practice is naturally split into several stages instead of workflow steps.
    /// </summary>
    private async System.Threading.Tasks.Task EnsureStagePlanAsync(Guid studentId)
    {
        var participants = await db.PracticeParticipants
            .Where(p => p.StudentId == studentId)
            .Include(p => p.Practice).ThenInclude(pr => pr!.Stages)
            .Include(p => p.StageProgress)
            .ToListAsync();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        foreach (var group in participants.GroupBy(p => p.PracticeId))
        {
            var practice = group.First().Practice!;
            var periods = BuildCurriculumPeriods(practice);

            // Drop legacy workflow stages (and their progress) that are no longer curriculum periods.
            var extraStages = practice.Stages.Where(s => s.Order > periods.Count).ToList();
            if (extraStages.Count > 0)
            {
                var extraIds = extraStages.Select(s => s.Id).ToHashSet();
                var extraProgress = await db.ParticipantStages
                    .Where(ps => extraIds.Contains(ps.StageId))
                    .ToListAsync();
                db.ParticipantStages.RemoveRange(extraProgress);
                db.PracticeStages.RemoveRange(extraStages);

                foreach (var participant in group)
                {
                    foreach (var removed in participant.StageProgress.Where(sp => extraIds.Contains(sp.StageId)).ToList())
                    {
                        participant.StageProgress.Remove(removed);
                    }

                    if (participant.CurrentStageId is { } currentId && extraIds.Contains(currentId))
                    {
                        participant.CurrentStageId = null;
                    }
                }

                foreach (var stage in extraStages)
                {
                    practice.Stages.Remove(stage);
                }
            }

            var stagesByOrder = practice.Stages
                .Where(s => s.Order <= periods.Count)
                .ToDictionary(s => s.Order);

            foreach (var period in periods)
            {
                if (!stagesByOrder.TryGetValue(period.Order, out var stage))
                {
                    stage = new PracticeStage
                    {
                        Id = Guid.NewGuid(),
                        PracticeId = practice.Id,
                        Order = period.Order
                    };
                    db.PracticeStages.Add(stage);
                    practice.Stages.Add(stage);
                    stagesByOrder[period.Order] = stage;
                }

                stage.Name = $"Этап {period.Order}";
                stage.Description = null;
                stage.Course = period.Course;
                stage.Semester = period.Semester;
                stage.PlannedStart = period.Start;
                stage.PlannedEnd = period.End;
                stage.PlannedHours = period.Hours;
            }

            foreach (var participant in group)
            {
                foreach (var stage in stagesByOrder.Values.OrderBy(s => s.Order))
                {
                    var progress = participant.StageProgress.FirstOrDefault(sp => sp.StageId == stage.Id);
                    if (progress == null)
                    {
                        progress = new ParticipantStage
                        {
                            Id = Guid.NewGuid(),
                            ParticipantId = participant.Id,
                            StageId = stage.Id,
                            Status = StageStatus.NotStarted
                        };
                        db.ParticipantStages.Add(progress);
                        participant.StageProgress.Add(progress);
                    }

                    if (participant.Status is ParticipantStatus.Completed or ParticipantStatus.Failed)
                    {
                        progress.Status = StageStatus.Completed;
                        progress.CompletedAt ??= (stage.PlannedEnd ?? practice.EndDate)
                            .ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
                    }
                    else if (practice.Status != ParticipantStatus.InProgress)
                    {
                        // A practice that the instructor has not started has no completed stages,
                        // even when its planned dates lie in the past.
                        progress.Status = StageStatus.NotStarted;
                        progress.CompletedAt = null;
                    }
                    else if (stage.PlannedEnd.HasValue && stage.PlannedEnd.Value < today)
                    {
                        progress.Status = StageStatus.Completed;
                        progress.CompletedAt ??= stage.PlannedEnd.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
                    }
                    else if (stage.PlannedStart.HasValue && stage.PlannedStart.Value <= today)
                    {
                        progress.Status = StageStatus.InProgress;
                        progress.CompletedAt = null;
                    }
                    else
                    {
                        progress.Status = StageStatus.NotStarted;
                        progress.CompletedAt = null;
                    }

                    progress.CompletedHours = progress.Status switch
                    {
                        StageStatus.Completed => stage.PlannedHours,
                        StageStatus.InProgress => stage.PlannedHours / 2,
                        _ => 0
                    };
                }

                var planned = stagesByOrder.Values.Sum(s => s.PlannedHours ?? 0);
                var stageIds = stagesByOrder.Values.Select(s => s.Id).ToHashSet();
                var completed = participant.StageProgress
                    .Where(sp => stageIds.Contains(sp.StageId))
                    .Sum(sp => sp.CompletedHours ?? 0);
                if (planned > 0)
                {
                    participant.ProgressPercent = (int)Math.Round(completed * 100d / planned);
                }

                if (participant.Status is ParticipantStatus.Assigned or ParticipantStatus.NotStarted or ParticipantStatus.InProgress)
                {
                    var current = stagesByOrder.Values
                        .OrderBy(s => s.Order)
                        .FirstOrDefault(s => participant.StageProgress.Any(sp =>
                            sp.StageId == s.Id && sp.Status == StageStatus.InProgress));
                    participant.CurrentStageId = current?.Id;
                }
            }
        }

        await db.SaveChangesAsync();
    }

    private sealed record CurriculumPeriod(int Order, int Course, int Semester, DateOnly Start, DateOnly End, int Hours);

    private static List<CurriculumPeriod> BuildCurriculumPeriods(Practice practice)
    {
        var start = practice.StartDate;
        var end = practice.EndDate;
        if (end < start)
        {
            return [];
        }

        var periods = new List<CurriculumPeriod>();
        var totalDays = end.DayNumber - start.DayNumber + 1;
        for (var index = 0; index < 3; index++)
        {
            var periodStart = start.AddDays(totalDays * index / 3);
            var periodEnd = index == 2 ? end : start.AddDays(totalDays * (index + 1) / 3 - 1);
            var days = periodEnd.DayNumber - periodStart.DayNumber + 1;
            var hours = index == 2
                ? Math.Max(0, (practice.Hours ?? 0) - periods.Sum(p => p.Hours))
                : (int)Math.Round((practice.Hours ?? 0) * (double)days / totalDays);
            periods.Add(new CurriculumPeriod(index + 1, 0, 0, periodStart, periodEnd, hours));
        }

        return periods;
    }

    private async System.Threading.Tasks.Task EnsureDocumentRequirementsAsync(Guid coverTypeId, Guid assignmentTypeId, Guid feedbackTypeId)
    {
        var practiceType = await db.PracticeTypes.FirstOrDefaultAsync(p => p.Name == "Производственная");
        if (practiceType == null)
        {
            return;
        }

        var defs = new[]
        {
            (Id: WorkspaceRequirementCoverId, TypeId: coverTypeId, Order: 1, StageOrder: 1),
            (Id: WorkspaceRequirementAssignmentId, TypeId: assignmentTypeId, Order: 2, StageOrder: 1),
            (Id: WorkspaceRequirementFeedbackId, TypeId: feedbackTypeId, Order: 3, StageOrder: 3)
        };

        foreach (var def in defs)
        {
            var requirement = await db.PracticeTypeDocumentTypes
                .FirstOrDefaultAsync(r => r.PracticeTypeId == practiceType.Id && r.DocumentTypeId == def.TypeId);
            if (requirement == null)
            {
                db.PracticeTypeDocumentTypes.Add(new PracticeTypeDocumentType
                {
                    Id = def.Id,
                    PracticeTypeId = practiceType.Id,
                    DocumentTypeId = def.TypeId,
                    IsRequired = true,
                    Order = def.Order,
                    StageOrder = def.StageOrder
                });
            }
            else
            {
                requirement.IsRequired = true;
                requirement.Order = def.Order;
                requirement.StageOrder = def.StageOrder;
            }
        }

        await db.SaveChangesAsync();
    }

    private async System.Threading.Tasks.Task EnsureAssignmentsAsync(Guid studentId)
    {
        var participants = await db.PracticeParticipants
            .Where(p => p.StudentId == studentId)
            .Include(p => p.Practice).ThenInclude(pr => pr!.PracticeType)
            .Include(p => p.Practice).ThenInclude(pr => pr!.CurriculumPractice)
                .ThenInclude(cp => cp!.ProfessionalModule).ThenInclude(m => m!.CurriculumPractices)
            .Include(p => p.Assignment)
            .ToListAsync();

        var templates = await db.AssignmentTemplates
            .Where(t => t.Version == 1)
            .ToListAsync();

        foreach (var participant in participants)
        {
            var curriculumPractice = participant.Practice!.CurriculumPractice;
            if (curriculumPractice?.ProfessionalModule == null || !IsPrimaryPractice(participant.Practice))
            {
                continue;
            }

            var moduleCode = curriculumPractice.ProfessionalModule.Code;
            var template = templates.FirstOrDefault(t => t.CurriculumPracticeId == curriculumPractice.Id);
            if (template == null)
            {
                var (title, content, requirements, templateId) = AssignmentDefinition(moduleCode);
                // Older databases keep the template attached to a legacy curriculum entry;
                // re-point it to the current one instead of inserting a duplicate id.
                template = templates.FirstOrDefault(t => t.Id == templateId)
                    ?? await db.AssignmentTemplates.FirstOrDefaultAsync(t => t.Id == templateId);
                if (template != null)
                {
                    template.PracticeTypeId = participant.Practice.PracticeTypeId ?? Guid.Empty;
                    template.CurriculumPracticeId = curriculumPractice.Id;
                    if (!templates.Contains(template))
                    {
                        templates.Add(template);
                    }

                    await db.SaveChangesAsync();
                }
                else
                {
                    template = new AssignmentTemplate
                    {
                        Id = templateId,
                        PracticeTypeId = participant.Practice.PracticeTypeId ?? Guid.Empty,
                        CurriculumPracticeId = curriculumPractice.Id,
                        Title = title,
                        InstructorContent = content,
                        Requirements = requirements,
                        Version = 1,
                        IsActive = true,
                        CreatedAt = SeedTime("2026-09-01T09:00:00+03:00")
                    };
                    db.AssignmentTemplates.Add(template);
                    templates.Add(template);
                    await db.SaveChangesAsync();
                }
            }

            if (participant.Assignment != null)
            {
                continue;
            }

            var isActive = participant.Status is ParticipantStatus.Assigned or ParticipantStatus.NotStarted or ParticipantStatus.InProgress;
            var assignmentId = moduleCode switch
            {
                "ПМ.01" => WorkspaceAssignment01Id,
                "ПМ.02" => WorkspaceAssignment02Id,
                _ => WorkspaceAssignment03Id
            };

            participant.Assignment = new ParticipantAssignment
            {
                Id = assignmentId,
                ParticipantId = participant.Id,
                TemplateId = template.Id,
                Title = template.Title,
                InstructorContent = template.InstructorContent,
                Requirements = template.Requirements,
                TemplateVersion = template.Version,
                AssignedAt = participant.Practice.StartDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
                CompletedTasks = moduleCode switch
                {
                    "ПМ.01" => "Разработан программный модуль, написаны unit-тесты, подготовлена техническая документация.",
                    "ПМ.02" => "Разработан модуль авторизации, написаны unit-тесты, подготовлена документация и выполнена интеграция с API.",
                    _ => "Проведено ревью программного продукта, сформирован перечень замечаний и рекомендаций."
                },
                AcquiredSkills = moduleCode switch
                {
                    "ПМ.01" => "Проектирование и разработка модулей, работа с Git, тестирование кода.",
                    "ПМ.02" => "Интеграция модулей, работа с ASP.NET Core и EF Core, тестирование API.",
                    _ => "Статический анализ кода, ревью, оформление отчётов по качеству."
                },
                DidacticUnits = moduleCode switch
                {
                    "ПМ.01" => "ПМ.01.01, ПМ.01.02, ПМ.01.03",
                    "ПМ.02" => "ПМ.02.01, ПМ.02.02, ПМ.02.03",
                    _ => "ПМ.03.01, ПМ.03.02"
                },
                ReportUpdatedAt = isActive ? null : SeedTime("2027-04-13T16:00:00+03:00"),
                ReportSubmittedAt = isActive ? null : SeedTime("2027-04-13T16:05:00+03:00")
            };
            db.ParticipantAssignments.Add(participant.Assignment);
        }

        await db.SaveChangesAsync();
    }

    private static (string Title, string Content, string Requirements, Guid TemplateId) AssignmentDefinition(string moduleCode) =>
        moduleCode switch
        {
            "ПМ.01" => (
                "Индивидуальное задание на производственную практику (ПМ.01)",
                "Разработать модуль информационной системы: изучить требования, спроектировать структуру, реализовать и протестировать программный модуль.",
                "Оформить отчёт с описанием архитектуры, листингами ключевых фрагментов и результатами тестирования.",
                WorkspaceTemplate01Id),
            "ПМ.02" => (
                "Индивидуальное задание на производственную практику (ПМ.02)",
                "Выполнить интеграцию программных модулей: настроить взаимодействие компонентов, проверить API и подготовить документацию.",
                "Приложить схему интеграции, результаты тестирования и описание устранённых дефектов.",
                WorkspaceTemplate02Id),
            _ => (
                "Индивидуальное задание на производственную практику (ПМ.03)",
                "Провести ревью программного продукта: проверить качество кода, выявить дефекты и подготовить рекомендации.",
                "Оформить отчёт по ревью с перечнем замечаний и предложениями по улучшению.",
                WorkspaceTemplate03Id)
        };

    private async System.Threading.Tasks.Task EnsureWorkspaceDocumentsAsync(
        Guid studentId, Guid coverTypeId, Guid assignmentTypeId, Guid feedbackTypeId)
    {
        var participants = await db.PracticeParticipants
            .Where(p => p.StudentId == studentId)
            .Include(p => p.Practice).ThenInclude(pr => pr!.PracticeType)
            .Include(p => p.Practice).ThenInclude(pr => pr!.Stages)
            .Include(p => p.Practice).ThenInclude(pr => pr!.CurriculumPractice)
            .Include(p => p.Practice).ThenInclude(pr => pr!.Module).ThenInclude(m => m!.CurriculumPractices)
            .Include(p => p.Documents).ThenInclude(d => d.DocumentType)
            .ToListAsync();

        var requirements = await db.PracticeTypeDocumentTypes
            .Include(r => r.DocumentType)
            .Where(r => r.IsRequired)
            .ToListAsync();

        foreach (var participant in participants)
        {
            var practice = participant.Practice!;
            if (!IsPrimaryPractice(practice))
            {
                // A practice that has not started yet has no document set to act on.
                if (participant.Status != ParticipantStatus.NotStarted)
                {
                    await EnsureStageDocumentSetAsync(participant, practice, requirements);
                }
                continue;
            }

            var stages = await db.PracticeStages
                .AsNoTracking()
                .Where(s => s.PracticeId == practice.Id)
                .ToDictionaryAsync(s => s.Order);
            var documents = participant.Documents.Where(d => d.DeletedAt == null).ToList();

            foreach (var document in documents)
            {
                document.IsRequired = false;
                document.PracticeStageId =
                    StageIdForDocument(document.DocumentType?.Code, stages) ?? document.PracticeStageId;
                if (document.PrintStatus == PrintStatus.NotSubmitted && document.Status == DocumentStatus.Accepted)
                {
                    document.PrintStatus = PrintStatus.Accepted;
                }
            }

            var isCurrent = participant.Status is ParticipantStatus.Assigned or ParticipantStatus.NotStarted or ParticipantStatus.InProgress;
            var isRevision = practice.ProfessionalModule.StartsWith("ПМ.03");

            (Guid TypeId, Guid Id, string Name, int StageOrder, DocumentStatus Status, PrintStatus PrintStatus, DateTimeOffset CreatedAt)[] defs;
            if (isCurrent)
            {
                defs =
                [
                    (coverTypeId, WorkspaceCurrentCoverId, "Титульный лист", 1,
                        DocumentStatus.Draft, PrintStatus.Submitted, SeedTime("2027-03-01T09:00:00+03:00")),
                    (assignmentTypeId, WorkspaceCurrentAssignmentId, "Задание на практику", 1,
                        DocumentStatus.Draft, PrintStatus.NotSubmitted, SeedTime("2027-03-01T09:00:00+03:00")),
                    (feedbackTypeId, WorkspaceCurrentFeedbackId, "Отзыв и оценка", 3,
                        DocumentStatus.Returned, PrintStatus.Returned, SeedTime("2027-03-10T09:00:00+03:00"))
                ];
            }
            else if (isRevision)
            {
                defs =
                [
                    (coverTypeId, WorkspaceRevisionCoverId, "Титульный лист (ПМ.03)", 1,
                        DocumentStatus.Accepted, PrintStatus.Accepted, SeedTime("2027-04-01T09:00:00+03:00")),
                    (assignmentTypeId, WorkspaceRevisionAssignmentId, "Задание на практику (ПМ.03)", 1,
                        DocumentStatus.Accepted, PrintStatus.Accepted, SeedTime("2027-04-01T09:00:00+03:00")),
                    (feedbackTypeId, WorkspaceRevisionFeedbackId, "Отзыв и оценка (ПМ.03)", 3,
                        DocumentStatus.Returned, PrintStatus.Returned, SeedTime("2027-04-10T09:00:00+03:00"))
                ];
            }
            else
            {
                var moduleCode = practice.ProfessionalModule.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "ПМ.01";
                defs =
                [
                    (coverTypeId, WorkspaceHistoryCoverId, $"Титульный лист ({moduleCode})", 1,
                        DocumentStatus.Accepted, PrintStatus.Accepted, practice.EndDate.AddDays(-2).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)),
                    (assignmentTypeId, WorkspaceHistoryAssignmentId, $"Задание на практику ({moduleCode})", 1,
                        DocumentStatus.Accepted, PrintStatus.Accepted, practice.StartDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)),
                    (feedbackTypeId, WorkspaceHistoryFeedbackId, $"Отзыв и оценка ({moduleCode})", 3,
                        DocumentStatus.Accepted, PrintStatus.Accepted, practice.EndDate.AddDays(-1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc))
                ];
            }

            Guid? StageForDocumentType(Guid typeId) =>
                StageIdForDocument(
                    typeId == coverTypeId ? "cover-page"
                    : typeId == assignmentTypeId ? "internship-assignment"
                    : typeId == feedbackTypeId ? "feedback-evaluation"
                    : null,
                    stages);

            string CodeForType(Guid typeId) =>
                typeId == coverTypeId ? "cover-page"
                : typeId == assignmentTypeId ? "internship-assignment"
                : "feedback-evaluation";

            foreach (var def in defs)
            {
                var existing = documents.FirstOrDefault(d => d.DocumentTypeId == def.TypeId);
                if (existing != null)
                {
                    existing.IsRequired = true;
                    existing.PracticeStageId =
                        StageForDocumentType(def.TypeId) ?? existing.PracticeStageId;
                    continue;
                }

                var document = new Document
                {
                    Id = def.Id,
                    ParticipantId = participant.Id,
                    PracticeStageId = StageForDocumentType(def.TypeId),
                    DocumentTypeId = def.TypeId,
                    Name = def.Name,
                    Status = def.Status,
                    PrintStatus = def.PrintStatus,
                    IsRequired = true,
                    DueDate = DueDateFor(CodeForType(def.TypeId), practice),
                    CreatedAt = def.CreatedAt,
                    UpdatedAt = def.CreatedAt
                };
                db.Documents.Add(document);
                participant.Documents.Add(document);
                documents.Add(document);
            }

            foreach (var document in documents)
            {
                document.DueDate ??= DueDateFor(document.DocumentType?.Code, practice);
            }

            // Documents must be persisted before their versions: Document.CurrentVersionId and
            // DocumentVersion.DocumentId form a cycle that EF cannot order in a single batch.
            await db.SaveChangesAsync();

            foreach (var def in defs)
            {
                var document = documents.FirstOrDefault(d => d.DocumentTypeId == def.TypeId);
                if (document != null)
                {
                    await EnsureSimpleVersionAsync(document);
                }
            }
        }

        await db.SaveChangesAsync();

        var currentFeedback = await db.Documents.FirstOrDefaultAsync(d => d.Id == WorkspaceCurrentFeedbackId);
        if (currentFeedback != null)
        {
            await EnsureWorkspaceCommentAsync(
                Guid.Parse("00000000-0000-0000-0000-000000000171"),
                currentFeedback.Id,
                "Не указаны даты практики и подпись руководителя организации",
                "Здравствуйте, Максим!\n\nОтзыв и оценка возвращены на доработку: не указаны даты практики и отсутствует подпись руководителя организации.\n\n1. Добавьте период прохождения практики.\n2. Укажите должность и ФИО руководителя организации.\n3. Подтвердите оценку подписью.",
                SeedTime("2027-03-10T09:15:00+03:00"),
                "Иванов Петр Петрович");
        }

        var revisionFeedback = await db.Documents.FirstOrDefaultAsync(d => d.Id == WorkspaceRevisionFeedbackId);
        if (revisionFeedback != null)
        {
            await EnsureWorkspaceCommentAsync(
                Guid.Parse("00000000-0000-0000-0000-000000000172"),
                revisionFeedback.Id,
                "Исправьте оформление отзыва",
                "Здравствуйте, Максим!\n\nОтзыв и оценка (ПМ.03) возвращены на доработку из-за оформления: отсутствует дата и подпись руководителя организации.\n\nПосле исправления загрузите новую версию документа.",
                SeedTime("2027-04-12T12:00:00+03:00"),
                "Петрова Мария Ильинична");
        }

        if (currentFeedback != null && !await db.Notifications.AnyAsync(n => n.Id == Guid.Parse("00000000-0000-0000-0000-000000000173")))
        {
            db.Notifications.Add(new Notification
            {
                Id = Guid.Parse("00000000-0000-0000-0000-000000000173"),
                StudentId = studentId,
                Title = "Документ «Отзыв и оценка» возвращён на доработку",
                Message = "Не указаны даты практики и подпись руководителя организации.",
                IsRead = false,
                Link = $"/documents/{currentFeedback.Id}",
                CreatedAt = SeedTime("2027-03-10T09:20:00+03:00")
            });
        }

        await db.SaveChangesAsync();
    }

    private async System.Threading.Tasks.Task EnsureStageDocumentSetAsync(
        PracticeParticipant participant,
        Practice practice,
        IReadOnlyList<PracticeTypeDocumentType> requirements)
    {
        var documents = participant.Documents.Where(d => d.DeletedAt == null).ToList();
        var existingTypes = documents.Select(d => d.DocumentTypeId).ToHashSet();
        var completed = participant.Status == ParticipantStatus.Completed;

        foreach (var requirement in requirements.Where(r => r.PracticeTypeId == practice.PracticeTypeId))
        {
            if (requirement.DocumentType == null || existingTypes.Contains(requirement.DocumentTypeId))
            {
                continue;
            }

            var document = new Document
            {
                Id = Guid.NewGuid(),
                ParticipantId = participant.Id,
                DocumentTypeId = requirement.DocumentTypeId,
                Name = requirement.DocumentType.Name,
                Status = completed ? DocumentStatus.Accepted : DocumentStatus.NotUploaded,
                PrintStatus = completed ? PrintStatus.Accepted : PrintStatus.NotSubmitted,
                IsRequired = true,
                DueDate = DueDateFor(requirement.DocumentType.Code, practice),
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            db.Documents.Add(document);
            participant.Documents.Add(document);
            documents.Add(document);
        }

        await db.SaveChangesAsync();

        foreach (var document in documents)
        {
            document.DueDate ??= DueDateFor(document.DocumentType?.Code, practice);
            if (completed)
            {
                await EnsureSimpleVersionAsync(document);
            }
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Document submission deadlines are part of the demo schedule. The current long ПМ.02
    /// practice uses dates around the demo "today", so the dashboard shows a realistic mix of
    /// soon, later and already overdue documents.
    /// </summary>
    private static DateOnly? DueDateFor(string? typeCode, Practice practice)
    {
        if (string.IsNullOrWhiteSpace(typeCode))
        {
            return null;
        }

        if (practice.StartDate == new DateOnly(2025, 9, 1) && practice.EndDate == new DateOnly(2027, 3, 14))
        {
            return typeCode switch
            {
                "internship-assignment" => new DateOnly(2026, 12, 10),
                "cover-page" => new DateOnly(2026, 12, 15),
                "individual-plan" => new DateOnly(2026, 12, 20),
                "diary" => new DateOnly(2027, 1, 25),
                "characteristic" => new DateOnly(2027, 2, 20),
                "feedback-evaluation" => new DateOnly(2027, 3, 14),
                "report" => new DateOnly(2027, 3, 10),
                _ => null
            };
        }

        var span = Math.Max(0, practice.EndDate.DayNumber - practice.StartDate.DayNumber);
        var offset = typeCode switch
        {
            "internship-assignment" => 5,
            "cover-page" => 7,
            "individual-plan" => 14,
            "diary" => Math.Max(7, span - 14),
            _ => Math.Max(7, span - 4)
        };

        return practice.StartDate.AddDays(Math.Min(offset, span));
    }

    private async System.Threading.Tasks.Task EnsureSimpleVersionAsync(Document document)
    {
        if (await db.DocumentVersions.AnyAsync(v => v.DocumentId == document.Id))
        {
            return;
        }

        using var stream = new MemoryStream();
        using (var word = Packaging.WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
        {
            var main = word.AddMainDocumentPart();
            main.Document = new W.Document(
                new W.Body(
                    new W.Paragraph(new W.Run(new W.Text(document.Name))),
                    new W.Paragraph(new W.Run(new W.Text("Документ сформирован в демонстрационной версии системы.")))));
        }

        var bytes = stream.ToArray();
        var (relativePath, size, sha) = fileStorage.SaveVersion(document.Id, 1, bytes, "docx");
        var version = new DocumentVersion
        {
            Id = Guid.NewGuid(),
            DocumentId = document.Id,
            VersionNumber = 1,
            FileName = $"{document.DocumentType?.Code ?? "document"}-v1.docx",
            FilePath = relativePath,
            ContentType = FileStorage.DocxContentType,
            SizeBytes = size,
            Sha256 = sha,
            Source = DocumentSource.Seed,
            CreatedAt = document.CreatedAt
        };

        db.DocumentVersions.Add(version);
        document.CurrentVersionId = version.Id;
    }

    private static Guid? StageIdForDocument(string? typeCode, IReadOnlyDictionary<int, PracticeStage> stages)
    {
        if (stages.Count == 0)
        {
            return null;
        }

        var ordered = stages
            .OrderBy(pair => pair.Key)
            .Select(pair => pair.Value)
            .ToList();

        var index = typeCode switch
        {
            "diary" => Math.Min(1, ordered.Count - 1),
            "report" or "characteristic" or "feedback-evaluation" => ordered.Count - 1,
            _ => 0
        };

        return ordered[index].Id;
    }

    private async System.Threading.Tasks.Task EnsureWorkspaceCommentAsync(
        Guid id, Guid documentId, string summary, string fullText, DateTimeOffset createdAt, string authorName)
    {
        if (await db.TeacherComments.AnyAsync(c => c.Id == id))
        {
            return;
        }

        db.TeacherComments.Add(new TeacherComment
        {
            Id = id,
            DocumentId = documentId,
            VersionNumber = null,
            AuthorName = authorName,
            AuthorRole = "Преподаватель",
            Kind = "return",
            Summary = summary,
            FullText = fullText,
            CreatedAt = createdAt
        });
    }

    private async System.Threading.Tasks.Task<Guid> EnsureDocumentTypeAsync(string code)
    {
        var existing = await db.DocumentTypes.FirstOrDefaultAsync(t => t.Code == code);
        if (existing != null)
        {
            return existing.Id;
        }

        var type = new DocumentType
        {
            Id = Guid.Parse($"00000000-0000-0000-0000-6000000000{code.Length:00}"),
            Code = code,
            Name = code switch
            {
                "report" => "Отчёт по практике",
                "diary" => "Дневник практики",
                "characteristic" => "Характеристика от организации",
                "internship-assignment" => "Задание на практику",
                "cover-page" => "Титульный лист",
                "feedback-evaluation" => "Отзыв и оценка",
                _ => "Индивидуальный план"
            }
        };
        db.DocumentTypes.Add(type);
        await db.SaveChangesAsync();
        return type.Id;
    }

    private async System.Threading.Tasks.Task EnsureTemplatesAsync(IReadOnlyDictionary<string, Guid> typeIds)
    {
        var defs = new[]
        {
            ("report", "Отчёт по практике", "report", null, 1),
            ("assignment-pm01", "Задание на практику (ПМ.01)", "internship-assignment", "ПМ.01 Разработка модулей программного обеспечения для компьютерных систем", 2),
            ("assignment-pm02", "Задание на практику (ПМ.02)", "internship-assignment", "ПМ.02 Осуществление интеграции программных модулей", 3),
            ("assignment-pm03", "Задание на практику (ПМ.03)", "internship-assignment", "ПМ.03 Ревьюирование программных продуктов", 4),
            ("diary", "Дневник практики", "diary", null, 5),
            ("characteristic", "Характеристика от организации", "characteristic", null, 6),
            ("individual-plan", "Индивидуальный план", "individual-plan", null, 7),
        };

        // The old report templates were split per professional module. Keep the rows for the
        // documents that already reference them, but hide them from the student template list:
        // one general report template replaces all three.
        var legacyReports = await db.DocumentTemplates
            .Where(t => t.Code == "report-pm01" || t.Code == "report-pm02" || t.Code == "report-pm03")
            .ToListAsync();
        foreach (var legacyReport in legacyReports)
        {
            legacyReport.IsActive = false;
        }

        foreach (var (code, name, typeCode, module, index) in defs)
        {
            if (!typeIds.TryGetValue(typeCode, out var documentTypeId))
            {
                logger.LogWarning("Document type {TypeCode} is missing; template {Code} skipped.", typeCode, code);
                continue;
            }
            if (await db.DocumentTemplates.FirstOrDefaultAsync(t => t.Code == code) is { } existing)
            {
                existing.IsActive = true;
                continue;
            }

            var docxPath = Path.Combine(fileStorage.TemplatesRoot, $"{code}.docx");
            var manifestPath = Path.Combine(fileStorage.TemplatesRoot, $"{code}.json");
            if (!File.Exists(docxPath) || !File.Exists(manifestPath))
            {
                logger.LogWarning("Template files for {Code} not found under {Root}; skipping template registration.", code, fileStorage.TemplatesRoot);
                continue;
            }

            var manifestJson = await File.ReadAllTextAsync(manifestPath);
            var manifest = System.Text.Json.JsonSerializer.Deserialize<TemplateManifest>(manifestJson, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            db.DocumentTemplates.Add(new DocumentTemplate
            {
                Id = Guid.NewGuid(),
                Code = code,
                DocumentTypeId = documentTypeId,
                ProfessionalModule = module,
                Name = name,
                FileName = $"{code}.docx",
                FilePath = $"{code}.docx",
                PlaceholdersJson = System.Text.Json.JsonSerializer.Serialize(manifest?.Placeholders ?? []),
                Version = manifest?.Version ?? 1,
                IsActive = true,
                Sha256 = manifest?.Sha256 ?? "",
                CreatedAt = DateTimeOffset.UtcNow
            });
        }
    }

    private async System.Threading.Tasks.Task EnsureTeacherCommentsAsync(Guid studentId)
    {
        var originalParticipant = await db.PracticeParticipants
            .FirstOrDefaultAsync(p => p.StudentId == studentId && p.Practice!.ProfessionalModule.StartsWith("ПМ.02"));
        if (originalParticipant != null)
        {
            var characteristic = await FindDocumentByTypeAsync(originalParticipant.Id, "characteristic");
            if (characteristic != null)
            {
                await EnsureCommentAsync(
                    Guid.Parse("00000000-0000-0000-0000-400000000001"), characteristic.Id, 1, "return",
                    "Необходимо добавить информацию о задачах", OriginalCharacteristicReturn,
                    SeedTime("2027-03-09T12:18:00+03:00"), "Иванов Петр Петрович");
            }

            var diary = await FindDocumentByTypeAsync(originalParticipant.Id, "diary");
            if (diary != null)
            {
                await EnsureCommentAsync(
                    Guid.Parse("00000000-0000-0000-0000-400000000002"), diary.Id, 1, "acceptance",
                    "Дневник принят, замечаний нет", OriginalDiaryAcceptance,
                    SeedTime("2027-03-10T16:22:00+03:00"), "Иванов Петр Петрович");
            }

            var report = await FindDocumentByTypeAsync(originalParticipant.Id, "report");
            if (report != null)
            {
                await EnsureCommentAsync(
                    Guid.Parse("00000000-0000-0000-0000-400000000003"), report.Id, 1, "clarification",
                    "После проверки обратите внимание на оформление рисунков", OriginalReportClarification,
                    SeedTime("2027-03-12T14:40:00+03:00"), "Иванов Петр Петрович");
            }
        }

        var revisionParticipant = await db.PracticeParticipants.FirstOrDefaultAsync(p => p.Id == RevisionParticipantId);
        if (revisionParticipant != null)
        {
            var diary = await FindDocumentByTypeAsync(revisionParticipant.Id, "diary");
            if (diary != null)
            {
                await EnsureCommentAsync(
                    Guid.Parse("00000000-0000-0000-0000-400000000004"), diary.Id, 2, "return",
                    "Дополните дневник записями за 11–12 апреля", RevisionDiaryReturn,
                    SeedTime("2027-04-12T11:42:00+03:00"), "Петрова Мария Ильинична");
            }

            var report = await FindDocumentByTypeAsync(revisionParticipant.Id, "report");
            if (report != null)
            {
                await EnsureCommentAsync(
                    Guid.Parse("00000000-0000-0000-0000-400000000005"), report.Id, 1, "acceptance",
                    "Отчёт принят, замечаний нет", RevisionReportAcceptance,
                    SeedTime("2027-04-14T15:06:00+03:00"), "Петрова Мария Ильинична");
            }
        }

        await db.SaveChangesAsync();
    }

    private async System.Threading.Tasks.Task EnsureCommentAsync(Guid id, Guid documentId, int versionNumber, string kind,
        string summary, string fullText, DateTimeOffset createdAt, string authorName)
    {
        if (await db.TeacherComments.AnyAsync(c => c.Id == id)
            || await db.TeacherComments.AnyAsync(c => c.DocumentId == documentId && c.VersionNumber == versionNumber && c.CreatedAt == createdAt))
        {
            return;
        }

        db.TeacherComments.Add(new TeacherComment
        {
            Id = id,
            DocumentId = documentId,
            VersionNumber = versionNumber,
            AuthorName = authorName,
            AuthorRole = "Преподаватель",
            Kind = kind,
            Summary = summary,
            FullText = fullText,
            CreatedAt = createdAt
        });
    }

    private async System.Threading.Tasks.Task SyncLegacyTeacherCommentsAsync()
    {
        var grouped = (await db.TeacherComments.ToListAsync())
            .GroupBy(c => c.DocumentId);
        foreach (var group in grouped)
        {
            var newest = group.OrderByDescending(c => c.CreatedAt).First();
            var version = await db.DocumentVersions
                .Where(v => v.DocumentId == group.Key)
                .OrderByDescending(v => v.VersionNumber)
                .FirstOrDefaultAsync();
            if (version != null && version.TeacherComment != newest.Summary)
            {
                version.TeacherComment = newest.Summary;
            }
        }

        // The accepted ПМ.03 characteristic has no separate comment row; keep its legacy summary.
        var characteristic = await db.Documents.FirstOrDefaultAsync(d => d.Id == RevisionCharacteristicDocumentId);
        if (characteristic != null)
        {
            var version = await db.DocumentVersions
                .Where(v => v.DocumentId == characteristic.Id)
                .OrderByDescending(v => v.VersionNumber)
                .FirstOrDefaultAsync();
            if (version != null && string.IsNullOrWhiteSpace(version.TeacherComment))
            {
                version.TeacherComment = "Характеристика принята";
            }
        }
    }

    private async System.Threading.Tasks.Task EnsureRevisionPracticeAsync(Student student, IReadOnlyDictionary<string, Guid> typeIds)
    {
        var practiceType = await db.PracticeTypes.FirstOrDefaultAsync(p => p.Name == "Производственная");
        if (practiceType == null)
        {
            practiceType = new PracticeType
            {
                Id = Guid.Parse("00000000-0000-0000-0000-000000000090"),
                Name = "Производственная",
                Description = "Производственная практика"
            };
            db.PracticeTypes.Add(practiceType);
            await db.SaveChangesAsync();
        }

        var collegeTeacher = await EnsureTeacherAsync("Петрова", "Мария", "Ильинична", "Преподаватель", RevisionCollegeTeacherId);
        await EnsureTeacherAsync("Сидорова", "Анна", "Викторовна", "Руководитель проектов", RevisionSupervisorTeacherId);

        var organization = await db.Organizations.FirstOrDefaultAsync(o => o.Name == "ООО «Гамма»");
        if (organization == null)
        {
            organization = new Organization
            {
                Id = RevisionOrganizationId,
                Name = "ООО «Гамма»",
                Inn = "7801234567",
                LegalAddress = "г. Санкт-Петербург, ул. Тестовая, д. 7",
                ActualAddress = "г. Санкт-Петербург, ул. Тестовая, д. 7"
            };
            db.Organizations.Add(organization);
            await db.SaveChangesAsync();
        }

        var practice = await db.Practices.FirstOrDefaultAsync(p => p.Id == RevisionPracticeId);
        if (practice == null)
        {
            practice = new Practice
            {
                Id = RevisionPracticeId,
                GroupId = student.GroupId,
                TeacherId = collegeTeacher.Id,
                PracticeTypeId = practiceType.Id,
                Name = "Производственная практика (преддипломная)",
                ProfessionalModule = "ПМ.03 Ревьюирование программных продуктов",
                Course = 3,
                Hours = 144,
                StartDate = new DateOnly(2027, 4, 1),
                EndDate = new DateOnly(2027, 4, 14),
                Status = ParticipantStatus.Completed,
                CreatedAt = SeedTime("2027-03-30T09:00:00+03:00")
            };
            db.Practices.Add(practice);
            await db.SaveChangesAsync();
        }

        var stageDefs = new[]
        {
            (Order: 1, Name: "3 курс · 6 семестр", CompletedAt: "2027-04-14T15:00:00+03:00"),
        };
        var stages = new List<PracticeStage>();
        foreach (var def in stageDefs)
        {
            var stage = await db.PracticeStages.FirstOrDefaultAsync(s => s.PracticeId == practice.Id && s.Order == def.Order);
            if (stage == null)
            {
                stage = new PracticeStage
                {
                    Id = Guid.Parse($"00000000-0000-0000-0000-00000000003{def.Order}"),
                    PracticeId = practice.Id,
                    Order = def.Order,
                    Name = def.Name,
                    Course = 3,
                    Semester = 6,
                    PlannedStart = practice.StartDate,
                    PlannedEnd = practice.EndDate,
                    PlannedHours = practice.Hours
                };
                db.PracticeStages.Add(stage);
            }
            stages.Add(stage);
        }
        await db.SaveChangesAsync();

        var participant = await db.PracticeParticipants.FirstOrDefaultAsync(p => p.Id == RevisionParticipantId);
        if (participant == null)
        {
            participant = new PracticeParticipant
            {
                Id = RevisionParticipantId,
                PracticeId = practice.Id,
                StudentId = student.Id,
                OrganizationId = organization.Id,
                ExternalSupervisorName = "Сидорова Анна Викторовна",
                ExternalSupervisorPosition = "Руководитель проектов",
                Status = ParticipantStatus.Completed,
                Result = AssessmentResult.Passed,
                ProgressPercent = 100,
                CurrentStageId = stages[^1].Id
            };
            db.PracticeParticipants.Add(participant);
            await db.SaveChangesAsync();
        }

        foreach (var (order, _, completedAt) in stageDefs)
        {
            var stage = stages.First(s => s.Order == order);
            var progress = await db.ParticipantStages.FirstOrDefaultAsync(ps => ps.ParticipantId == participant.Id && ps.StageId == stage.Id);
            if (progress == null)
            {
                db.ParticipantStages.Add(new ParticipantStage
                {
                    Id = Guid.Parse($"00000000-0000-0000-0000-00000000004{order}"),
                    ParticipantId = participant.Id,
                    StageId = stage.Id,
                    Status = StageStatus.Completed,
                    CompletedAt = SeedTime(completedAt)
                });
            }
        }

        if (!await db.Assessments.AnyAsync(a => a.ParticipantId == participant.Id))
        {
            db.Assessments.Add(new Assessment
            {
                Id = RevisionAssessmentId,
                ParticipantId = participant.Id,
                TeacherId = collegeTeacher.Id,
                Grade = "4 (хорошо)",
                Result = AssessmentResult.Passed,
                Comment = "Практика пройдена в полном объёме, задания выполнены в срок.",
                AssessedAt = SeedTime("2027-04-14T15:05:00+03:00")
            });
        }

        var taskDefs = new[]
        {
            ("Собрать тестовые данные для отчёта", new DateOnly(2027, 4, 5), Domain.Enums.TaskStatus.Accepted),
            ("Проверить генерацию DOCX по шаблону ПМ.03", new DateOnly(2027, 4, 10), Domain.Enums.TaskStatus.Accepted),
            ("Подготовить материалы к защите", new DateOnly(2027, 4, 13), Domain.Enums.TaskStatus.Submitted),
        };
        for (var i = 0; i < taskDefs.Length; i++)
        {
            var (title, deadline, status) = taskDefs[i];
            if (await db.Tasks.AnyAsync(t => t.ParticipantId == participant.Id && t.Title == title))
            {
                continue;
            }
            db.Tasks.Add(new Domain.Entities.Task
            {
                Id = Guid.Parse($"00000000-0000-0000-0000-00000000007{i + 1}"),
                ParticipantId = participant.Id,
                Title = title,
                Deadline = deadline,
                Status = status,
                IsGroup = false,
                CreatedAt = SeedTime("2027-03-30T09:00:00+03:00")
            });
        }

        var diaryDefs = new[]
        {
            ("2027-04-02", "Сбор тестовых данных и проверка доступа к проекту"),
            ("2027-04-05", "Подготовка тестовых наборов для генерации отчёта"),
            ("2027-04-08", "Проверка шаблона ПМ.03 и исправление плейсхолдеров"),
            ("2027-04-10", "Формирование итогового отчёта"),
        };
        for (var i = 0; i < diaryDefs.Length; i++)
        {
            var (date, work) = diaryDefs[i];
            var parsed = DateOnly.Parse(date);
            if (await db.DiaryEntries.AnyAsync(e => e.ParticipantId == participant.Id && e.Date == parsed))
            {
                continue;
            }
            db.DiaryEntries.Add(new DiaryEntry
            {
                Id = Guid.Parse($"00000000-0000-0000-0000-00000000008{i + 1}"),
                ParticipantId = participant.Id,
                Date = parsed,
                WorkDescription = work,
                SupervisorMark = "выполнено",
                SortOrder = i + 1
            });
        }

        const string revisionReportContent =
            "В ходе преддипломной практики по модулю ПМ.03 я выполнял ревьюирование программных продуктов: " +
            "проверял качество кода, формировал отчёты по найденным замечаниям и готовил рекомендации " +
            "по устранению дефектов. Итоговый отчёт сформирован на основе шаблона ПМ.03.";
        const string revisionCharacteristicContent =
            "Студент Иванов М. С. в период преддипломной практики в ООО «Гамма» зарекомендовал себя " +
            "внимательным и ответственным специалистом. Выполненные задачи по ревьюированию и проверке " +
            "документации приняты руководителем организации без замечаний.";

        var documentDefs = new[]
        {
            (RevisionReportDocumentId, "Отчёт по практике (ПМ.03)", "report", DocumentStatus.Accepted, revisionReportContent, "2027-04-14T15:10:00+03:00"),
            (RevisionDiaryDocumentId, "Дневник практики (ПМ.03)", "diary", DocumentStatus.Returned, (string?)null, "2027-04-12T11:40:00+03:00"),
            (RevisionCharacteristicDocumentId, "Характеристика от организации (ПМ.03)", "characteristic", DocumentStatus.Accepted, revisionCharacteristicContent, "2027-04-13T10:05:00+03:00"),
            (RevisionPlanDocumentId, "Индивидуальный план (ПМ.03)", "individual-plan", DocumentStatus.Draft, (string?)null, "2027-04-05T09:30:00+03:00"),
        };
        foreach (var (id, name, typeCode, status, content, updatedAt) in documentDefs)
        {
            var document = await db.Documents.FirstOrDefaultAsync(d => d.ParticipantId == participant.Id && d.DocumentTypeId == typeIds[typeCode]);
            if (document == null)
            {
                db.Documents.Add(new Document
                {
                    Id = id,
                    ParticipantId = participant.Id,
                    DocumentTypeId = typeIds[typeCode],
                    Name = name,
                    Status = status,
                    Content = content,
                    CreatedAt = SeedTime("2027-03-30T09:00:00+03:00"),
                    UpdatedAt = SeedTime(updatedAt)
                });
            }
            else
            {
                // Test-only practice: keep its demo values stable across repeated seed runs.
                // DeletedAt is deliberately never touched here.
                document.Name = name;
                document.Status = status;
                document.Content = content;
                document.UpdatedAt = SeedTime(updatedAt);
            }
        }
        await db.SaveChangesAsync();

        await GenerateSeedVersionAsync(await FindDocumentByTypeAsync(participant.Id, "report") ?? await db.Documents.FirstAsync(d => d.Id == RevisionReportDocumentId),
            1, Guid.Parse("00000000-0000-0000-0000-000000000121"), "report-pm03", "Отчёт принят, замечаний нет", SeedTime("2027-04-14T15:10:00+03:00"));
        await GenerateSeedVersionAsync(await db.Documents.FirstAsync(d => d.Id == RevisionDiaryDocumentId),
            1, Guid.Parse("00000000-0000-0000-0000-000000000122"), null, null, SeedTime("2027-04-10T17:00:00+03:00"));
        await GenerateSeedVersionAsync(await db.Documents.FirstAsync(d => d.Id == RevisionDiaryDocumentId),
            2, Guid.Parse("00000000-0000-0000-0000-000000000123"), null, "Дополните дневник записями за 11–12 апреля", SeedTime("2027-04-12T11:40:00+03:00"));
        await GenerateSeedVersionAsync(await db.Documents.FirstAsync(d => d.Id == RevisionCharacteristicDocumentId),
            1, Guid.Parse("00000000-0000-0000-0000-000000000124"), null, "Характеристика принята", SeedTime("2027-04-13T10:05:00+03:00"));
        await GenerateSeedVersionAsync(await db.Documents.FirstAsync(d => d.Id == RevisionPlanDocumentId),
            1, Guid.Parse("00000000-0000-0000-0000-000000000125"), null, null, SeedTime("2027-04-05T09:30:00+03:00"));
        await db.SaveChangesAsync();

        var notificationDefs = new[]
        {
            (Guid.Parse("00000000-0000-0000-0000-000000000051"),
                "Документ «Дневник практики (ПМ.03)» возвращён на доработку",
                "Дополните дневник записями за 11–12 апреля.", false,
                $"/documents/{RevisionDiaryDocumentId}", "2027-04-12T11:45:00+03:00"),
            (Guid.Parse("00000000-0000-0000-0000-000000000052"),
                "Практика ПМ.03 завершена, оценка 4",
                "Производственная практика (преддипломная) завершена. Оценка: 4 (хорошо).", true,
                (string?)null, "2027-04-14T15:15:00+03:00"),
        };
        foreach (var (id, title, message, isRead, link, createdAt) in notificationDefs)
        {
            if (await db.Notifications.AnyAsync(n => n.Id == id || (n.StudentId == student.Id && n.Title == title)))
            {
                continue;
            }
            db.Notifications.Add(new Notification
            {
                Id = id,
                StudentId = student.Id,
                Title = title,
                Message = message,
                IsRead = isRead,
                Link = link,
                CreatedAt = SeedTime(createdAt)
            });
        }
        await db.SaveChangesAsync();
    }

    private async System.Threading.Tasks.Task<Teacher> EnsureTeacherAsync(string lastName, string firstName, string middleName, string position, Guid fallbackId)
    {
        var teacher = await db.Teachers.FirstOrDefaultAsync(t => t.LastName == lastName && t.FirstName == firstName && t.MiddleName == middleName);
        if (teacher != null)
        {
            return teacher;
        }

        teacher = new Teacher
        {
            Id = fallbackId,
            LastName = lastName,
            FirstName = firstName,
            MiddleName = middleName,
            Position = position
        };
        db.Teachers.Add(teacher);
        await db.SaveChangesAsync();
        return teacher;
    }

    private async Task<Document?> FindDocumentByTypeAsync(Guid participantId, string typeCode)
    {
        return await db.Documents.FirstOrDefaultAsync(d => d.ParticipantId == participantId && d.DocumentType!.Code == typeCode);
    }

    private async System.Threading.Tasks.Task GenerateSeedVersionAsync(Document document, int versionNumber, Guid? versionId,
        string? templateCode, string? teacherComment, DateTimeOffset createdAt)
    {
        if (await db.DocumentVersions.AnyAsync(v => v.DocumentId == document.Id && v.VersionNumber == versionNumber))
        {
            if (teacherComment != null)
            {
                var existing = await db.DocumentVersions.FirstAsync(v => v.DocumentId == document.Id && v.VersionNumber == versionNumber);
                existing.TeacherComment = teacherComment;
            }
            return;
        }

        var participant = await LoadParticipantAsync(document.ParticipantId);
        var template = await ResolveTemplateAsync(document, participant, templateCode);
        if (template == null)
        {
            logger.LogWarning("No active template found for document {DocumentId}; leaving seed version without a file.", document.Id);
            return;
        }

        if (!fileStorage.TryResolveTemplatePath(template.FilePath, out var templatePath) || !File.Exists(templatePath))
        {
            logger.LogWarning("Template file missing at {Path}; leaving seed document {DocumentId} without a file.", templatePath, document.Id);
            return;
        }

        var templateBytes = await File.ReadAllBytesAsync(templatePath);
        var values = TemplateValueBuilder.Build(participant, document);
        var result = renderer.Render(templateBytes, values, new List<RepeatingBlockData>
        {
            new("diary_rows", TemplateValueBuilder.BuildDiaryRows(participant.DiaryEntries.ToList())),
            new("task_rows", TemplateValueBuilder.BuildTaskRows(participant.Tasks.ToList()))
        });

        var (relativePath, size, sha) = fileStorage.SaveVersion(document.Id, versionNumber, result.Content, "docx");
        var version = new DocumentVersion
        {
            Id = versionId ?? Guid.NewGuid(),
            DocumentId = document.Id,
            VersionNumber = versionNumber,
            FileName = $"{document.DocumentType!.Code}-{participant.Student!.StudentNumber.ToLowerInvariant()}-v{versionNumber}.docx",
            FilePath = relativePath,
            ContentType = FileStorage.DocxContentType,
            SizeBytes = size,
            Sha256 = sha,
            Source = DocumentSource.Seed,
            TeacherComment = teacherComment,
            CreatedAt = createdAt
        };

        db.DocumentVersions.Add(version);
        document.TemplateId = template.Id;
        document.CurrentVersionId = version.Id;

        if (result.Warnings.Count > 0)
        {
            logger.LogWarning("Seed generation for {DocumentId} produced warnings: {Warnings}", document.Id, string.Join("; ", result.Warnings));
        }
    }

    private async Task<PracticeParticipant> LoadParticipantAsync(Guid participantId)
    {
        return await db.PracticeParticipants
            .Include(p => p.Practice).ThenInclude(pr => pr!.Teacher)
            .Include(p => p.Practice).ThenInclude(pr => pr!.PracticeType)
            .Include(p => p.Student).ThenInclude(s => s!.Group).ThenInclude(g => g!.Specialty)
            .Include(p => p.Organization)
            .Include(p => p.Assessment)
            .Include(p => p.DiaryEntries)
            .Include(p => p.Tasks)
            .FirstAsync(p => p.Id == participantId);
    }

    private async Task<Domain.Entities.DocumentTemplate?> ResolveTemplateAsync(Document document, PracticeParticipant participant, string? templateCode)
    {
        if (templateCode != null)
        {
            return await db.DocumentTemplates.FirstOrDefaultAsync(t => t.Code == templateCode && t.IsActive);
        }

        document.DocumentType ??= await db.DocumentTypes.FirstAsync(t => t.Id == document.DocumentTypeId);
        var query = db.DocumentTemplates.Where(t => t.IsActive && t.DocumentTypeId == document.DocumentTypeId);
        if (document.DocumentType.Code == "report")
        {
            var byModule = await query.FirstOrDefaultAsync(t => t.ProfessionalModule == participant.Practice!.ProfessionalModule);
            if (byModule != null)
            {
                return byModule;
            }
        }
        return await query.FirstOrDefaultAsync();
    }

    /// <summary>
    /// Npgsql writes <c>timestamptz</c> only from UTC DateTimeOffset values. Parse the
    /// human-readable seed timestamps in MSK and normalise them before saving.
    /// </summary>
    private static DateTimeOffset SeedTime(string value) =>
        DateTimeOffset.Parse(value, System.Globalization.CultureInfo.InvariantCulture).ToUniversalTime();

    private const string OriginalCharacteristicReturn =
        "Здравствуйте, Максим!\n\n" +
        "Рассмотрел характеристику от организации ООО «Альфа». Документ возвращён на доработку: " +
        "в текущей версии не раскрыт перечень порученных задач, поэтому оценить вклад студента в проект невозможно.\n\n" +
        "Что нужно исправить:\n" +
        "1. Добавьте список задач, выполнявшихся на практике, с указанием сроков и результатов.\n" +
        "2. Отдельно отметьте интеграцию модуля авторизации и результаты тестирования API.\n" +
        "3. Укажите даты начала и окончания практики и добавьте подпись руководителя организации.\n\n" +
        "После внесения изменений загрузите новую версию документа.";

    private const string OriginalDiaryAcceptance =
        "Здравствуйте, Максим!\n\n" +
        "Дневник практики принят, замечаний нет. Записи охватывают весь период практики, " +
        "даты расположены в хронологическом порядке, описание работ конкретно и соответствует заданиям.\n\n" +
        "1. Все записи за 03–10 марта заполнены без пропусков.\n" +
        "2. Отметки руководителя проставлены и соответствуют выполненным работам.\n\n" +
        "Продолжайте вести дневник так же аккуратно.";

    private const string OriginalReportClarification =
        "Здравствуйте, Максим!\n\n" +
        "Отчёт находится на проверке. Содержание в целом соответствует плану практики, " +
        "но после проверки обратите внимание на оформление рисунков.\n\n" +
        "1. Пронумеруйте рисунки по порядку: Рисунок 1, Рисунок 2 и так далее.\n" +
        "2. Добавьте подписи под каждым рисунком и ссылки на них в основном тексте.\n\n" +
        "Статус документа не изменяется: замечания носят рекомендательный характер.";

    private const string RevisionDiaryReturn =
        "Здравствуйте, Максим!\n\n" +
        "Дневник практики (ПМ.03) возвращён на доработку. Не хватает записей за 11–12 апреля: " +
        "заключительный этап и подготовка материалов к защите не отражены.\n\n" +
        "1. Добавьте запись за 11 апреля о проверке итогового отчёта и подготовке презентации.\n" +
        "2. Добавьте запись за 12 апреля об оформлении материалов и согласовании с руководителем.\n" +
        "3. Проверьте хронологический порядок записей и проставьте отметки руководителя.\n\n" +
        "Загрузите исправленную версию до 13 апреля.";

    private const string RevisionReportAcceptance =
        "Здравствуйте, Максим!\n\n" +
        "Отчёт по практике (ПМ.03) принят, замечаний нет. Проверен DOCX-файл, сгенерированный " +
        "из шаблона report-pm03.docx: плейсхолдеры заполнены, таблицы и нумерация страниц сохранены.\n\n" +
        "1. Содержание отчёта соответствует теме и объёму преддипломной практики.\n" +
        "2. Оценка «4 (хорошо)» занесена в ведомость.\n\n" +
        "Документ доступен только для просмотра.";

    private record TemplateManifest(string? Code, string? Name, string? DocumentType, string? ProfessionalModule, int Version, List<string>? Placeholders, string? Sha256);
}
