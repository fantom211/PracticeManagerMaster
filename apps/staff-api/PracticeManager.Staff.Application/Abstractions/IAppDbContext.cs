using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using PracticeManager.Staff.Domain.Entities;

namespace PracticeManager.Staff.Application.Abstractions;

/// <summary>Database abstraction used by application services; implemented by AppDbContext.</summary>
public interface IAppDbContext
{
    DbSet<Specialty> Specialties { get; }
    DbSet<StudentGroup> StudentGroups { get; }
    DbSet<Student> Students { get; }
    DbSet<Teacher> Teachers { get; }
    DbSet<Organization> Organizations { get; }
    DbSet<PracticeType> PracticeTypes { get; }
    DbSet<Practice> Practices { get; }
    DbSet<PracticeGroup> PracticeGroups { get; }
    DbSet<PracticeStage> PracticeStages { get; }
    DbSet<StageGroup> StageGroups { get; }
    DbSet<PracticeParticipant> PracticeParticipants { get; }
    DbSet<ParticipantStage> ParticipantStages { get; }
    DbSet<PracticeTask> Tasks { get; }
    DbSet<DocumentType> DocumentTypes { get; }
    DbSet<DocumentTemplate> DocumentTemplates { get; }
    DbSet<Document> Documents { get; }
    DbSet<DocumentVersion> DocumentVersions { get; }
    DbSet<DiaryEntry> DiaryEntries { get; }
    DbSet<Assessment> Assessments { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<AppUser> Users { get; }
    DbSet<ProfessionalModule> ProfessionalModules { get; }
    DbSet<PracticeCatalogItem> PracticeCatalog { get; }
    DbSet<CurriculumPlan> CurriculumPlans { get; }
    DbSet<CurriculumPractice> CurriculumPractices { get; }
    DbSet<ContractEntity> Contracts { get; }
    DbSet<ContractPremise> ContractPremises { get; }
    DbSet<ContractFile> ContractFiles { get; }
    DbSet<ContractParticipant> ContractParticipants { get; }
    DbSet<PracticeContract> PracticeContracts { get; }
    DbSet<CollegeSettings> CollegeSettings { get; }
    DbSet<Counter> Counters { get; }
    DbSet<DocumentReview> DocumentReviews { get; }
    DbSet<PracticeTypeDocumentRequirement> PracticeTypeDocumentRequirements { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<AssignmentTemplate> AssignmentTemplates { get; }
    DbSet<ParticipantAssignment> ParticipantAssignments { get; }
    DbSet<TeacherComment> TeacherComments { get; }
    DbSet<TeacherNotification> TeacherNotifications { get; }
    DbSet<StudentEventReceipt> StudentEventReceipts { get; }

    DatabaseFacade Database { get; }
    EntityEntry Entry(object entity);
    void Remove(object entity);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    ValueTask<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}