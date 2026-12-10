using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using PracticeManager.Staff.Api.Configuration;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Infrastructure.Data;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;

namespace PracticeManager.Staff.Api.Extensions;

/// <summary>HTTP pipeline configuration: auth, OpenAPI, rate limiting and middleware.</summary>
public static class WebApplicationExtensions
{
    public static IServiceCollection AddStaffWeb(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                    RoleClaimType = "role",
                    NameClaimType = "sub"
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var idText = context.Principal?.FindFirst("sub")?.Value;
                        if (!Guid.TryParse(idText, out var id))
                        {
                            context.Fail("Некорректный идентификатор пользователя");
                            return;
                        }
                        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                        var active = await db.Users.AsNoTracking().AnyAsync(u => u.Id == id && u.IsActive);
                        if (!active) context.Fail("Учётная запись отключена");
                    },
                    OnChallenge = async context =>
                    {
                        if (context.Response.HasStarted) return;
                        context.HandleResponse();
                        var problem = new ProblemDetails
                        {
                            Type = "urn:problem:status-401", Title = "Требуется вход", Status = 401,
                            Detail = "Сессия истекла. Войдите в кабинет заново.", Instance = context.Request.Path
                        };
                        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
                        await WriteProblemAsync(context.Response, problem, StatusCodes.Status401Unauthorized);
                    },
                    OnForbidden = async context =>
                    {
                        var problem = new ProblemDetails
                        {
                            Type = "urn:problem:status-403", Title = "Доступ запрещён", Status = 403,
                            Detail = "Недостаточно прав для выполнения операции", Instance = context.Request.Path
                        };
                        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
                        await WriteProblemAsync(context.Response, problem, StatusCodes.Status403Forbidden);
                    }
                };
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy("AdminOnly", policy => policy.RequireRole("admin"));
            options.AddPolicy("Staff", policy => policy.RequireRole("admin", "teacher"));
        });

        services.AddRateLimiter(options =>
        {
            options.AddFixedWindowLimiter("login", limiter =>
            {
                limiter.PermitLimit = 10;
                limiter.Window = TimeSpan.FromMinutes(5);
                limiter.QueueLimit = 0;
            });
            options.AddFixedWindowLimiter("upload", limiter =>
            {
                limiter.PermitLimit = 30;
                limiter.Window = TimeSpan.FromMinutes(1);
                limiter.QueueLimit = 0;
            });
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "300";
                var problem = new ProblemDetails
                {
                    Type = "urn:problem:rate-limit", Title = "Слишком много запросов", Status = 429,
                    Detail = "Превышен лимит запросов. Повторите попытку позже."
                };
                problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
                await WriteProblemAsync(context.HttpContext.Response, problem, StatusCodes.Status429TooManyRequests, cancellationToken);
            };
        });

        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                      ?? ["http://localhost:3000"];
        services.AddCors(options => options.AddPolicy("Default", policy => policy
            .WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().WithExposedHeaders("X-Trace-Id")));

        services.AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
                options.JsonSerializerOptions.DictionaryKeyPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
                options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase));
            });

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Practice Portal Staff API",
                Version = "v1",
                Description = "Backend учебной части и преподавателей. Все даты в API — yyyy-MM-dd, timestamps — ISO 8601."
            });
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Введите токен из POST /api/v1/auth/login"
            });
            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = []
            });
            var xml = Path.Combine(AppContext.BaseDirectory, "PracticeManager.Staff.Api.xml");
            if (File.Exists(xml)) options.IncludeXmlComments(xml);
        });
        return services;
    }

    public static WebApplication UseStaffPipeline(this WebApplication app)
    {
        app.UseMiddleware<TraceMiddleware>();
        app.UseExceptionHandler();
        app.UseSwagger();
        app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Staff API v1"));

        app.UseCors("Default");
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        return app;
    }

    private static readonly JsonSerializerOptions ProblemJsonOptions = new(JsonSerializerDefaults.Web);

    private static async Task WriteProblemAsync(HttpResponse response, ProblemDetails problem, int status, CancellationToken cancellationToken = default)
    {
        response.StatusCode = status;
        response.ContentType = "application/problem+json; charset=utf-8";
        var bytes = JsonSerializer.SerializeToUtf8Bytes(problem, ProblemJsonOptions);
        response.ContentLength = bytes.Length;
        await response.Body.WriteAsync(bytes, cancellationToken);
    }
}

/// <summary>Adds X-Trace-Id to every response.</summary>
public sealed class TraceMiddleware
{
    private readonly RequestDelegate _next;
    public TraceMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var provided = context.Request.Headers["X-Trace-Id"].ToString();
        var trace = string.IsNullOrWhiteSpace(provided) || provided.Length > 128 ? context.TraceIdentifier : provided;
        context.TraceIdentifier = trace;
        context.Response.Headers["X-Trace-Id"] = trace;
        await _next(context);
    }
}
