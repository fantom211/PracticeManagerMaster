using System.Globalization;
using System.Text.Json;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Application.Auth;
using PracticeManager.Staff.Application.Dtos;
using PracticeManager.Staff.Application.Json;
using PracticeManager.Staff.Infrastructure.Documents;
using PracticeManager.Staff.Domain.Entities;
using PracticeManager.Staff.Domain.Enums;
using Document = PracticeManager.Staff.Domain.Entities.Document;
using DocumentType = PracticeManager.Staff.Domain.Entities.DocumentType;

namespace PracticeManager.Staff.Infrastructure.Data;

/// <summary>Creates a deterministic demo dataset once, when the users table is empty.</summary>
public sealed class DemoDataSeeder
{
    private const string DocxContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private static readonly DateTimeOffset FixedNow = new(2027, 3, 12, 7, 0, 0, TimeSpan.Zero);
    private static readonly string[] StageNames = ["Подготовительный этап", "Основной этап", "Заключительный этап", "Аттестация"];
    private static readonly string[] Months =
    [
        "января", "февраля", "марта", "апреля", "мая", "июня",
        "июля", "августа", "сентября", "октября", "ноября", "декабря"
    ];

    private readonly IAppDbContext _db;
    private readonly PasswordService _passwords;
    private readonly IFileStorage _storage;
    private readonly IDocumentRenderer _renderer;
    private readonly TemplateOptions _templates;

    public DemoDataSeeder(IAppDbContext db, PasswordService passwords, IFileStorage storage,
        IDocumentRenderer renderer, IOptions<TemplateOptions> templates)
    {
        _db = db;
        _passwords = passwords;
        _storage = storage;
        _renderer = renderer;
        _templates = templates.Value;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await _db.Users.AnyAsync(cancellationToken)) return;

        var specialty1 = new Specialty { Id = Id(1), Code = "09.02.07", Name = "Информационные системы и программирование", Qualification = "разработчик веб и мультимедийных приложений" };
        var specialty2 = new Specialty { Id = Id(2), Code = "54.01.20", Name = "Графический дизайнер", Qualification = "дизайнер" };
        _db.Specialties.AddRange(specialty1, specialty2);

        var group1 = new StudentGroup { Id = Id(11), Name = "ИС-21", SpecialtyId = Id(1), AdmissionYear = 2024, GraduationYear = 2028, EducationForm = "очная" };
        var group2 = new StudentGroup { Id = Id(12), Name = "ИС-22", SpecialtyId = Id(1), AdmissionYear = 2025, GraduationYear = 2029, EducationForm = "очная" };
        _db.StudentGroups.AddRange(group1, group2);

        _db.ProfessionalModules.AddRange(
            new ProfessionalModule { Id = Id(31), Code = "ПМ.02", Name = "Разработка и сопровождение информационных систем", SpecialtyId = Id(1) },
            new ProfessionalModule { Id = Id(32), Code = "ПМ.01", Name = "Разработка программных модулей", SpecialtyId = Id(1) });

        var type1 = new PracticeType { Id = Id(41), Code = "УП", Name = "Учебная практика" };
        var type2 = new PracticeType { Id = Id(42), Code = "ПП", Name = "Производственная практика" };
        var type3 = new PracticeType { Id = Id(43), Code = "ПД", Name = "Преддипломная практика" };
        _db.PracticeTypes.AddRange(type1, type2, type3);

        var reportType = new DocumentType { Id = Id(51), Code = "report", Name = "Отчёт по практике" };
        var diaryType = new DocumentType { Id = Id(52), Code = "diary", Name = "Дневник практики" };
        var characteristicType = new DocumentType { Id = Id(53), Code = "characteristic", Name = "Характеристика обучающегося" };
        var planType = new DocumentType { Id = Id(54), Code = "individual-plan", Name = "Индивидуальный план практики" };
        var assignmentType = new DocumentType { Id = Id(55), Code = "internship-assignment", Name = "Задание на практику" };
        _db.DocumentTypes.AddRange(reportType, diaryType, characteristicType, planType, assignmentType);

        _db.Teachers.AddRange(
            CreateTeacher(21, "Иванов", "Петр", "Петрович", "Преподаватель", "+7 (900) 100-10-10"),
            CreateTeacher(22, "Смирнова", "Анна", "Викторовна", "Преподаватель", "+7 (900) 200-20-20"),
            CreateTeacher(23, "Николаев", "Андрей", "Владимирович", "Преподаватель", null));

        var org1 = CreateOrganization(61, "ООО «Альфа»", "Общество с ограниченной ответственностью «Альфа»", "3906123456", "390601001", "1153906001234", "238580, Калининградская обл., пгт. Янтарный, ул. Советская, д. 1", "Сидоров Алексей Николаевич");
        var org2 = CreateOrganization(62, "ООО «Бета Софт»", "Общество с ограниченной ответственностью «Бета Софт»", "3906123457", null, null, "Калининград", "Орлова Ирина Викторовна");
        var org3 = CreateOrganization(63, "АО «Гамма»", "Акционерное общество «Гамма»", "3906123458", null, null, "Калининград", "Громов Олег Игоревич");
        _db.Organizations.AddRange(org1, org2, org3);

        var students = new[]
        {
            CreateStudent(71, "Иванов", "Максим", "Сергеевич", "Иванову Максиму Сергеевичу", "Иванова Максима Сергеевича", Id(11)),
            CreateStudent(72, "Петрова", "Анна", "Дмитриевна", "Петровой Анне Дмитриевне", "Петровой Анны Дмитриевны", Id(11)),
            CreateStudent(73, "Смирнов", "Илья", "Андреевич", "Смирнову Илье Андреевичу", "Смирнова Ильи Андреевича", Id(11)),
            CreateStudent(74, "Кузнецова", "Мария", "Алексеевна", "Кузнецовой Марии Алексеевне", "Кузнецовой Марии Алексеевны", Id(11)),
            CreateStudent(75, "Соколов", "Дмитрий", "Игоревич", "Соколову Дмитрию Игоревичу", "Соколова Дмитрия Игоревича", Id(11)),
            CreateStudent(76, "Волкова", "Екатерина", "Павловна", "Волковой Екатерине Павловне", "Волковой Екатерины Павловны", Id(12))
        };
        _db.Students.AddRange(students);

        var admin = CreateUser(101, "admin@example.com", "Admin123!", UserRole.admin, null, "Учебная часть");
        var teacher1 = CreateUser(102, "teacher@example.com", "Teacher123!", UserRole.teacher, Id(21), "Иванов Петр Петрович");
        var teacher2 = CreateUser(103, "smirnova@example.com", "Teacher123!", UserRole.teacher, Id(22), "Смирнова Анна Викторовна");
        _db.Users.AddRange(admin, teacher1, teacher2);

        _db.TeacherNotifications.AddRange(
            new TeacherNotification
            {
                Id = Id(99001), UserId = teacher1.Id, Title = "Документ ожидает проверки",
                Message = "Иванов Максим Сергеевич отправил дневник практики на проверку.",
                Link = "/teacher/documents/00000000-0000-0000-0000-000002000012",
                IsRead = false, CreatedAt = FixedNow
            },
            new TeacherNotification
            {
                Id = Id(99002), UserId = teacher1.Id, Title = "Новый этап практики",
                Message = "У студента Смирнова Ильи Андреевича начат основной этап.",
                Link = "/teacher/practices/00000000-0000-0000-0000-000000000081/students/00000000-0000-0000-0000-000000081003",
                IsRead = false, CreatedAt = FixedNow.AddHours(-3)
            });

        _db.CollegeSettings.Add(new CollegeSettings
        {
            Id = Id(9501), FullName = "ГБПОУ КО «Янтарный технический колледж»", ShortName = "ГБПОУ КО «ЯТК»",
            LegalAddress = "238580, Калининградская обл., пгт. Янтарный, ул. Советская, д. 1",
            ActualAddress = "238580, Калининградская обл., пгт. Янтарный, ул. Советская, д. 1",
            Phone = "+7 (4012) 00-00-00", Email = "info@example.ru", DirectorPosition = "Директор",
            DirectorPositionGenitive = "Директора", DirectorFullName = "Козлов Виктор Иванович",
            DirectorNameGenitive = "Козлова Виктора Ивановича", DirectorShortName = "В. И. Козлов",
            DirectorAuthority = "Устава", DirectorActingForm = "действующий на основании", City = "Янтарный",
            ProgramLevel = "среднее профессиональное образование",
            ProgramKind = "программа подготовки специалистов среднего звена", UpdatedAt = FixedNow
        });

        _db.Counters.AddRange(
            new Counter { Id = Id(9301), Scope = "contract", Year = 2027, Value = 12 },
            new Counter { Id = Id(9302), Scope = "direction", Year = 2027, Value = 0 });

        var stageDocuments = new[]
        {
            (Type: diaryType, StageOrder: 1),
            (Type: reportType, StageOrder: 2),
            (Type: characteristicType, StageOrder: 3),
            (Type: planType, StageOrder: 4)
        };
        var requirementIndex = 0;
        foreach (var practiceTypeId in new[] { Id(41), Id(42) })
        {
            foreach (var item in stageDocuments)
            {
                requirementIndex++;
                _db.PracticeTypeDocumentRequirements.Add(new PracticeTypeDocumentRequirement
                {
                    Id = Id(9400 + requirementIndex), PracticeTypeId = practiceTypeId,
                    DocumentTypeId = item.Type.Id, IsRequired = true,
                    Order = item.StageOrder, StageOrder = item.StageOrder
                });
            }
        }

        var plan = new CurriculumPlan
        {
            Id = Id(201), AcademicYear = "2026/2027", SpecialtyId = Id(1), AdmissionYear = 2024,
            Status = PlanStatus.active, SourceFileName = "curriculum-import.xlsx", CreatedAt = FixedNow, UpdatedAt = FixedNow,
            CreatedByUserId = admin.Id
        };
        _db.CurriculumPlans.Add(plan);
        var curriculumRows = new[]
        {
            CurriculumRow(20101, plan.Id, Id(32), Id(41), "Учебная практика ПМ.01", 5, 3, 72, new DateOnly(2026, 11, 9), new DateOnly(2026, 11, 21)),
            CurriculumRow(20102, plan.Id, Id(31), Id(42), "Производственная практика ПМ.02", 6, 3, 144, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 14)),
            CurriculumRow(20103, plan.Id, Id(31), Id(43), "Преддипломная практика ПМ.02", 8, 3, 144, null, null)
        };
        _db.CurriculumPractices.AddRange(curriculumRows);
        _db.PracticeCatalog.AddRange(
            new PracticeCatalogItem { Id = Id(20401), SpecialtyId = Id(1), ProfessionalModuleId = Id(32), PracticeTypeId = Id(41), Name = "Учебная практика ПМ.01", Semester = 5, Hours = 72 },
            new PracticeCatalogItem { Id = Id(20402), SpecialtyId = Id(1), ProfessionalModuleId = Id(31), PracticeTypeId = Id(42), Name = "Производственная практика ПМ.02", Semester = 6, Hours = 144 },
            new PracticeCatalogItem { Id = Id(20403), SpecialtyId = Id(1), ProfessionalModuleId = Id(31), PracticeTypeId = Id(43), Name = "Преддипломная практика ПМ.02", Semester = 8, Hours = 144 });

        var practice1 = new Practice
        {
            Id = Id(81), Code = "ПП02", GroupId = Id(11), TeacherId = Id(21), PracticeTypeId = Id(42),
            ProfessionalModuleId = Id(31), Name = "Производственная практика ПМ.02",
            ProfessionalModule = "ПМ.02", Course = 3, Hours = 144, StartDate = new DateOnly(2027, 3, 1), EndDate = new DateOnly(2027, 3, 14),
            Status = PracticeStatus.active, CreatedAt = FixedNow, CurriculumPracticeId = curriculumRows[1].Id, AcademicYear = "2026/2027"
        };
        var practice2 = new Practice
        {
            Id = Id(82), Code = "УП01", GroupId = Id(11), TeacherId = Id(22), PracticeTypeId = Id(41),
            ProfessionalModuleId = Id(32), Name = "Учебная практика ПМ.01",
            ProfessionalModule = "ПМ.01", Course = 3, Hours = 72, StartDate = new DateOnly(2026, 11, 9), EndDate = new DateOnly(2026, 11, 21),
            Status = PracticeStatus.completed, CreatedAt = FixedNow, CurriculumPracticeId = curriculumRows[0].Id, AcademicYear = "2026/2027"
        };
        var practice3 = new Practice
        {
            Id = Id(83), Code = "ПП02", GroupId = Id(12), TeacherId = Id(21), PracticeTypeId = Id(42),
            ProfessionalModuleId = Id(31), Name = "Производственная практика ПМ.02",
            ProfessionalModule = "ПМ.02", Course = 2, Hours = 144, StartDate = new DateOnly(2027, 4, 5), EndDate = new DateOnly(2027, 4, 18),
            Status = PracticeStatus.planned, CreatedAt = FixedNow, AcademicYear = "2026/2027"
        };
        _db.Practices.AddRange(practice1, practice2, practice3);
        _db.PracticeGroups.AddRange(
            new PracticeGroup { Id = Id(8111), PracticeId = practice1.Id, GroupId = Id(11) },
            new PracticeGroup { Id = Id(8211), PracticeId = practice2.Id, GroupId = Id(11) },
            new PracticeGroup { Id = Id(8311), PracticeId = practice3.Id, GroupId = Id(12) });

        var stages1 = Stages(8101, practice1.Id, practice1.Code, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 14), 3, 6, 144, Id(21));
        var stages2 = Stages(8201, practice2.Id, practice2.Code, new DateOnly(2026, 11, 9), new DateOnly(2026, 11, 21), 3, 5, 72, Id(22));
        var stages3 = Stages(8301, practice3.Id, practice3.Code, new DateOnly(2027, 4, 5), new DateOnly(2027, 4, 18), 2, 4, 144, Id(21));
        _db.PracticeStages.AddRange(stages1.Concat(stages2).Concat(stages3));
        _db.StageGroups.AddRange(stages1.Select((stage, index) =>
                new StageGroup { Id = Id(81100 + index), StageId = stage.Id, GroupId = Id(11) })
            .Concat(stages2.Select((stage, index) =>
                new StageGroup { Id = Id(82100 + index), StageId = stage.Id, GroupId = Id(11) }))
            .Concat(stages3.Select((stage, index) =>
                new StageGroup { Id = Id(83100 + index), StageId = stage.Id, GroupId = Id(12) })));

        var contract1 = new ContractEntity
        {
            Id = Id(91), OrganizationId = Id(61), Number = "12/2027", SignDate = new DateOnly(2027, 2, 10),
            ValidFrom = new DateOnly(2027, 1, 1), ValidTo = new DateOnly(2027, 12, 31), Status = ContractStatus.active, City = "Янтарный",
            ProgramLevel = "среднее профессиональное образование", ProgramKind = "программа подготовки специалистов среднего звена",
            ProgramCode = "09.02.07", ProgramName = "Информационные системы и программирование",
            Qualification = "разработчик веб и мультимедийных приложений", CreatedAt = FixedNow, UpdatedAt = FixedNow, CreatedByUserId = admin.Id
        };
        var contract2 = new ContractEntity
        {
            Id = Id(92), OrganizationId = Id(62), Number = "5/2027", SignDate = new DateOnly(2027, 2, 1),
            ValidFrom = new DateOnly(2027, 1, 1), ValidTo = new DateOnly(2027, 6, 30), Status = ContractStatus.active, City = "Калининград",
            ProgramLevel = contract1.ProgramLevel, ProgramKind = contract1.ProgramKind, ProgramCode = contract1.ProgramCode,
            ProgramName = contract1.ProgramName, Qualification = contract1.Qualification, CreatedAt = FixedNow, UpdatedAt = FixedNow, CreatedByUserId = admin.Id
        };
        _db.Contracts.AddRange(contract1, contract2);
        _db.ContractPremises.AddRange(
            CreatePremise(9101, contract1.Id, "Учебная аудитория", "238580, Калининградская обл., пгт. Янтарный, ул. Советская, д. 1"),
            CreatePremise(9102, contract1.Id, "Компьютерный класс", "238580, Калининградская обл., пгт. Янтарный, ул. Советская, д. 3"),
            CreatePremise(9201, contract2.Id, "Учебная аудитория", "Калининград, ул. Центральная, д. 5"));
        _db.PracticeContracts.AddRange(
            new PracticeContract { PracticeId = practice1.Id, ContractId = contract1.Id, CreatedAt = FixedNow },
            new PracticeContract { PracticeId = practice1.Id, ContractId = contract2.Id, CreatedAt = FixedNow });

        await _db.SaveChangesAsync(cancellationToken);

        var supervisorPetrov = "Петров Сергей Александрович";
        var participants = new[]
        {
            AddParticipant(81001, practice1.Id, students[0].Id, Id(61), supervisorPetrov, "Руководитель отдела разработки", "+7 (900) 000-00-00", ParticipantStatus.inProgress, 50, PlaceType.organization, stages1),
            AddParticipant(81002, practice1.Id, students[1].Id, Id(62), "Орлова Ирина Викторовна", "Ведущий разработчик", "+7 (900) 000-00-02", ParticipantStatus.completed, 100, PlaceType.organization, stages1),
            AddParticipant(81003, practice1.Id, students[2].Id, Id(61), supervisorPetrov, "Руководитель отдела разработки", "+7 (900) 000-00-00", ParticipantStatus.inProgress, 25, PlaceType.organization, stages1),
            AddParticipant(81004, practice1.Id, students[3].Id, Id(61), supervisorPetrov, "Руководитель отдела разработки", "+7 (900) 000-00-00", ParticipantStatus.assigned, 0, PlaceType.organization, stages1),
            AddParticipant(81005, practice1.Id, students[4].Id, null, null, null, null, ParticipantStatus.assigned, 0, PlaceType.college, stages1)
        };
        var completedParticipants = new PracticeParticipant[5];
        for (var index = 0; index < 5; index++)
            completedParticipants[index] = AddParticipant(81101 + index, practice2.Id, students[index].Id, index % 2 == 0 ? Id(61) : null,
                index % 2 == 0 ? supervisorPetrov : null, "Руководитель отдела разработки", "+7 (900) 000-00-00",
                ParticipantStatus.completed, 100, index % 2 == 0 ? PlaceType.organization : PlaceType.college, stages2);
        var plannedParticipant = AddParticipant(81201, practice3.Id, students[5].Id, null, null, null, null,
            ParticipantStatus.assigned, 0, PlaceType.college, stages3);

        await _db.SaveChangesAsync(cancellationToken);

        var assignmentTemplate = new AssignmentTemplate
        {
            Id = Id(8911), PracticeTypeId = Id(42), CurriculumPracticeId = curriculumRows[1].Id,
            Title = "Индивидуальное задание на производственную практику",
            InstructorContent = "Разработать модуль авторизации и подготовить отчёт по практике.",
            Requirements = "Соблюдать требования охраны труда, вести дневник и согласовать результат с руководителем от организации.",
            Version = 1, IsActive = true, CreatedAt = FixedNow
        };
        _db.AssignmentTemplates.Add(assignmentTemplate);
        _db.ParticipantAssignments.Add(new ParticipantAssignment
        {
            Id = Id(8912), ParticipantId = participants[0].Id, TemplateId = assignmentTemplate.Id,
            Title = assignmentTemplate.Title, InstructorContent = assignmentTemplate.InstructorContent,
            Requirements = assignmentTemplate.Requirements, TemplateVersion = 1, AssignedAt = FixedNow,
            CompletedTasks = "Изучены регламенты организации; настроено рабочее окружение.",
            AcquiredSkills = "Работа с системой контроля версий и код-ревью.",
            DidacticUnits = "ПМ.02.01, ПМ.02.02", ReportUpdatedAt = FixedNow
        });
        await _db.SaveChangesAsync(cancellationToken);

        await AddDocumentSet(participants[0], new[] { DocumentStatus.accepted, DocumentStatus.submitted, DocumentStatus.returned, DocumentStatus.notUploaded }, new[] { 1, 2, 2, 0 }, stages1);
        await AddDocumentSet(participants[1], new[] { DocumentStatus.accepted, DocumentStatus.accepted, DocumentStatus.accepted, DocumentStatus.accepted }, new[] { 1, 1, 1, 1 }, stages1);
        await AddDocumentSet(participants[2], new[] { DocumentStatus.submitted, DocumentStatus.draft, DocumentStatus.notUploaded, DocumentStatus.notUploaded }, new[] { 1, 1, 0, 0 }, stages1, new[] { 0, -1, 2, 5 });
        for (var index = 3; index < 5; index++)
            await AddDocumentSet(participants[index], Enumerable.Repeat(DocumentStatus.notUploaded, 4).ToArray(), new[] { 0, 0, 0, 0 }, stages1);
        foreach (var participant in completedParticipants)
            await AddDocumentSet(participant, Enumerable.Repeat(DocumentStatus.accepted, 4).ToArray(), new[] { 1, 1, 1, 1 }, stages2);
        await AddDocumentSet(plannedParticipant,
            Enumerable.Repeat(DocumentStatus.notUploaded, 4).ToArray(), new[] { 0, 0, 0, 0 }, stages3);

        var returnedDocument = _db.Documents.Local.Single(d => d.ParticipantId == participants[0].Id && d.DocumentTypeId == Id(53));
        var returnedVersion = _db.DocumentVersions.Local.Where(v => v.DocumentId == returnedDocument.Id)
            .OrderBy(v => v.VersionNumber).Last();
        _db.DocumentReviews.Add(new DocumentReview
        {
            Id = Id(87001), DocumentId = returnedDocument.Id, DocumentVersionId = returnedVersion.Id,
            ReviewerUserId = teacher1.Id, Decision = ReviewDecision.@return,
            Comment = "Не указаны даты практики", CreatedAt = new DateTimeOffset(2027, 3, 11, 12, 0, 0, TimeSpan.Zero)
        });
        _db.Notifications.Add(new Notification
        {
            Id = Id(88001), StudentId = students[0].Id, Title = "Документ возвращён на доработку",
            Message = "Характеристика обучающегося: Не указаны даты практики", IsRead = false,
            Link = $"/documents/{returnedDocument.Id:D}", CreatedAt = new DateTimeOffset(2027, 3, 11, 12, 0, 0, TimeSpan.Zero)
        });

        AddTasks(participants[0].Id);
        AddGroupTask(participants);

        _db.Assessments.Add(CreateAssessment(86001, participants[1].Id, Id(21), teacher1.Id, "5", AssessmentResult.passed,
            "Практика выполнена в полном объёме"));
        for (var index = 0; index < 5; index++)
            _db.Assessments.Add(CreateAssessment(86010 + index, completedParticipants[index].Id, Id(22), teacher2.Id, "5",
                AssessmentResult.passed, "Практика выполнена в полном объёме"));

        _db.DiaryEntries.AddRange(
            new DiaryEntry { Id = Id(96001), ParticipantId = participants[0].Id, Date = new DateOnly(2027, 3, 1), WorkDescription = "Ознакомление с правилами внутреннего распорядка", SortOrder = 1 },
            new DiaryEntry { Id = Id(96002), ParticipantId = participants[0].Id, Date = new DateOnly(2027, 3, 2), WorkDescription = "Настройка рабочего окружения", SortOrder = 2 });

        await SeedTemplatesAsync(cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        await GenerateSeedContractAsync(contract1.Id, admin.Id, cancellationToken);
    }

    private PracticeParticipant AddParticipant(int id, Guid practiceId, Guid studentId, Guid? organizationId,
        string? supervisor, string? supervisorPosition, string? supervisorPhone, ParticipantStatus status, int progress,
        PlaceType placeType, IReadOnlyList<PracticeStage> stages)
    {
        var participant = new PracticeParticipant
        {
            Id = Id(id), PracticeId = practiceId, StudentId = studentId, OrganizationId = organizationId,
            ExternalSupervisorName = supervisor, ExternalSupervisorPosition = supervisorPosition, ExternalSupervisorPhone = supervisorPhone,
            Status = status, ProgressPercent = progress, PlaceType = placeType
        };
        var completed = progress / 25;
        for (var index = 0; index < stages.Count; index++)
        {
            var stageStatus = index < completed ? StageStatus.completed : index == completed ? StageStatus.inProgress : StageStatus.notStarted;
            if (status == ParticipantStatus.completed) stageStatus = StageStatus.completed;
            var participantStage = new ParticipantStage
            {
                Id = Id(1000000 + (id - 81000) * 10 + index), ParticipantId = participant.Id, StageId = stages[index].Id, Status = stageStatus,
                CompletedHours = stageStatus switch
                {
                    StageStatus.completed => stages[index].PlannedHours,
                    StageStatus.inProgress => (stages[index].PlannedHours ?? 0) / 2,
                    _ => 0
                },
                CompletedAt = stageStatus == StageStatus.completed ? FixedNow.AddDays(-2) : null
            };
            _db.ParticipantStages.Add(participantStage);
        }
        participant.CurrentStageId = stages[Math.Min(completed, stages.Count - 1)].Id;
        _db.PracticeParticipants.Add(participant);
        return participant;
    }

    private async Task AddDocumentSet(PracticeParticipant participant, DocumentStatus[] statuses, int[] versions,
        IReadOnlyList<PracticeStage> stages, IReadOnlyList<int>? dueOffsets = null, CancellationToken cancellationToken = default)
    {
        var participantNumber = Number(participant.Id);
        var demoToday = DateOnly.FromDateTime(DateTime.UtcNow);
        var currentVersions = new Dictionary<Guid, Guid>();
        var stageOrderByType = new Dictionary<int, int> { [51] = 2, [52] = 1, [53] = 3, [54] = 4 };
        for (var index = 0; index < 4; index++)
        {
            var documentId = Id(2000000 + (participantNumber - 81000) * 10 + index + 1);
            var documentTypeId = Id(51 + index);
            var stage = stages.FirstOrDefault(s => s.Order == stageOrderByType[51 + index]);
            var document = new Document
            {
                Id = documentId, ParticipantId = participant.Id, DocumentTypeId = documentTypeId,
                PracticeStageId = stage?.Id,
                DueDate = dueOffsets is not null && index < dueOffsets.Count
                    ? demoToday.AddDays(dueOffsets[index])
                    : stage?.PlannedEnd,
                Name = index switch { 0 => "Отчёт по практике", 1 => "Дневник практики", 2 => "Характеристика обучающегося", _ => "Индивидуальный план практики" },
                Status = statuses[index], CreatedAt = FixedNow, UpdatedAt = FixedNow,
                ReviewedAt = statuses[index] is DocumentStatus.accepted or DocumentStatus.returned ? FixedNow.AddDays(-1) : null,
                ReviewedByUserId = statuses[index] is DocumentStatus.accepted or DocumentStatus.returned ? Id(102) : null
            };
            _db.Documents.Add(document);

            var versionNumber = 0;
            for (var version = 0; version < versions[index]; version++)
            {
                versionNumber++;
                var versionId = Id(3000000 + (Number(documentId) - 2000000) * 10 + version + 1);
                var relative = $"documents/{documentId:D}/v{versionNumber}.docx";
                var stored = await _storage.SaveExactAsync(PlaceholderDocument(document.Name), relative,
                    $"{document.Name}-v{versionNumber}.docx", DocxContentType, cancellationToken);
                _db.DocumentVersions.Add(new DocumentVersion
                {
                    Id = versionId, DocumentId = documentId, VersionNumber = versionNumber, FileName = stored.FileName,
                    FilePath = stored.RelativePath, ContentType = stored.ContentType, SizeBytes = stored.SizeBytes,
                    Sha256 = stored.Sha256, Source = DocumentSource.seed, CreatedAt = FixedNow
                });
                currentVersions[documentId] = versionId;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        foreach (var (documentId, versionId) in currentVersions)
            _db.Documents.Local.Single(document => document.Id == documentId).CurrentVersionId = versionId;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private void AddTasks(Guid participantId)
    {
        _db.Tasks.AddRange(
            CreateTask(85001, participantId, null, "Ознакомиться с инструкцией по охране труда", new DateOnly(2027, 3, 2), TaskStatus.accepted),
            CreateTask(85002, participantId, null, "Разработать модуль авторизации", new DateOnly(2027, 3, 10), TaskStatus.submitted),
            CreateTask(85003, participantId, null, "Подготовить отчёт по практике", new DateOnly(2027, 3, 13), TaskStatus.inProgress));
    }

    private void AddGroupTask(IReadOnlyList<PracticeParticipant> participants)
    {
        var groupId = Id(85099);
        foreach (var participant in participants)
            _db.Tasks.Add(CreateTask(85100 + Number(participant.Id) - 81000, participant.Id, groupId,
                "Заполнить дневник практики", new DateOnly(2027, 3, 12), TaskStatus.inProgress, true));
    }

    private async Task SeedTemplatesAsync(CancellationToken cancellationToken)
    {
        foreach (var (code, file, suffix) in new[] { ("contract", "contract.docx", 9201), ("direction", "direction.docx", 9202) })
        {
            var source = Path.Combine(_templates.Root, file);
            if (!File.Exists(source)) throw Errors.Unprocessable($"Не найден шаблон {source}; сначала выполните tools normalize-templates");
            var bytes = await File.ReadAllBytesAsync(source, cancellationToken);
            var stored = await _storage.SaveExactAsync(bytes, "templates/" + file, file, DocxContentType, cancellationToken);
            _db.DocumentTemplates.Add(new DocumentTemplate
            {
                Id = Id(suffix), Code = code, Name = code == "contract" ? "Договор о практической подготовке" : "Направление на практику",
                FileName = file, FilePath = stored.RelativePath, Sha256 = stored.Sha256, Version = 1, IsActive = true,
                PlaceholdersJson = JsonSerializer.Serialize(new { tokens = Array.Empty<string>(), blocks = Array.Empty<string>() }),
                CreatedAt = FixedNow
            });
        }

        // Student-facing templates (used by student-api document generation).
        // FilePath is relative to the shared templates root; a copy is also placed in storage
        // so the staff cabinet can download the same template row.
        var studentTemplates = new[]
        {
            (Code: "report-pm01", Name: "Отчёт по практике (ПМ.01)", TypeId: 51, Module: "ПМ.01", Id: 1141),
            (Code: "report-pm02", Name: "Отчёт по практике (ПМ.02)", TypeId: 51, Module: "ПМ.02", Id: 1142),
            (Code: "report-pm03", Name: "Отчёт по практике (ПМ.03)", TypeId: 51, Module: "ПМ.03", Id: 1143),
            (Code: "diary", Name: "Дневник практики", TypeId: 52, Module: (string?)null, Id: 1144),
            (Code: "characteristic", Name: "Характеристика обучающегося", TypeId: 53, Module: (string?)null, Id: 1145),
            (Code: "individual-plan", Name: "Индивидуальный план практики", TypeId: 54, Module: (string?)null, Id: 1146),
            (Code: "assignment-pm01", Name: "Задание на практику (ПМ.01)", TypeId: 55, Module: "ПМ.01", Id: 1147),
            (Code: "assignment-pm02", Name: "Задание на практику (ПМ.02)", TypeId: 55, Module: "ПМ.02", Id: 1148),
            (Code: "assignment-pm03", Name: "Задание на практику (ПМ.03)", TypeId: 55, Module: "ПМ.03", Id: 1149)
        };
        foreach (var template in studentTemplates)
        {
            var file = template.Code + ".docx";
            var source = Path.Combine(_templates.Root, file);
            if (!File.Exists(source)) continue;
            var bytes = await File.ReadAllBytesAsync(source, cancellationToken);
            var stored = await _storage.SaveExactAsync(bytes, file, file, DocxContentType, cancellationToken);
            _db.DocumentTemplates.Add(new DocumentTemplate
            {
                Id = Id(template.Id), Code = template.Code, DocumentTypeId = Id(template.TypeId),
                ProfessionalModule = template.Module, Name = template.Name, FileName = file, FilePath = file,
                PlaceholdersJson = "[]", Version = 1, IsActive = true, Sha256 = stored.Sha256, CreatedAt = FixedNow
            });
        }
    }

    private async Task GenerateSeedContractAsync(Guid contractId, Guid adminId, CancellationToken cancellationToken)
    {
        var contract = await _db.Contracts.FindAsync([contractId], cancellationToken)
                       ?? throw Errors.Unprocessable("Демонстрационный договор не найден");
        var college = await _db.CollegeSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken)
                      ?? throw Errors.Unprocessable("Настройки колледжа не найдены");
        var organization = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == contract.OrganizationId, cancellationToken)
                           ?? throw Errors.Unprocessable("Организация договора не найдена");
        var premises = await _db.ContractPremises.AsNoTracking().Where(p => p.ContractId == contractId).OrderBy(p => p.SortOrder).ToListAsync(cancellationToken);
        var practiceIds = await _db.PracticeContracts.AsNoTracking().Where(l => l.ContractId == contractId).Select(l => l.PracticeId).ToListAsync(cancellationToken);
        var practices = await _db.Practices.AsNoTracking().Where(p => practiceIds.Contains(p.Id)).ToListAsync(cancellationToken);
        var types = await _db.PracticeTypes.AsNoTracking().ToListAsync(cancellationToken);
        var groups = await _db.StudentGroups.AsNoTracking().ToListAsync(cancellationToken);
        var components = new List<Dictionary<string, string>>();
        foreach (var practice in practices)
        {
            var count = await _db.PracticeParticipants.CountAsync(p => p.PracticeId == practice.Id, cancellationToken);
            components.Add(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["component_name"] = practice.Name,
                ["component_program"] = $"{contract.ProgramCode} {contract.ProgramName}",
                ["component_practice_type"] = types.FirstOrDefault(t => t.Id == practice.PracticeTypeId)?.Name ?? string.Empty,
                ["component_course_form"] = $"{practice.Course ?? 0} курс, {groups.FirstOrDefault(g => g.Id == practice.GroupId)?.EducationForm ?? "очная"}",
                ["component_students_count"] = count.ToString(CultureInfo.InvariantCulture),
                ["component_period"] = $"{FormatDate(practice.StartDate)} – {FormatDate(practice.EndDate)}"
            });
        }
        var premiseRows = premises.Select(p => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["premises_name"] = p.Name, ["premises_address"] = p.Address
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

        var rendered = await _renderer.RenderContractAsync(new ContractRenderData(values, components, premiseRows), cancellationToken);
        var stored = await _storage.SaveExactAsync(rendered.Content, $"contracts/{contractId:D}/v1.docx",
            $"contract-{contract.Number}-v1.docx", rendered.ContentType, cancellationToken);
        _db.ContractFiles.Add(new ContractFile
        {
            Id = Id(91501), ContractId = contractId, Kind = ContractFileKind.generated, Version = 1,
            FileName = stored.FileName, FilePath = stored.RelativePath, ContentType = stored.ContentType,
            SizeBytes = stored.SizeBytes, Sha256 = stored.Sha256, UploadedByUserId = adminId, CreatedAt = FixedNow
        });
        contract.RenderedValuesJson = JsonSerializer.Serialize(rendered.Values);
        contract.UpdatedAt = FixedNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static Guid Id(int number) => new($"00000000-0000-0000-0000-{number:D12}");

    private static int Number(Guid id) => int.Parse(id.ToString("D").AsSpan(24, 12), CultureInfo.InvariantCulture);

    private static Teacher CreateTeacher(int number, string lastName, string firstName, string? middleName, string? position, string? phone)
        => new() { Id = Id(number), LastName = lastName, FirstName = firstName, MiddleName = middleName, Position = position, Phone = phone };

    private static Organization CreateOrganization(int number, string name, string fullName, string inn, string? kpp, string? ogrn, string address, string director)
        => new()
        {
            Id = Id(number), Name = name, FullName = fullName, ShortName = name, LegalForm = "Общество с ограниченной ответственностью",
            LegalFormGenitive = "Общества с ограниченной ответственностью", Inn = inn, Kpp = kpp, Ogrn = ogrn,
            Okpo = "12345678", Okved = "62.01", LegalAddress = address, PostalAddress = address, ActualAddress = address,
            Phone = "+7 (900) 000-00-00", Email = "mail@example.ru", ContactPerson = "Петров Сергей Александрович",
            ContactPersonPosition = "Руководитель отдела разработки", ContactPersonPhone = "+7 (900) 000-00-01",
            DirectorPosition = "Генеральный директор", DirectorPositionGenitive = "Генерального директора",
            DirectorFullName = director, DirectorNameGenitive = director, DirectorShortName = "А. Н. Сидоров",
            DirectorAuthority = "Устава", DirectorActingForm = "действующий на основании"
        };

    private static Student CreateStudent(int number, string lastName, string firstName, string? middleName, string dative, string genitive, Guid groupId)
        => new()
        {
            Id = Id(number), LastName = lastName, FirstName = firstName, MiddleName = middleName, FullNameDative = dative,
            FullNameGenitive = genitive, GroupId = groupId, StudentNumber = $"СТ-{number:D4}",
            Phone = "+7 (900) 300-00-00", Email = $"student{number}@example.ru"
        };

    private AppUser CreateUser(int number, string email, string password, UserRole role, Guid? teacherId, string displayName)
    {
        var user = new AppUser
        {
            Id = Id(number), Email = email, Role = role, IsActive = true, TeacherId = teacherId,
            DisplayName = displayName, CreatedAt = FixedNow
        };
        user.PasswordHash = _passwords.Hash(user, password);
        return user;
    }

    private static CurriculumPractice CurriculumRow(int number, Guid planId, Guid moduleId, Guid typeId, string name,
        int semester, int course, int hours, DateOnly? start, DateOnly? end)
        => new()
        {
            Id = Id(number), CurriculumPlanId = planId, ProfessionalModuleId = moduleId, PracticeTypeId = typeId,
            Name = name, Semester = semester, Course = course, Hours = hours, PlannedStart = start, PlannedEnd = end,
            SortOrder = number - 20100
        };

    private static List<PracticeStage> Stages(int start, Guid practiceId, string practiceCode,
        DateOnly practiceStart, DateOnly practiceEnd, int course, int semester, int hours, Guid? teacherId = null)
    {
        var dates = new[] { practiceStart, practiceStart.AddDays(2), practiceStart.AddDays(9), practiceEnd };
        var stageHours = hours / StageNames.Length;
        return StageNames.Select((_, index) =>
        {
            var code = $"{practiceCode}.{index + 1:00}";
            return new PracticeStage
            {
                Id = Id(start + index), PracticeId = practiceId, Order = index + 1, Code = code, Name = code,
                PlannedStart = dates[index], PlannedEnd = dates[index], Course = course, Semester = semester,
                PlannedHours = stageHours, TeacherId = teacherId
            };
        }).ToList();
    }

    private static ContractPremise CreatePremise(int number, Guid contractId, string name, string address)
        => new() { Id = Id(number), ContractId = contractId, Name = name, Address = address, SortOrder = number % 100 };

    private static PracticeTask CreateTask(int number, Guid participantId, Guid? groupId, string title, DateOnly deadline,
        TaskStatus status, bool isGroup = false)
        => new()
        {
            Id = Id(number), ParticipantId = participantId, PracticeId = Id(81), Title = title,
            Deadline = deadline, Status = status, IsGroup = isGroup, GroupTaskId = groupId,
            CreatedAt = FixedNow, ReviewedAt = status == TaskStatus.accepted ? FixedNow.AddDays(-1) : null,
            ReviewedByUserId = status == TaskStatus.accepted ? Id(102) : null
        };

    private static Assessment CreateAssessment(int number, Guid participantId, Guid? teacherId, Guid? assessedByUserId,
        string? grade, AssessmentResult result, string comment)
        => new()
        {
            Id = Id(number), ParticipantId = participantId, TeacherId = teacherId, Grade = grade, Result = result,
            Comment = comment, AssessedAt = new DateTimeOffset(2027, 3, 14, 9, 0, 0, TimeSpan.Zero),
            AssessedByUserId = assessedByUserId
        };

    private static byte[] PlaceholderDocument(string name)
    {
        using var stream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var part = document.AddMainDocumentPart();
            part.Document = new DocumentFormat.OpenXml.Wordprocessing.Document(new Body(
                new Paragraph(new Run(new Text("Демонстрационный документ"))),
                new Paragraph(new Run(new Text(name)))));
        }
        return stream.ToArray();
    }

    private static string FormatDate(DateOnly date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    private static string FormatLongDate(DateOnly date)
        => $"{date.Day:00} {Months[date.Month - 1]} {date.Year} г.";
}
