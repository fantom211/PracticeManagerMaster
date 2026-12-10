using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Domain.Entities;
using PracticeManager.Staff.Infrastructure.Data.Configurations;

namespace PracticeManager.Staff.Infrastructure.Data;

public sealed class AppDbContext : DbContext, IAppDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Specialty> Specialties => Set<Specialty>();
    public DbSet<StudentGroup> StudentGroups => Set<StudentGroup>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<PracticeType> PracticeTypes => Set<PracticeType>();
    public DbSet<Practice> Practices => Set<Practice>();
    public DbSet<PracticeGroup> PracticeGroups => Set<PracticeGroup>();
    public DbSet<PracticeStage> PracticeStages => Set<PracticeStage>();
    public DbSet<StageGroup> StageGroups => Set<StageGroup>();
    public DbSet<PracticeParticipant> PracticeParticipants => Set<PracticeParticipant>();
    public DbSet<ParticipantStage> ParticipantStages => Set<ParticipantStage>();
    public DbSet<PracticeTask> Tasks => Set<PracticeTask>();
    public DbSet<DocumentType> DocumentTypes => Set<DocumentType>();
    public DbSet<DocumentTemplate> DocumentTemplates => Set<DocumentTemplate>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentVersion> DocumentVersions => Set<DocumentVersion>();
    public DbSet<DiaryEntry> DiaryEntries => Set<DiaryEntry>();
    public DbSet<Assessment> Assessments => Set<Assessment>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<ProfessionalModule> ProfessionalModules => Set<ProfessionalModule>();
    public DbSet<PracticeCatalogItem> PracticeCatalog => Set<PracticeCatalogItem>();
    public DbSet<CurriculumPlan> CurriculumPlans => Set<CurriculumPlan>();
    public DbSet<CurriculumPractice> CurriculumPractices => Set<CurriculumPractice>();
    public DbSet<ContractEntity> Contracts => Set<ContractEntity>();
    public DbSet<ContractPremise> ContractPremises => Set<ContractPremise>();
    public DbSet<ContractFile> ContractFiles => Set<ContractFile>();
    public DbSet<ContractParticipant> ContractParticipants => Set<ContractParticipant>();
    public DbSet<PracticeContract> PracticeContracts => Set<PracticeContract>();
    public DbSet<CollegeSettings> CollegeSettings => Set<CollegeSettings>();
    public DbSet<Counter> Counters => Set<Counter>();
    public DbSet<DocumentReview> DocumentReviews => Set<DocumentReview>();
    public DbSet<PracticeTypeDocumentRequirement> PracticeTypeDocumentRequirements => Set<PracticeTypeDocumentRequirement>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AssignmentTemplate> AssignmentTemplates => Set<AssignmentTemplate>();
    public DbSet<ParticipantAssignment> ParticipantAssignments => Set<ParticipantAssignment>();
    public DbSet<TeacherComment> TeacherComments => Set<TeacherComment>();
    public DbSet<TeacherNotification> TeacherNotifications => Set<TeacherNotification>();
    public DbSet<StudentEventReceipt> StudentEventReceipts => Set<StudentEventReceipt>();

    public new EntityEntry Entry(object entity) => base.Entry(entity);

    public new void Remove(object entity) => base.Remove(entity);

    async ValueTask<IDbContextTransaction> IAppDbContext.BeginTransactionAsync(CancellationToken cancellationToken)
        => await Database.BeginTransactionAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        RelationshipConfigurations.Configure(modelBuilder);
        CheckConstraints.Configure(modelBuilder);
        IndexConfigurations.Configure(modelBuilder);
        IntegrationConfigurations.Configure(modelBuilder);
    }
}
