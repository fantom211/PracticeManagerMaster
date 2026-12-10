using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics;
using PracticeManager.Api.Data;
using PracticeManager.Api.Data.Seed;
using PracticeManager.Api.Features.Documents;
using PracticeManager.Api.Features.Integrations;
using PracticeManager.Api.Features.Notifications;
using PracticeManager.Api.Features.Practices;
using PracticeManager.Api.Features.Profile;
using PracticeManager.Api.Features.Tasks;
using PracticeManager.Api.Features.Workspace;
using PracticeManager.Api.Middleware;
using PracticeManager.Api.Services;
using PracticeManager.Api.Services.DocumentGeneration;
using PracticeManager.Api.Services.ExternalApis;

var builder = WebApplication.CreateBuilder(args);
var sharedDatabase = string.Equals(builder.Configuration["Database:Mode"], "shared", StringComparison.OrdinalIgnoreCase);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Practice Manager Student API",
        Version = "v1",
        Description = "Student-facing API for the practice management information system prototype."
    });
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddScoped<CurrentStudentProvider>();
builder.Services.AddScoped<TeacherNotificationWriter>();
builder.Services.AddSingleton<FileStorage>();
builder.Services.AddSingleton<DocxTemplateRenderer>();
builder.Services.AddSingleton<DocumentStatusPolicy>();
builder.Services.AddScoped<DemoDataSeeder>();
builder.Services.AddScoped<ExternalWorkspaceSynchronizer>();
if (!sharedDatabase)
{
    // In the shared database the staff API stores teaching decisions directly, so the
    // student service does not need an outbox or per-request snapshot synchronization.
    builder.Services.AddHostedService<StudentOutboxDispatcher>();
}
builder.Services.AddSingleton<StaffAccessToken>();
builder.Services.AddScoped<StaffApiTransport>();
builder.Services.AddScoped<MissingStaffApiStubs>();
builder.Services.AddScoped<StaffSnapshotAdapter>();
builder.Services.AddHttpClient("StaffApi", (sp, http) =>
{
    var address = sp.GetRequiredService<IConfiguration>()["ExternalApis:Staff:BaseUrl"] ?? "http://127.0.0.1:5081/";
    http.BaseAddress = new Uri(address.TrimEnd('/') + "/");
    http.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddHttpClient<AcademicApiClient>((sp, http) =>
    ExternalApiHttp.Configure(http, sp.GetRequiredService<IConfiguration>(), "Academic"))
    .ConfigurePrimaryHttpMessageHandler(sp => ExternalHandler(sp, "Academic"));
builder.Services.AddHttpClient<TeacherApiClient>((sp, http) =>
    ExternalApiHttp.Configure(http, sp.GetRequiredService<IConfiguration>(), "Teacher"))
    .ConfigurePrimaryHttpMessageHandler(sp => ExternalHandler(sp, "Teacher"));

const string CorsPolicy = "StudentFrontend";
builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicy, policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:3000"];
        policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
    });
});

builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseExceptionHandler();
app.UseCors(CorsPolicy);
if (!sharedDatabase)
{
    app.UseMiddleware<ExternalApisMiddleware>();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapHealthChecks("/health");

app.MapProfileEndpoints();
app.MapPracticesEndpoints();
app.MapDocumentsEndpoints();
app.MapTasksEndpoints();
app.MapNotificationsEndpoints();
app.MapWorkspaceEndpoints();
app.MapIntegrationStubs();

await InitializeDatabaseAsync(app, sharedDatabase);

app.Run();

static HttpMessageHandler ExternalHandler(IServiceProvider services, string name)
{
    var mode = services.GetRequiredService<IConfiguration>()[$"ExternalApis:{name}:Mode"] ?? "Stub";
    if (mode == "Staff") return new StaffApiAdapterHandler(services.GetRequiredService<IServiceScopeFactory>(), name,
        services.GetRequiredService<ILogger<StaffApiAdapterHandler>>());
    return mode == "Stub"
        ? new ExternalApiStubHandler(services.GetRequiredService<IServiceScopeFactory>(), name,
            services.GetRequiredService<ILogger<ExternalApiStubHandler>>())
        : new HttpClientHandler();
}

static async System.Threading.Tasks.Task InitializeDatabaseAsync(WebApplication app, bool sharedDatabase)
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    const int maxAttempts = 20;

    if (sharedDatabase)
    {
        // The staff API applies migrations and seeds the shared schema. Wait until the
        // schema is visible, then never create or seed student-owned tables in this database.
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                _ = await db.Practices.AsNoTracking().AnyAsync();
                logger.LogInformation("Shared database schema is available; student migrations and seeding are skipped.");
                return;
            }
            catch (Exception ex)
            {
                if (attempt == maxAttempts)
                {
                    throw;
                }

                logger.LogWarning(ex, "Shared database schema not ready yet, retrying in 3s ({Attempt}/{Max})...", attempt, maxAttempts);
                await System.Threading.Tasks.Task.Delay(3000);
            }
        }
    }

    for (var attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            logger.LogInformation("Connecting to database (attempt {Attempt}/{Max})...", attempt, maxAttempts);
            await db.Database.MigrateAsync();
            logger.LogInformation("Database migrations applied.");
            break;
        }
        catch (Exception ex) when (attempt < maxAttempts)
        {
            logger.LogWarning(ex, "Database not ready yet, retrying in 3s...");
            await System.Threading.Tasks.Task.Delay(3000);
        }
    }

    var seeder = scope.ServiceProvider.GetRequiredService<DemoDataSeeder>();
    try
    {
        await seeder.SeedAsync();
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Seeding demo data failed.");
    }
}

public partial class Program;
