using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PracticeManager.Staff.Domain.Entities;

namespace PracticeManager.Staff.Infrastructure.Data.Configurations;

internal sealed class SpecialtyConfig : IEntityTypeConfiguration<Specialty>
{
    public void Configure(EntityTypeBuilder<Specialty> b)
    {
        b.ToTable("specialties");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.Code, "code");
        b.Column(x => x.Name, "name");
        b.Column(x => x.Qualification, "qualification");
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class StudentGroupConfig : IEntityTypeConfiguration<StudentGroup>
{
    public void Configure(EntityTypeBuilder<StudentGroup> b)
    {
        b.ToTable("student_groups");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.Name, "name");
        b.Column(x => x.SpecialtyId, "specialty_id");
        b.Column(x => x.AdmissionYear, "admission_year");
        b.Column(x => x.GraduationYear, "graduation_year");
        b.Column(x => x.EducationForm, "education_form");
        b.HasIndex(x => x.SpecialtyId);
    }
}

internal sealed class StudentConfig : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> b)
    {
        b.ToTable("students");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.LastName, "last_name");
        b.Column(x => x.FirstName, "first_name");
        b.Column(x => x.MiddleName, "middle_name");
        b.Column(x => x.FullNameDative, "full_name_dative");
        b.Column(x => x.FullNameGenitive, "full_name_genitive");
        b.Column(x => x.GroupId, "group_id");
        b.Column(x => x.StudentNumber, "student_number");
        b.Column(x => x.Phone, "phone");
        b.Column(x => x.Email, "email");
        b.HasIndex(x => new { x.LastName, x.FirstName });
        b.HasIndex(x => x.GroupId);
    }
}

internal sealed class TeacherConfig : IEntityTypeConfiguration<Teacher>
{
    public void Configure(EntityTypeBuilder<Teacher> b)
    {
        b.ToTable("teachers");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.LastName, "last_name");
        b.Column(x => x.FirstName, "first_name");
        b.Column(x => x.MiddleName, "middle_name");
        b.Column(x => x.Position, "position");
        b.Column(x => x.Phone, "phone");
        b.Column(x => x.Email, "email");
        b.Column(x => x.Telegram, "telegram");
        b.Column(x => x.WhatsApp, "whatsapp");
        b.Column(x => x.Vk, "vk");
    }
}

internal sealed class OrganizationConfig : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> b)
    {
        b.ToTable("organizations");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.Name, "name");
        b.Column(x => x.FullName, "full_name");
        b.Column(x => x.ShortName, "short_name");
        b.Column(x => x.LegalForm, "legal_form");
        b.Column(x => x.LegalFormGenitive, "legal_form_genitive");
        b.Column(x => x.Inn, "inn");
        b.Column(x => x.Kpp, "kpp");
        b.Column(x => x.Ogrn, "ogrn");
        b.Column(x => x.Okpo, "okpo");
        b.Column(x => x.Okved, "okved");
        b.Column(x => x.LegalAddress, "legal_address");
        b.Column(x => x.PostalAddress, "postal_address");
        b.Column(x => x.ActualAddress, "actual_address");
        b.Column(x => x.Phone, "phone");
        b.Column(x => x.Email, "email");
        b.Column(x => x.ContactPerson, "contact_person");
        b.Column(x => x.ContactPersonPosition, "contact_person_position");
        b.Column(x => x.ContactPersonPhone, "contact_person_phone");
        b.Column(x => x.DirectorPosition, "director_position");
        b.Column(x => x.DirectorPositionGenitive, "director_position_genitive");
        b.Column(x => x.DirectorFullName, "director_full_name");
        b.Column(x => x.DirectorNameGenitive, "director_name_genitive");
        b.Column(x => x.DirectorShortName, "director_short_name");
        b.Column(x => x.DirectorAuthority, "director_authority");
        b.Column(x => x.DirectorActingForm, "director_acting_form");
        b.Column(x => x.Ogrnip, "ogrnip");
        b.Column(x => x.Website, "website");
        b.Column(x => x.PracticeSupervisorFullName, "practice_supervisor_full_name");
        b.Column(x => x.PracticeSupervisorPosition, "practice_supervisor_position");
        b.Column(x => x.PracticeSupervisorPhone, "practice_supervisor_phone");
        b.Column(x => x.PracticeSupervisorEmail, "practice_supervisor_email");
        b.HasIndex(x => x.Inn);
        b.HasIndex(x => x.Name);
    }
}

internal sealed class PracticeTypeConfig : IEntityTypeConfiguration<PracticeType>
{
    public void Configure(EntityTypeBuilder<PracticeType> b)
    {
        b.ToTable("practice_types");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.Code, "code");
        b.Column(x => x.Name, "name");
        b.Column(x => x.Description, "description");
    }
}

internal sealed class PracticeConfig : IEntityTypeConfiguration<Practice>
{
    public void Configure(EntityTypeBuilder<Practice> b)
    {
        b.ToTable("practices");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.Code, "code");
        b.Column(x => x.GroupId, "group_id");
        b.Column(x => x.TeacherId, "teacher_id");
        b.Column(x => x.PracticeTypeId, "practice_type_id");
        b.Column(x => x.ProfessionalModuleId, "professional_module_id");
        b.Column(x => x.Name, "name");
        b.Column(x => x.ProfessionalModule, "professional_module");
        b.Column(x => x.Course, "course");
        b.Column(x => x.Hours, "hours");
        b.Column(x => x.StartDate, "start_date");
        b.Column(x => x.EndDate, "end_date");
        b.Property(x => x.Status).HasConversion<string>().HasColumnName("status");
        b.Column(x => x.CreatedAt, "created_at");
        b.Column(x => x.CurriculumPracticeId, "curriculum_practice_id");
        b.Column(x => x.AcademicYear, "academic_year");
        b.HasIndex(x => new { x.StartDate, x.EndDate });
        b.HasIndex(x => x.GroupId);
        b.HasIndex(x => x.TeacherId);
        b.HasIndex(x => x.ProfessionalModuleId);
        b.UseXminAsConcurrencyToken();
    }
}

internal sealed class PracticeStageConfig : IEntityTypeConfiguration<PracticeStage>
{
    public void Configure(EntityTypeBuilder<PracticeStage> b)
    {
        b.ToTable("practice_stages");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.PracticeId, "practice_id");
        b.Column(x => x.Code, "code");
        b.Column(x => x.Order, "order");
        b.Column(x => x.Name, "name");
        b.Column(x => x.Description, "description");
        b.Column(x => x.PlannedStart, "planned_start");
        b.Column(x => x.PlannedEnd, "planned_end");
        b.Column(x => x.TeacherId, "teacher_id");
        b.HasIndex(x => new { x.PracticeId, x.Order }).IsUnique();
        b.HasIndex(x => x.TeacherId);
    }
}

internal sealed class PracticeGroupConfig : IEntityTypeConfiguration<PracticeGroup>
{
    public void Configure(EntityTypeBuilder<PracticeGroup> b)
    {
        b.ToTable("practice_groups");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.PracticeId, "practice_id");
        b.Column(x => x.GroupId, "group_id");
        b.HasIndex(x => new { x.PracticeId, x.GroupId }).IsUnique();
    }
}

internal sealed class StageGroupConfig : IEntityTypeConfiguration<StageGroup>
{
    public void Configure(EntityTypeBuilder<StageGroup> b)
    {
        b.ToTable("stage_groups");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.StageId, "stage_id");
        b.Column(x => x.GroupId, "group_id");
        b.HasIndex(x => new { x.StageId, x.GroupId }).IsUnique();
    }
}

internal sealed class PracticeParticipantConfig : IEntityTypeConfiguration<PracticeParticipant>
{
    public void Configure(EntityTypeBuilder<PracticeParticipant> b)
    {
        b.ToTable("practice_participants");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.PracticeId, "practice_id");
        b.Column(x => x.StudentId, "student_id");
        b.Column(x => x.OrganizationId, "organization_id");
        b.Column(x => x.ExternalSupervisorName, "external_supervisor_name");
        b.Column(x => x.ExternalSupervisorPhone, "external_supervisor_phone");
        b.Column(x => x.ExternalSupervisorPosition, "external_supervisor_position");
        b.Property(x => x.Status).HasConversion<string>().HasColumnName("status");
        b.Column(x => x.Result, "result");
        b.Column(x => x.ProgressPercent, "progress_percent");
        b.Column(x => x.CurrentStageId, "current_stage_id");
        b.Property(x => x.PlaceType).HasConversion<string>().HasColumnName("place_type");
        b.HasIndex(x => new { x.PracticeId, x.StudentId }).IsUnique();
        b.HasIndex(x => x.StudentId);
        b.UseXminAsConcurrencyToken();
    }
}

internal sealed class ParticipantStageConfig : IEntityTypeConfiguration<ParticipantStage>
{
    public void Configure(EntityTypeBuilder<ParticipantStage> b)
    {
        b.ToTable("participant_stages");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.ParticipantId, "participant_id");
        b.Column(x => x.StageId, "stage_id");
        b.Column(x => x.AssignedGroupId, "assigned_group_id");
        b.Property(x => x.Status).HasConversion<string>().HasColumnName("status");
        b.Column(x => x.CompletedAt, "completed_at");
        b.HasIndex(x => new { x.ParticipantId, x.StageId }).IsUnique();
    }
}

internal sealed class PracticeTaskConfig : IEntityTypeConfiguration<PracticeTask>
{
    public void Configure(EntityTypeBuilder<PracticeTask> b)
    {
        b.ToTable("tasks");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.ParticipantId, "participant_id");
        b.Column(x => x.PracticeId, "practice_id");
        b.Column(x => x.Title, "title");
        b.Column(x => x.Description, "description");
        b.Column(x => x.Deadline, "deadline");
        b.Property(x => x.Status).HasConversion<string>().HasColumnName("status");
        b.Column(x => x.TeacherComment, "teacher_comment");
        b.Column(x => x.IsGroup, "is_group");
        b.Column(x => x.CreatedAt, "created_at");
        b.Column(x => x.GroupTaskId, "group_task_id");
        b.Column(x => x.ReviewedAt, "reviewed_at");
        b.Column(x => x.ReviewedByUserId, "reviewed_by_user_id");
        b.HasIndex(x => x.ParticipantId);
        b.HasIndex(x => new { x.Status, x.Deadline });
    }
}

internal sealed class DocumentTypeConfig : IEntityTypeConfiguration<DocumentType>
{
    public void Configure(EntityTypeBuilder<DocumentType> b)
    {
        b.ToTable("document_types");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.Code, "code");
        b.Column(x => x.Name, "name");
        b.Column(x => x.Description, "description");
        b.HasIndex(x => x.Code).IsUnique();
    }
}

internal sealed class DocumentTemplateConfig : IEntityTypeConfiguration<DocumentTemplate>
{
    public void Configure(EntityTypeBuilder<DocumentTemplate> b)
    {
        b.ToTable("document_templates");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.Code, "code");
        b.Column(x => x.DocumentTypeId, "document_type_id");
        b.Column(x => x.PracticeTypeId, "practice_type_id");
        b.Column(x => x.ProfessionalModule, "professional_module");
        b.Column(x => x.Name, "name");
        b.Column(x => x.FileName, "file_name");
        b.Column(x => x.FilePath, "file_path");
        b.Jsonb(x => x.PlaceholdersJson, "placeholders_json");
        b.Column(x => x.Version, "version");
        b.Column(x => x.IsActive, "is_active");
        b.Column(x => x.Sha256, "sha256");
        b.Column(x => x.CreatedAt, "created_at");
        b.HasIndex(x => new { x.Code, x.Version }).IsUnique();
    }
}

internal sealed class DocumentConfig : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> b)
    {
        b.ToTable("documents");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.ParticipantId, "participant_id");
        b.Column(x => x.TemplateId, "template_id");
        b.Column(x => x.DocumentTypeId, "document_type_id");
        b.Column(x => x.Name, "name");
        b.Property(x => x.Status).HasConversion<string>().HasColumnName("status");
        b.Column(x => x.Content, "content");
        b.Column(x => x.CurrentVersionId, "current_version_id");
        b.Column(x => x.CreatedAt, "created_at");
        b.Column(x => x.UpdatedAt, "updated_at");
        b.Column(x => x.ReviewedAt, "reviewed_at");
        b.Column(x => x.ReviewedByUserId, "reviewed_by_user_id");
        b.HasIndex(x => x.ParticipantId);
        b.HasIndex(x => x.Status);
        b.UseXminAsConcurrencyToken();
    }
}

internal sealed class DocumentVersionConfig : IEntityTypeConfiguration<DocumentVersion>
{
    public void Configure(EntityTypeBuilder<DocumentVersion> b)
    {
        b.ToTable("document_versions");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.DocumentId, "document_id");
        b.Column(x => x.VersionNumber, "version_number");
        b.Column(x => x.FileName, "file_name");
        b.Column(x => x.FilePath, "file_path");
        b.Column(x => x.ContentType, "content_type");
        b.Column(x => x.SizeBytes, "size_bytes");
        b.Column(x => x.Sha256, "sha256");
        b.Property(x => x.Source).HasConversion<string>().HasColumnName("source");
        b.Column(x => x.TeacherComment, "teacher_comment");
        b.Column(x => x.CreatedAt, "created_at");
        b.Column(x => x.ReviewedByUserId, "reviewed_by_user_id");
        b.HasIndex(x => new { x.DocumentId, x.VersionNumber }).IsUnique();
    }
}

internal sealed class DiaryEntryConfig : IEntityTypeConfiguration<DiaryEntry>
{
    public void Configure(EntityTypeBuilder<DiaryEntry> b)
    {
        b.ToTable("diary_entries");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.ParticipantId, "participant_id");
        b.Column(x => x.Date, "date");
        b.Column(x => x.WorkDescription, "work_description");
        b.Column(x => x.SupervisorMark, "supervisor_mark");
        b.Column(x => x.SortOrder, "sort_order");
        b.HasIndex(x => x.ParticipantId);
    }
}

internal sealed class AssessmentConfig : IEntityTypeConfiguration<Assessment>
{
    public void Configure(EntityTypeBuilder<Assessment> b)
    {
        b.ToTable("assessments");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.ParticipantId, "participant_id");
        b.Column(x => x.TeacherId, "teacher_id");
        b.Column(x => x.Grade, "grade");
        b.Property(x => x.Result).HasConversion<string>().HasColumnName("result");
        b.Column(x => x.Comment, "comment");
        b.Column(x => x.AssessedAt, "assessed_at");
        b.Column(x => x.AssessedByUserId, "assessed_by_user_id");
        b.HasIndex(x => x.ParticipantId).IsUnique();
    }
}

internal sealed class NotificationConfig : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> b)
    {
        b.ToTable("notifications");
        b.HasKey(x => x.Id);
        b.Column(x => x.Id, "id");
        b.Column(x => x.StudentId, "student_id");
        b.Column(x => x.Title, "title");
        b.Column(x => x.Message, "message");
        b.Column(x => x.IsRead, "is_read");
        b.Column(x => x.Link, "link");
        b.Column(x => x.CreatedAt, "created_at");
        b.HasIndex(x => x.StudentId);
    }
}
