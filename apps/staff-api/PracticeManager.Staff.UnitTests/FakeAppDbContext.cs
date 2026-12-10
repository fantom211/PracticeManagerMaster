using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Domain.Entities;

namespace PracticeManager.Staff.UnitTests;

/// <summary>Marker used by the fake query provider to unwrap query roots.</summary>
internal interface IFakeQueryable
{
    Expression FakeExpression { get; }
}

/// <summary>Minimal in-memory IAppDbContext so application services can be exercised as public APIs.</summary>
internal sealed class FakeAppDbContext : IAppDbContext
{
    public DbSet<AssignmentTemplate> AssignmentTemplates => Set<AssignmentTemplate>();
    public DbSet<ParticipantAssignment> ParticipantAssignments => Set<ParticipantAssignment>();
    public DbSet<TeacherComment> TeacherComments => Set<TeacherComment>();
    public DbSet<TeacherNotification> TeacherNotifications => Set<TeacherNotification>();
    public DbSet<StudentEventReceipt> StudentEventReceipts => Set<StudentEventReceipt>();
    private readonly Dictionary<Type, object> _sets = new();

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

    public DatabaseFacade Database { get; } = new FakeDbContext().Database;

    public FakeDbSet<TEntity> Set<TEntity>() where TEntity : class
    {
        if (!_sets.TryGetValue(typeof(TEntity), out var set))
        {
            set = new FakeDbSet<TEntity>();
            _sets[typeof(TEntity)] = set;
        }

        return (FakeDbSet<TEntity>)set;
    }

    public EntityEntry Entry(object entity) => throw new NotSupportedException();
    public void Remove(object entity) => throw new NotSupportedException();
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
    public ValueTask<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
        => new(new FakeTransaction());

    private sealed class FakeDbContext : DbContext { }

    private sealed class FakeTransaction : IDbContextTransaction
    {
        public Guid TransactionId => Guid.Empty;
        public void Commit() { }
        public void Dispose() { }
        public void Rollback() { }
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>DbSet backed by a list; LINQ is evaluated in memory through an async-capable provider.</summary>
internal sealed class FakeDbSet<TEntity> : DbSet<TEntity>, IFakeQueryable, IQueryable<TEntity>, IAsyncEnumerable<TEntity>
    where TEntity : class
{
    private readonly List<TEntity> _items = new();

    internal List<TEntity> Items => _items;

    Expression IFakeQueryable.FakeExpression => Expression.Constant(new EnumerableQuery<TEntity>(_items));

    public override IEntityType EntityType => throw new NotSupportedException();

    public override EntityEntry<TEntity> Add(TEntity entity)
    {
        if (!_items.Contains(entity)) _items.Add(entity);
        return null!;
    }

    public override ValueTask<EntityEntry<TEntity>> AddAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        Add(entity);
        return ValueTask.FromResult<EntityEntry<TEntity>>(null!);
    }

    public override void AddRange(IEnumerable<TEntity> entities)
    {
        foreach (var entity in entities) Add(entity);
    }

    public override void AddRange(params TEntity[] entities) => AddRange((IEnumerable<TEntity>)entities);

    public override EntityEntry<TEntity> Update(TEntity entity) => null!;

    public override EntityEntry<TEntity> Remove(TEntity entity)
    {
        _items.Remove(entity);
        return null!;
    }

    public override void RemoveRange(IEnumerable<TEntity> entities)
    {
        foreach (var entity in entities.ToList()) _items.Remove(entity);
    }

    public override void RemoveRange(params TEntity[] entities) => RemoveRange((IEnumerable<TEntity>)entities);

    public override TEntity? Find(params object?[]? keyValues) => FindByKey(keyValues);

    public override ValueTask<TEntity?> FindAsync(params object?[]? keyValues) => new(FindByKey(keyValues));

    public override ValueTask<TEntity?> FindAsync(object?[]? keyValues, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return new ValueTask<TEntity?>(FindByKey(keyValues));
    }

    private TEntity? FindByKey(object?[]? keyValues)
    {
        if (keyValues is null || keyValues.Length == 0) return null;
        var keyProperty = typeof(TEntity).GetProperty("Id");
        if (keyProperty is null) return null;
        var key = keyValues[0];
        return _items.FirstOrDefault(item => Equals(keyProperty.GetValue(item), key));
    }

    public override IAsyncEnumerator<TEntity> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        => new SyncAsyncEnumerator<TEntity>(_items, cancellationToken);

    IAsyncEnumerator<TEntity> IAsyncEnumerable<TEntity>.GetAsyncEnumerator(CancellationToken cancellationToken)
        => new SyncAsyncEnumerator<TEntity>(_items, cancellationToken);

    Type IQueryable.ElementType => typeof(TEntity);
    Expression IQueryable.Expression => Expression.Constant(new EnumerableQuery<TEntity>(_items));
    IQueryProvider IQueryable.Provider => FakeQueryProvider.Instance;
    IEnumerator<TEntity> IEnumerable<TEntity>.GetEnumerator() => _items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();
}

internal sealed class FakeQueryable<TEntity> : IFakeQueryable, IOrderedQueryable<TEntity>, IAsyncEnumerable<TEntity>
{
    public FakeQueryable(IQueryProvider provider, Expression expression)
    {
        Provider = provider;
        Expression = expression;
    }

    Expression IFakeQueryable.FakeExpression => Expression;
    public Type ElementType => typeof(TEntity);
    public Expression Expression { get; }
    public IQueryProvider Provider { get; }

    public IEnumerator<TEntity> GetEnumerator() => Provider.Execute<IEnumerable<TEntity>>(Expression).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public IAsyncEnumerator<TEntity> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        => new SyncAsyncEnumerator<TEntity>(Provider.Execute<IEnumerable<TEntity>>(Expression), cancellationToken);
}

internal sealed class SyncAsyncEnumerator<TEntity> : IAsyncEnumerator<TEntity>
{
    private readonly IEnumerator<TEntity> _inner;

    public SyncAsyncEnumerator(IEnumerable<TEntity> source, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _inner = source.GetEnumerator();
    }

    public TEntity Current => _inner.Current;

    public ValueTask<bool> MoveNextAsync() => new(_inner.MoveNext());

    public ValueTask DisposeAsync()
    {
        _inner.Dispose();
        return ValueTask.CompletedTask;
    }
}

internal sealed class FakeQueryProvider : IAsyncQueryProvider
{
    internal static readonly FakeQueryProvider Instance = new();

    private static readonly MethodInfo FromResultMethod = typeof(Task)
        .GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Single(m => m.Name == nameof(Task.FromResult) && m.IsGenericMethodDefinition);

    public IQueryable CreateQuery(Expression expression)
    {
        var elementType = expression.Type.IsGenericType
            ? expression.Type.GetGenericArguments()[0]
            : typeof(object);
        return (IQueryable)Activator.CreateInstance(typeof(FakeQueryable<>).MakeGenericType(elementType), this, expression)!;
    }

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new FakeQueryable<TElement>(this, expression);

    public object? Execute(Expression expression) => Run(expression);

    public TResult Execute<TResult>(Expression expression) => (TResult)Run(expression)!;

    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = Run(expression);
        if (typeof(TResult).IsGenericType && typeof(TResult).GetGenericTypeDefinition() == typeof(Task<>))
        {
            var method = FromResultMethod.MakeGenericMethod(typeof(TResult).GetGenericArguments()[0]);
            return (TResult)method.Invoke(null, new[] { result })!;
        }

        return (TResult)result!;
    }

    private static object? Run(Expression expression)
    {
        var rewritten = new FakeExpressionVisitor().Visit(expression)!;
        return Expression.Lambda(rewritten).Compile().DynamicInvoke();
    }

    private sealed class FakeExpressionVisitor : ExpressionVisitor
    {
        protected override Expression VisitConstant(ConstantExpression node)
            => node.Value is IFakeQueryable fake ? Visit(fake.FakeExpression) : base.VisitConstant(node);

        protected override Expression VisitMethodCall(MethodCallExpression node)
            => node.Method.DeclaringType == typeof(EntityFrameworkQueryableExtensions)
                ? Visit(node.Arguments[0])
                : base.VisitMethodCall(node);
    }
}

internal sealed class FakeCurrentUser : ICurrentUser
{
    public FakeCurrentUser(bool isAdmin = true, Guid? userId = null, Guid? teacherId = null)
    {
        IsAdmin = isAdmin;
        UserId = userId ?? Guid.Parse("00000000-0000-0000-0000-000000000001");
        TeacherId = teacherId;
    }

    public Guid? UserId { get; }
    public string Email => "reviewer@example.invalid";
    public string Role => IsAdmin ? "admin" : "teacher";
    public Guid? TeacherId { get; }
    public string DisplayName => "Test reviewer";
    public string? IpAddress => null;
    public string? UserAgent => null;
    public string? TraceId => null;
    public bool IsAdmin { get; }
}

internal sealed class FixedTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _now;

    public FixedTimeProvider(DateTimeOffset now) => _now = now;

    public override DateTimeOffset GetUtcNow() => _now;
}
