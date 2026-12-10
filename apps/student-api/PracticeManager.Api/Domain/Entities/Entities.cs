using DocumentFormat.OpenXml.Wordprocessing;
using PracticeManager.Api.Domain.Enums;
using System.ComponentModel.DataAnnotations.Schema;

namespace PracticeManager.Api.Domain.Entities;

public class Specialty
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";

    public List<StudentGroup> Groups { get; set; } = [];
}

public class StudentGroup
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public Guid SpecialtyId { get; set; }
    public Specialty? Specialty { get; set; }
    public int AdmissionYear { get; set; }
    public int GraduationYear { get; set; }

    public List<Student> Students { get; set; } = [];
    public List<Practice> Practices { get; set; } = [];
}

public class Student
{
    public Guid Id { get; set; }
    public string LastName { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string? MiddleName { get; set; }
    public string FullNameDative { get; set; } = "";
    public string FullNameGenitive { get; set; } = "";
    public Guid GroupId { get; set; }
    public StudentGroup? Group { get; set; }
    public string StudentNumber { get; set; } = "";
    public string? Phone { get; set; }
    public string? Email { get; set; }

    public string FullName => string.Join(" ", new[] { LastName, FirstName, MiddleName }.Where(p => !string.IsNullOrWhiteSpace(p)));
    public string ShortName => $"{LastName} {FirstName.FirstOrDefault()}. {MiddleName?.FirstOrDefault()}.".Trim();

    public List<Notification> Notifications { get; set; } = [];
}

public class Teacher
{
    public Guid Id { get; set; }
    public string LastName { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string? MiddleName { get; set; }
    public string? Position { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }

    public string FullName => string.Join(" ", new[] { LastName, FirstName, MiddleName }.Where(p => !string.IsNullOrWhiteSpace(p)));
    public string ShortName => $"{LastName} {FirstName.FirstOrDefault()}. {MiddleName?.FirstOrDefault()}.".Trim();
}

public class Organization
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Inn { get; set; }
    public string? Ogrn { get; set; }
    public string? LegalAddress { get; set; }
    public string? ActualAddress { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? ContactPerson { get; set; }
}

public class PracticeType
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
}

public class Curriculum
{
    public Guid Id { get; set; }
    public Guid SpecialtyId { get; set; }
    public Specialty? Specialty { get; set; }
    public string Name { get; set; } = "";
    public int AdmissionYear { get; set; }
    public int GraduationYear { get; set; }

    public List<ProfessionalModule> Modules { get; set; } = [];
}

public class ProfessionalModule
{
    public Guid Id { get; set; }
    public Guid CurriculumId { get; set; }
    public Curriculum? Curriculum { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int Order { get; set; }

    public List<CurriculumPractice> CurriculumPractices { get; set; } = [];
    public List<Practice> PracticeInstances { get; set; } = [];
}

/// <summary>
/// The curriculum entry ("what practice is planned") as opposed to <see cref="Practice"/>,
/// which is a concrete delivery of that practice for a group and period.
/// </summary>
public class CurriculumPractice
{
    public Guid Id { get; set; }
    public Guid? ProfessionalModuleId { get; set; }
    public ProfessionalModule? ProfessionalModule { get; set; }
    public Guid? PracticeTypeId { get; set; }
    public PracticeType? PracticeType { get; set; }
    public string Name { get; set; } = "";
    public int? Course { get; set; }
    public int? Semester { get; set; }
    public int TotalHours { get; set; }
    public int Order { get; set; }

    public List<Practice> Practices { get; set; } = [];
    public List<AssignmentTemplate> AssignmentTemplates { get; set; } = [];
}

public class Practice
{
    public Guid Id { get; set; }
    public Guid? GroupId { get; set; }
    public StudentGroup? Group { get; set; }
    public Guid? TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
    public Guid? PracticeTypeId { get; set; }
    public PracticeType? PracticeType { get; set; }
    public Guid? ProfessionalModuleId { get; set; }
    public ProfessionalModule? Module { get; set; }
    public Guid? CurriculumPracticeId { get; set; }
    public CurriculumPractice? CurriculumPractice { get; set; }
    public string Name { get; set; } = "";
    public string ProfessionalModule { get; set; } = "";
    public int? Course { get; set; }
    public int? Hours { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public ParticipantStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public List<PracticeStage> Stages { get; set; } = [];
    public List<PracticeParticipant> Participants { get; set; } = [];
}

/// <summary>
/// A stage of a practice as it is defined by the curriculum: a course/semester period
/// (for example, "2 курс · 3 семестр"), not a workflow step of the internship.
/// </summary>
public class PracticeStage
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Practice? Practice { get; set; }
    public int Order { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int? Course { get; set; }
    public int? Semester { get; set; }
    public DateOnly? PlannedStart { get; set; }
    public DateOnly? PlannedEnd { get; set; }
    public int? PlannedHours { get; set; }
    public bool IsArchived { get; set; }
}

public class PracticeParticipant
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Practice? Practice { get; set; }
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public Guid? OrganizationId { get; set; }
    public Organization? Organization { get; set; }
    public string? ExternalSupervisorName { get; set; }
    public string? ExternalSupervisorPosition { get; set; }
    public string? ExternalSupervisorPhone { get; set; }
    public ParticipantStatus Status { get; set; }
    public AssessmentResult? Result { get; set; }
    public int ProgressPercent { get; set; }
    public Guid? CurrentStageId { get; set; }
    public PracticeStage? CurrentStage { get; set; }

    public List<ParticipantStage> StageProgress { get; set; } = [];
    public List<Domain.Entities.Task> Tasks { get; set; } = [];
    public List<Document> Documents { get; set; } = [];
    public List<DiaryEntry> DiaryEntries { get; set; } = [];
    public Assessment? Assessment { get; set; }
    public ParticipantAssignment? Assignment { get; set; }
}

public class ParticipantStage
{
    public Guid Id { get; set; }
    public Guid ParticipantId { get; set; }
    public PracticeParticipant? Participant { get; set; }
    public Guid StageId { get; set; }
    public PracticeStage? Stage { get; set; }
    public StageStatus Status { get; set; }
    public int? CompletedHours { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public class Task
{
    public Guid Id { get; set; }
    public Guid? ParticipantId { get; set; }
    public PracticeParticipant? Participant { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public DateOnly? Deadline { get; set; }
    public Enums.TaskStatus Status { get; set; }
    public string? TeacherComment { get; set; }
    public bool IsGroup { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// Instructor-defined assignment for an internship type. Editing a template must not change
/// assignments that were already issued: ParticipantAssignment stores a full snapshot.
/// </summary>
public class AssignmentTemplate
{
    public Guid Id { get; set; }
    public Guid PracticeTypeId { get; set; }
    public PracticeType? PracticeType { get; set; }
    public Guid? CurriculumPracticeId { get; set; }
    public CurriculumPractice? CurriculumPractice { get; set; }
    public string Title { get; set; } = "";
    public string InstructorContent { get; set; } = "";
    public string Requirements { get; set; } = "";
    public int Version { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class ParticipantAssignment
{
    public Guid Id { get; set; }
    public Guid ParticipantId { get; set; }
    public PracticeParticipant? Participant { get; set; }
    public Guid? TemplateId { get; set; }
    public AssignmentTemplate? Template { get; set; }
    public string Title { get; set; } = "";
    public string InstructorContent { get; set; } = "";
    public string Requirements { get; set; } = "";
    public int TemplateVersion { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public string? CompletedTasks { get; set; }
    public string? AcquiredSkills { get; set; }
    public string? DidacticUnits { get; set; }
    public DateTimeOffset? ReportUpdatedAt { get; set; }
    public DateTimeOffset? ReportSubmittedAt { get; set; }
}

public class DocumentType
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool GenerationEnabled { get; set; } = true;

    public List<PracticeTypeDocumentType> PracticeTypes { get; set; } = [];
}

/// <summary>
/// Required document set for a practice type. The stage order is a template hint used when
/// a student's document row is created; the actual stage is stored on <see cref="Document"/>.
/// </summary>
public class PracticeTypeDocumentType
{
    public Guid Id { get; set; }
    public Guid PracticeTypeId { get; set; }
    public PracticeType? PracticeType { get; set; }
    public Guid DocumentTypeId { get; set; }
    public DocumentType? DocumentType { get; set; }
    public bool IsRequired { get; set; }
    public int Order { get; set; }
    public int? StageOrder { get; set; }
}

public class DocumentTemplate
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public Guid DocumentTypeId { get; set; }
    public DocumentType? DocumentType { get; set; }
    public Guid? PracticeTypeId { get; set; }
    public PracticeType? PracticeType { get; set; }
    public string? ProfessionalModule { get; set; }
    public string Name { get; set; } = "";
    public string FileName { get; set; } = "";
    public string FilePath { get; set; } = "";
    public string PlaceholdersJson { get; set; } = "[]";
    public int Version { get; set; }
    public bool IsActive { get; set; }
    public string Sha256 { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

public class Document
{
    public Guid Id { get; set; }
    public Guid ParticipantId { get; set; }
    public PracticeParticipant? Participant { get; set; }
    public Guid? PracticeStageId { get; set; }
    public PracticeStage? PracticeStage { get; set; }
    public Guid? TemplateId { get; set; }
    public DocumentTemplate? Template { get; set; }
    public Guid DocumentTypeId { get; set; }
    public DocumentType? DocumentType { get; set; }
    public string Name { get; set; } = "";
    public DocumentStatus Status { get; set; }
    public PrintStatus PrintStatus { get; set; }
    public bool IsRequired { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? Content { get; set; }
    public Guid? CurrentVersionId { get; set; }
    public DocumentVersion? CurrentVersion { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }

    public List<DocumentVersion> Versions { get; set; } = [];
    public List<TeacherComment> Comments { get; set; } = [];
}

public class DocumentVersion
{
    public Guid Id { get; set; }
    public Guid DocumentId { get; set; }
    public Document? Document { get; set; }
    public int VersionNumber { get; set; }
    public string FileName { get; set; } = "";
    public string FilePath { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = "";
    public DocumentSource Source { get; set; }
    public string? TeacherComment { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class TeacherComment
{
    public Guid Id { get; set; }
    public Guid DocumentId { get; set; }
    public int? VersionNumber { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorRole { get; set; } = "Преподаватель";
    public string Kind { get; set; } = "return"; // return | acceptance | clarification
    public string Summary { get; set; } = string.Empty;
    public string FullText { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public Document Document { get; set; } = null!;
}

public class DiaryEntry
{
    public Guid Id { get; set; }
    public Guid ParticipantId { get; set; }
    public PracticeParticipant? Participant { get; set; }
    public DateOnly Date { get; set; }
    public string WorkDescription { get; set; } = "";
    public string? SupervisorMark { get; set; }
    public int SortOrder { get; set; }
}

public class Assessment
{
    public Guid Id { get; set; }
    public Guid ParticipantId { get; set; }
    public PracticeParticipant? Participant { get; set; }
    public Guid? TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
    public string? Grade { get; set; }
    public AssessmentResult Result { get; set; }
    public string? Comment { get; set; }
    public DateTimeOffset? AssessedAt { get; set; }
}

public class Notification
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public Student? Student { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public bool IsRead { get; set; }
    public string? Link { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
