using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using FluentValidation;
using FluentValidation.AspNetCore;
using LW4.Data;
using LW4.Documents;
using LW4.Scheduling;
using LW4.Observers;
using LW4.Mapping;
using LW4.Middleware;
using LW4.Models;
using LW4.Repositories;
using LW4.Services;
using LW4.Settings;
using LW4.Validators;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

// ---------- Railway: порт зі змінної середовища PORT (локально — порт з launchSettings.json) ----------
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// ---------- Конфігурація ----------
builder.Services.Configure<MongoDbSettings>(builder.Configuration.GetSection("MongoDbSettings"));
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("JwtSettings"));
var jwt = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>()!;

// Enum-и зберігаються в MongoDB як рядки
ConventionRegistry.Register("EnumAsString",
    new ConventionPack { new EnumRepresentationConvention(BsonType.String), new IgnoreExtraElementsConvention(true) },
    _ => true);

// ---------- MongoDB ----------
builder.Services.AddSingleton<IMongoClient>(sp =>
    new MongoClient(sp.GetRequiredService<IOptions<MongoDbSettings>>().Value.ConnectionString));
builder.Services.AddSingleton<IMongoDatabase>(sp =>
    sp.GetRequiredService<IMongoClient>().GetDatabase(sp.GetRequiredService<IOptions<MongoDbSettings>>().Value.DatabaseName));

// ---------- Repositories (Scoped) ----------
builder.Services.AddScoped<IDoctorRepository, DoctorRepository>();
builder.Services.AddScoped<IPatientRepository, PatientRepository>();
builder.Services.AddScoped<IAppointmentRepository, AppointmentRepository>();
builder.Services.AddScoped<IDoctorSlotRepository, DoctorSlotRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();

// ---------- Services (Scoped) ----------
builder.Services.AddScoped<IDoctorService, DoctorService>();
builder.Services.AddScoped<IPatientService, PatientService>();
builder.Services.AddScoped<IAppointmentService, AppointmentService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<DataSeeder>();

// ---------- ЛР7: Factory Method — творці документів (stateless → Singleton) ----------
builder.Services.AddSingleton<DocumentCreator, VisitSummaryCreator>();
builder.Services.AddSingleton<DocumentCreator, PaymentReceiptCreator>();
builder.Services.AddSingleton<DocumentCreator, AttendanceCertificateCreator>();
builder.Services.AddSingleton<IDocumentCreatorResolver, DocumentCreatorResolver>();
builder.Services.AddScoped<IDocumentService, DocumentService>();

// ---------- ЛР8: Flyweight — фабрика шаблонів слотів (кеш на весь час роботи API) ----------
builder.Services.AddSingleton<ISlotTemplateFactory, SlotTemplateFactory>();
builder.Services.AddScoped<IScheduleService, ScheduleService>();

// ---------- ЛР9: Observer — спостерігачі за змінами записів на прийом ----------
builder.Services.AddSingleton<INotificationOutbox, InMemoryNotificationOutbox>();
builder.Services.AddSingleton<AuditLogObserver>();
builder.Services.AddSingleton<ClinicStatisticsObserver>();
builder.Services.AddSingleton<IAppointmentObserver, PatientNotificationObserver>();
builder.Services.AddSingleton<IAppointmentObserver, DoctorNotificationObserver>();
builder.Services.AddSingleton<IAppointmentObserver>(sp => sp.GetRequiredService<AuditLogObserver>());
builder.Services.AddSingleton<IAppointmentObserver>(sp => sp.GetRequiredService<ClinicStatisticsObserver>());
builder.Services.AddSingleton<IAppointmentEventPublisher, AppointmentEventPublisher>();

// ---------- AutoMapper ----------
builder.Services.AddAutoMapper(typeof(MappingProfile));

// ---------- Controllers + FluentValidation ----------
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<BookAppointmentDtoValidator>();

// ---------- JWT ----------
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecretKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = ClaimTypes.Email,
            RoleClaimType = ClaimTypes.Role
        };
        o.Events = new JwtBearerEvents
        {
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                var detail = ctx.AuthenticateFailure switch
                {
                    SecurityTokenExpiredException => "Термін дії access-токена минув. Скористайтеся /api/auth/refresh.",
                    not null => "Недійсний токен (підпис, issuer або audience не пройшли перевірку).",
                    _ => "Токен відсутній. Додайте заголовок Authorization: Bearer <token>."
                };
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await ctx.Response.WriteAsJsonAsync(new { status = 401, title = "Unauthorized", detail });
            },
            OnForbidden = async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                await ctx.Response.WriteAsJsonAsync(new
                {
                    status = 403,
                    title = "Forbidden",
                    detail = $"Роль '{ctx.HttpContext.User.FindFirstValue(ClaimTypes.Role)}' не має доступу до цієї операції (потрібна роль Admin)."
                });
            }
        };
    });
builder.Services.AddAuthorization();

// ---------- Swagger з Bearer ----------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Clinic Appointments API (LW4, варіант 7)", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Вставте access-токен (без слова Bearer)"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Початкові дані
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<DataSeeder>().SeedAsync();
}

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseSwagger();
app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "LW4 v1"));

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Smoke-тест після деплою та перехід на Swagger з кореня
app.MapGet("/health", () => Results.Ok(new { status = "Healthy", time = DateTime.UtcNow }));
app.MapGet("/", () => Results.Redirect("/swagger"));

app.Run();

/// <summary>Потрібно для WebApplicationFactory&lt;Program&gt; в інтеграційних тестах.</summary>
public partial class Program { }
