using System.ComponentModel.DataAnnotations.Schema;
using PracticeManager.Staff.Domain.Enums;

namespace PracticeManager.Staff.Domain.Entities;

/// <summary>Shared catalog tables; also consumed by the student service.</summary>
public class Specialty
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Qualification { get; set; }
}

public class StudentGroup
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid SpecialtyId { get; set; }
    public int AdmissionYear { get; set; }
    public int GraduationYear { get; set; }
    public string? EducationForm { get; set; }
}

public class Student
{
    public Guid Id { get; set; }
    public string LastName { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string? MiddleName { get; set; }
    public string? FullNameDative { get; set; }
    public string? FullNameGenitive { get; set; }
    public Guid GroupId { get; set; }
    public string? StudentNumber { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }

    [NotMapped]
    public string FullName => string.Join(" ", new[] { LastName, FirstName, MiddleName }
        .Where(part => !string.IsNullOrWhiteSpace(part)));
}

public class Teacher
{
    public Guid Id { get; set; }
    public string LastName { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string? MiddleName { get; set; }
    public string? Position { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Telegram { get; set; }
    public string? WhatsApp { get; set; }
    public string? Vk { get; set; }

    [NotMapped]
    public string FullName => string.Join(" ", new[] { LastName, FirstName, MiddleName }
        .Where(part => !string.IsNullOrWhiteSpace(part)));
}

public class Organization
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Inn { get; set; }
    public string? Ogrn { get; set; }
    public string? LegalAddress { get; set; }
    public string? ActualAddress { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? ContactPerson { get; set; }
    public string? FullName { get; set; }
    public string? ShortName { get; set; }
    public string? LegalForm { get; set; }
    public string? LegalFormGenitive { get; set; }
    public string? DirectorPosition { get; set; }
    public string? DirectorPositionGenitive { get; set; }
    public string? DirectorFullName { get; set; }
    public string? DirectorNameGenitive { get; set; }
    public string? DirectorShortName { get; set; }
    public string? DirectorAuthority { get; set; }
    public string? DirectorActingForm { get; set; }
    public string? Kpp { get; set; }
    public string? Okpo { get; set; }
    public string? Okved { get; set; }
    public string? PostalAddress { get; set; }
    public string? ContactPersonPosition { get; set; }
    public string? ContactPersonPhone { get; set; }
    public string? Ogrnip { get; set; }
    public string? Website { get; set; }
    public string? PracticeSupervisorFullName { get; set; }
    public string? PracticeSupervisorPosition { get; set; }
    public string? PracticeSupervisorPhone { get; set; }
    public string? PracticeSupervisorEmail { get; set; }
}

public class PracticeType
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class Practice
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public Guid? GroupId { get; set; }
    public Guid? TeacherId { get; set; }
    public Guid? PracticeTypeId { get; set; }
    public Guid? ProfessionalModuleId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ProfessionalModule { get; set; }
    public int? Course { get; set; }
    public int? Hours { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public PracticeStatus Status { get; set; } = PracticeStatus.draft;
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? CurriculumPracticeId { get; set; }
    public string? AcademicYear { get; set; }
}

public class PracticeGroup
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid GroupId { get; set; }
}

public class PracticeStage
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public string Code { get; set; } = string.Empty;
    public int Order { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateOnly? PlannedStart { get; set; }
    public DateOnly? PlannedEnd { get; set; }
    public int? Course { get; set; }
    public int? Semester { get; set; }
    public int? PlannedHours { get; set; }
    public Guid? TeacherId { get; set; }
    public bool IsArchived { get; set; }
}

public class StageGroup
{
    public Guid Id { get; set; }
    public Guid StageId { get; set; }
    public Guid GroupId { get; set; }
}

public class PracticeParticipant
{
    public Guid Id { get; set; }
    public Guid PracticeId { get; set; }
    public Guid StudentId { get; set; }
    public Guid? OrganizationId { get; set; }
    public string? ExternalSupervisorName { get; set; }
    public string? ExternalSupervisorPhone { get; set; }
    public string? ExternalSupervisorPosition { get; set; }
    public ParticipantStatus Status { get; set; } = ParticipantStatus.assigned;
    public string? Result { get; set; }
    public int ProgressPercent { get; set; }
    public Guid? CurrentStageId { get; set; }
    public PlaceType? PlaceType { get; set; }
}

public class ParticipantStage
{
    public Guid Id { get; set; }
    public Guid ParticipantId { get; set; }
    public Guid StageId { get; set; }
    public Guid? AssignedGroupId { get; set; }
    public StageStatus Status { get; set; } = StageStatus.notStarted;
    public DateTimeOffset? CompletedAt { get; set; }
    public int? CompletedHours { get; set; }
}

/// <summary>Mapped to the shared "tasks" table; named to avoid a clash with System.Threading.Tasks.Task.</summary>
public class PracticeTask
{
    public Guid Id { get; set; }
    public Guid? ParticipantId { get; set; }
    public Guid? PracticeId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateOnly? Deadline { get; set; }
    public TaskStatus Status { get; set; } = TaskStatus.assigned;
    public string? TeacherComment { get; set; }
    public bool IsGroup { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? GroupTaskId { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public Guid? ReviewedByUserId { get; set; }
}

public class DocumentType
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class DocumentTemplate
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public Guid? DocumentTypeId { get; set; }
    public Guid? PracticeTypeId { get; set; }
    public string? ProfessionalModule { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? FileName { get; set; }
    public string? FilePath { get; set; }
    public string? PlaceholdersJson { get; set; }
    public int Version { get; set; }
    public bool IsActive { get; set; }
    public string? Sha256 { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class Document
{
    public Guid Id { get; set; }
    public Guid ParticipantId { get; set; }
    public Guid? TemplateId { get; set; }
    public Guid DocumentTypeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DocumentStatus Status { get; set; } = DocumentStatus.notUploaded;
    public string? Content { get; set; }
    public Guid? CurrentVersionId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public Guid? PracticeStageId { get; set; }
    public string PrintStatus { get; set; } = "notSubmitted";
    public bool IsRequired { get; set; } = true;
    public DateOnly? DueDate { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

public class DocumentVersion
{
    public Guid Id { get; set; }
    public Guid DocumentId { get; set; }
    public int VersionNumber { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public int SizeBytes { get; set; }
    public string? Sha256 { get; set; }
    public DocumentSource Source { get; set; } = DocumentSource.uploaded;
    public string? TeacherComment { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? ReviewedByUserId { get; set; }
}

public class DiaryEntry
{
    public Guid Id { get; set; }
    public Guid ParticipantId { get; set; }
    public DateOnly Date { get; set; }
    public string WorkDescription { get; set; } = string.Empty;
    public string? SupervisorMark { get; set; }
    public int SortOrder { get; set; }
}

public class Assessment
{
    public Guid Id { get; set; }
    public Guid ParticipantId { get; set; }
    public Guid? TeacherId { get; set; }
    public string? Grade { get; set; }
    public AssessmentResult Result { get; set; }
    public string? Comment { get; set; }
    public DateTimeOffset? AssessedAt { get; set; }
    public Guid? AssessedByUserId { get; set; }
}

public class Notification
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public string? Link { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}