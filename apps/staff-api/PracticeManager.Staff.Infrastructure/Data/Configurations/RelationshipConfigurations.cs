using Microsoft.EntityFrameworkCore;
using PracticeManager.Staff.Domain.Entities;

namespace PracticeManager.Staff.Infrastructure.Data.Configurations;

/// <summary>Explicit FK definitions; domain entities deliberately have no navigation properties.</summary>
internal static class RelationshipConfigurations
{
    public static void Configure(ModelBuilder m)
    {
        m.Entity<StudentGroup>().HasOne<Specialty>().WithMany().HasForeignKey(x => x.SpecialtyId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Student>().HasOne<StudentGroup>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Restrict);

        m.Entity<Practice>().HasOne<StudentGroup>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Practice>().HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<Practice>().HasOne<PracticeType>().WithMany().HasForeignKey(x => x.PracticeTypeId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<Practice>().HasOne<ProfessionalModule>().WithMany().HasForeignKey(x => x.ProfessionalModuleId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<Practice>().HasOne<CurriculumPractice>().WithMany().HasForeignKey(x => x.CurriculumPracticeId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<PracticeGroup>().HasOne<Practice>().WithMany().HasForeignKey(x => x.PracticeId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<PracticeGroup>().HasOne<StudentGroup>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<PracticeGroup>().HasIndex(x => new { x.PracticeId, x.GroupId }).IsUnique();
        m.Entity<StageGroup>().HasOne<PracticeStage>().WithMany().HasForeignKey(x => x.StageId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<StageGroup>().HasOne<StudentGroup>().WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<StageGroup>().HasIndex(x => new { x.StageId, x.GroupId }).IsUnique();
        m.Entity<ParticipantStage>().HasOne<StudentGroup>().WithMany().HasForeignKey(x => x.AssignedGroupId).OnDelete(DeleteBehavior.SetNull);

        m.Entity<PracticeStage>().HasOne<Practice>().WithMany().HasForeignKey(x => x.PracticeId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<PracticeStage>().HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<PracticeParticipant>().HasOne<Practice>().WithMany().HasForeignKey(x => x.PracticeId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<PracticeParticipant>().HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<PracticeParticipant>().HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<PracticeParticipant>().HasOne<PracticeStage>().WithMany().HasForeignKey(x => x.CurrentStageId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<ParticipantStage>().HasOne<PracticeParticipant>().WithMany().HasForeignKey(x => x.ParticipantId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<ParticipantStage>().HasOne<PracticeStage>().WithMany().HasForeignKey(x => x.StageId).OnDelete(DeleteBehavior.Cascade);

        m.Entity<PracticeTask>().HasOne<PracticeParticipant>().WithMany().HasForeignKey(x => x.ParticipantId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<PracticeTask>().HasOne<Practice>().WithMany().HasForeignKey(x => x.PracticeId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<PracticeTask>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReviewedByUserId).OnDelete(DeleteBehavior.SetNull);

        m.Entity<DocumentTemplate>().HasOne<DocumentType>().WithMany().HasForeignKey(x => x.DocumentTypeId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<DocumentTemplate>().HasOne<PracticeType>().WithMany().HasForeignKey(x => x.PracticeTypeId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<Document>().HasOne<PracticeParticipant>().WithMany().HasForeignKey(x => x.ParticipantId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<Document>().HasOne<DocumentTemplate>().WithMany().HasForeignKey(x => x.TemplateId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<Document>().HasOne<DocumentType>().WithMany().HasForeignKey(x => x.DocumentTypeId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Document>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReviewedByUserId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<DocumentVersion>().HasOne<Document>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<DocumentVersion>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReviewedByUserId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<Document>().HasOne<DocumentVersion>().WithMany().HasForeignKey(x => x.CurrentVersionId).OnDelete(DeleteBehavior.SetNull);

        m.Entity<DiaryEntry>().HasOne<PracticeParticipant>().WithMany().HasForeignKey(x => x.ParticipantId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<Assessment>().HasOne<PracticeParticipant>().WithMany().HasForeignKey(x => x.ParticipantId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<Assessment>().HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<Assessment>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.AssessedByUserId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<Notification>().HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);

        m.Entity<AppUser>().HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<ProfessionalModule>().HasOne<Specialty>().WithMany().HasForeignKey(x => x.SpecialtyId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<PracticeCatalogItem>().HasOne<Specialty>().WithMany().HasForeignKey(x => x.SpecialtyId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<PracticeCatalogItem>().HasOne<ProfessionalModule>().WithMany().HasForeignKey(x => x.ProfessionalModuleId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<PracticeCatalogItem>().HasOne<PracticeType>().WithMany().HasForeignKey(x => x.PracticeTypeId).OnDelete(DeleteBehavior.SetNull);

        m.Entity<CurriculumPlan>().HasOne<Specialty>().WithMany().HasForeignKey(x => x.SpecialtyId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<CurriculumPlan>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<CurriculumPractice>().HasOne<CurriculumPlan>().WithMany().HasForeignKey(x => x.CurriculumPlanId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<CurriculumPractice>().HasOne<ProfessionalModule>().WithMany().HasForeignKey(x => x.ProfessionalModuleId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<CurriculumPractice>().HasOne<PracticeType>().WithMany().HasForeignKey(x => x.PracticeTypeId).OnDelete(DeleteBehavior.SetNull);

        m.Entity<ContractEntity>().HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<ContractEntity>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<ContractPremise>().HasOne<ContractEntity>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<ContractFile>().HasOne<ContractEntity>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<ContractFile>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.UploadedByUserId).OnDelete(DeleteBehavior.SetNull);
        m.Entity<PracticeContract>().HasOne<Practice>().WithMany().HasForeignKey(x => x.PracticeId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<PracticeContract>().HasOne<ContractEntity>().WithMany().HasForeignKey(x => x.ContractId).OnDelete(DeleteBehavior.Cascade);

        m.Entity<DocumentReview>().HasOne<Document>().WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<DocumentReview>().HasOne<DocumentVersion>().WithMany().HasForeignKey(x => x.DocumentVersionId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<DocumentReview>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReviewerUserId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<PracticeTypeDocumentRequirement>().HasOne<PracticeType>().WithMany().HasForeignKey(x => x.PracticeTypeId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<PracticeTypeDocumentRequirement>().HasOne<DocumentType>().WithMany().HasForeignKey(x => x.DocumentTypeId).OnDelete(DeleteBehavior.Cascade);
        m.Entity<AuditLog>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
    }
}
