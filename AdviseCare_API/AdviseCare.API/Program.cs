using AdviseCare.API;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Email;
using AdviseCare.Application.Interfaces.Excel;
using AdviseCare.Application.Interfaces.Repository;
using AdviseCare.Application.Interfaces.Security;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Application.Interfaces.Storage;
using AdviseCare.Application.Services;
using AdviseCare.API.BackgroundServices;
using AdviseCare.API.Errors;
using AdviseCare.Domain.Models;
using AdviseCare.Infrastructure.Ai;
using AdviseCare.Infrastructure.Configuration;
using AdviseCare.Infrastructure.Email;
using AdviseCare.Infrastructure.Excel;
using AdviseCare.Infrastructure.Repository;
using AdviseCare.Infrastructure.Security;
using AdviseCare.Infrastructure.Storage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Security.Claims;
using System.Text;

// --- Configuration sources ---
// Later sources win: appsettings.json < appsettings.{Environment}.json < environment variables < command line.
// For deployment, put every setting in environment variables (see .env.example); appsettings.json is optional.
// A local .env file next to the project (dotnet run) or next to the published app is loaded as environment variables first.
DotEnv.Load(Path.Combine(Directory.GetCurrentDirectory(), ".env"), Path.Combine(AppContext.BaseDirectory, ".env"));

var builder = WebApplication.CreateBuilder(args);

// --- Database (SQL Server) ---
// Enums are stored as NVARCHAR + CHECK in AdviseCareDB and stay as string in code, so no enum mapping is needed here.
var connectionString = builder.Configuration.GetConnectionString("DBDefault");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Connection string 'DBDefault' was not found. Set ConnectionStrings__DBDefault (see .env.example).");
builder.Services.AddDbContext<AdviseCareContext>(options => options.UseSqlServer(connectionString));

// --- CORS ---
// Either a list (Cors__AllowedOrigins__0, Cors__AllowedOrigins__1...) or one comma-separated value (Cors__AllowedOrigins)
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() is { Length: > 0 } originList
    ? originList
    : (builder.Configuration["Cors:AllowedOrigins"] ?? string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(opt =>
{
    opt.AddPolicy("CorsPolicy", policyBuilder =>
    {
        policyBuilder.AllowAnyHeader().AllowAnyMethod().WithOrigins(allowedOrigins);
    });
});

// --- Application services ---
// Member A
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<IStudentProfileService, StudentProfileService>();
builder.Services.AddScoped<IRoleService, RoleService>();
builder.Services.AddScoped<ISessionService, SessionService>();
builder.Services.AddScoped<IActivityLogService, ActivityLogService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<INotificationPreferenceService, NotificationPreferenceService>();
builder.Services.AddScoped<IFacultyService, FacultyService>();
builder.Services.AddScoped<IProgrammeService, ProgrammeService>();
builder.Services.AddScoped<IAcademicTermService, AcademicTermService>();
builder.Services.AddScoped<ISubjectService, SubjectService>();
builder.Services.AddScoped<IIndicatorFlagService, IndicatorFlagService>();
builder.Services.AddScoped<IIndicatorService, IndicatorService>();
builder.Services.AddScoped<IAiAssistService, AiAssistService>();
builder.Services.AddScoped<IAiCaseService, AiCaseService>();

// Member B
builder.Services.AddScoped<IDataAttributeService, DataAttributeService>();
builder.Services.AddScoped<IConsentPurposeService, ConsentPurposeService>();
builder.Services.AddScoped<IAccessPolicyService, AccessPolicyService>();
builder.Services.AddScoped<IAccessGuardService, AccessGuardService>();
builder.Services.AddScoped<IConsentService, ConsentService>();
builder.Services.AddScoped<IConsentRequestService, ConsentRequestService>();
builder.Services.AddScoped<IAccessLogService, AccessLogService>();
builder.Services.AddScoped<IErasureRequestService, ErasureRequestService>();
builder.Services.AddScoped<IEmergencyAccessRequestService, EmergencyAccessRequestService>();
builder.Services.AddScoped<IAttributeKeyService, AttributeKeyService>();

// Member C
builder.Services.AddScoped<IStudentDataService, StudentDataService>();
builder.Services.AddScoped<ICorrectionRequestService, CorrectionRequestService>();
builder.Services.AddScoped<IExternalServiceService, ExternalServiceService>();
builder.Services.AddScoped<IExternalReferralService, ExternalReferralService>();
builder.Services.AddScoped<IInterventionService, InterventionService>();
builder.Services.AddScoped<ITakeOnRequestService, TakeOnRequestService>();
builder.Services.AddScoped<ISupportGrantService, SupportGrantService>();
builder.Services.AddScoped<IEscalationService, EscalationService>();

// Member D
builder.Services.AddScoped<ISupportCategoryService, SupportCategoryService>();
builder.Services.AddScoped<ICaseService, CaseService>();
builder.Services.AddScoped<ICaseAccessService, CaseAccessService>();
builder.Services.AddScoped<ICaseNoteService, CaseNoteService>();
builder.Services.AddScoped<ICaseFeedbackService, CaseFeedbackService>();
builder.Services.AddScoped<ICaseMessageService, CaseMessageService>();
builder.Services.AddScoped<IMeetupRequestService, MeetupRequestService>();
builder.Services.AddScoped<IReferralService, ReferralService>();
builder.Services.AddScoped<ICaseChangeRequestService, CaseChangeRequestService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IStatisticService, StatisticService>();

// --- Repositories ---
// Registered once for every entity (open generic), so no per-entity line is needed.
builder.Services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));

// --- Security ---
builder.Services.AddScoped<IGoogleTokenValidator, GoogleTokenValidator>();
builder.Services.AddScoped<IPasswordHasher, PasswordHasher>();
builder.Services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();

// --- Encryption of student data (envelope encryption, AES-256-GCM) ---
// The API refuses to start unless Encryption:MasterKeys holds numbered versions of 32 random bytes in base64 and Encryption:CurrentVersion is one of them
builder.Services.AddOptions<EncryptionSettings>()
    .Bind(builder.Configuration.GetSection("Encryption"))
    .Validate(settings => EncryptionSettings.IsValid(settings), "Encryption:MasterKeys must hold numbered versions of 32 random bytes in base64, and Encryption:CurrentVersion must be one of them.")
    .ValidateOnStart();
builder.Services.AddScoped<IDataEncryptor, AesGcmDataEncryptor>();

// --- Email (Gmail SMTP), storage (Supabase) and Excel import/export ---
builder.Services.Configure<GmailSettings>(builder.Configuration.GetSection("Gmail"));
builder.Services.Configure<SupabaseSettings>(builder.Configuration.GetSection("Supabase"));
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddHttpClient<IStorageService, SupabaseStorageService>();
builder.Services.Configure<AiSettings>(builder.Configuration.GetSection("Ai"));
builder.Services.PostConfigure<AiSettings>(settings =>
{
    if (string.IsNullOrWhiteSpace(settings.ApiKey))
        settings.ApiKey = builder.Configuration["Gemini:GeminiAPIKey"] ?? string.Empty;
});
// Ai:UseFakeAi picks the AI: false = Gemini (needs the key and internet), true = fake AI mode (fixed demo answers, no key or internet)
builder.Services.AddHttpClient<GeminiAiProvider>();
builder.Services.AddScoped<FakeAiProvider>();
builder.Services.AddScoped<IAiProvider>(provider =>
    builder.Configuration.GetValue<bool>("Ai:UseFakeAi")
        ? provider.GetRequiredService<FakeAiProvider>()
        : provider.GetRequiredService<GeminiAiProvider>());
builder.Services.AddScoped<IAiService, AiService>();
builder.Services.AddScoped<IExcelReader, ExcelReader>();
builder.Services.AddScoped<ICsvReader, CsvReader>();
builder.Services.AddScoped<IExcelWriter, ExcelWriter>();
builder.Services.AddScoped<IPdfWriter, SimplePdfWriter>();
builder.Services.AddScoped<ITranscriptPdfReader, TranscriptPdfReader>();

// -- HttpContextAccessor ---
builder.Services.AddHttpContextAccessor();

// --- Loggers ---
builder.Services.AddLogging(loggingBuilder =>
{
    loggingBuilder.AddConsole();
    loggingBuilder.AddDebug();
});

// --- Background services ---
builder.Services.AddHostedService<ExternalReferralOverdueService>();

// --- Controllers + Swagger ---
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.EnableAnnotations();
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT token.\n\nExample:\neyJhbGciOiJIUzI1Ni..."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }, Array.Empty<string>() }
    });
});

// --- JWT ---
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey))
    throw new InvalidOperationException("Jwt:Key is not configured. Set Jwt__Key (see .env.example).");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

// --- Reverse proxy (opt-in) ---
// Behind Nginx, IIS, a load balancer or a PaaS that ends HTTPS itself, set ReverseProxy__Enabled=true
// so the API sees the original scheme (no HTTPS redirect loop) and the client IP from X-Forwarded-* headers.
// Leave it off when the API is reachable directly, otherwise anyone could spoof those headers.
var reverseProxyEnabled = builder.Configuration.GetValue<bool>("ReverseProxy:Enabled");
if (reverseProxyEnabled)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownNetworks.Clear();
        options.KnownProxies.Clear();
    });
}

var app = builder.Build();

if (reverseProxyEnabled)
    app.UseForwardedHeaders();

// --- Global exception handling ---
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        context.Response.ContentType = "application/json";

        // A database constraint that a service did not check first (duplicate code, row still in use...) gets its own message instead of a 500
        var databaseError = exception == null ? null : DatabaseErrorTranslator.Translate(exception);
        if (databaseError != null)
        {
            context.Response.StatusCode = databaseError.Value.Status;
            await context.Response.WriteAsJsonAsync(new { message = databaseError.Value.Message });
            return;
        }

        context.Response.StatusCode = exception switch
        {
            NotFoundException => StatusCodes.Status404NotFound,
            ValidationException => StatusCodes.Status400BadRequest,
            UnauthorizedException => StatusCodes.Status401Unauthorized,
            ConflictException => StatusCodes.Status409Conflict,
            ForbiddenException => StatusCodes.Status403Forbidden,
            ServiceUnavailableException => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };
        await context.Response.WriteAsJsonAsync(new { message = exception is AppException ? exception!.Message : "An unexpected error occurred." });
    });
});

//if (app.Environment.IsDevelopment())
//{
    app.UseSwagger();
    app.UseSwaggerUI();
//}

// --- No caching of API responses ---
// Responses can contain decrypted student data, so browsers and proxies must not keep a copy
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.Pragma = "no-cache";
            return Task.CompletedTask;
        });
    }
    await next();
});

app.UseCors("CorsPolicy");
app.UseHttpsRedirection();
app.UseAuthentication();

// --- Account status + session gate ---
// Re-checks on every authenticated request, so a Ban/Deactivate, a Logout or a password change takes effect
// immediately instead of waiting for the JWT to expire on its own, and ends sessions older than 1 month.
// Skipped for [AllowAnonymous] endpoints (e.g. login), so a stale token left in the browser can never block signing in again.
app.Use(async (context, next) =>
{
    var isAnonymousEndpoint = context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() != null;
    if (context.User.Identity?.IsAuthenticated == true && !isAnonymousEndpoint)
    {
        var accountIdClaim = context.User.FindFirstValue(ClaimTypes.Sid);
        var sessionIdClaim = context.User.FindFirstValue("sessionId");
        if (Guid.TryParse(accountIdClaim, out var accountId) && Guid.TryParse(sessionIdClaim, out var sessionId))
        {
            var accountRepository = context.RequestServices.GetRequiredService<IGenericRepository<Account>>();
            var sessionRepository = context.RequestServices.GetRequiredService<IGenericRepository<Session>>();
            var account = await accountRepository.GetByIdAsync(accountId);
            var session = await sessionRepository.GetByIdAsync(sessionId);

            if (account == null || account.Status != "active")
            {
                context.Response.ContentType = "application/json";
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new
                {
                    message = account == null
                        ? "Account not found."
                        : $"Account is not active. Current status: {account.Status}."
                });
                return;
            }

            // A session ends on its own 1 month after sign-in
            if (session != null && session.IsActive && session.LoginAt.AddDays(SessionService.LifetimeDays) <= DateTime.UtcNow)
            {
                session.IsActive = false;
                session.LogoutAt = session.LoginAt.AddDays(SessionService.LifetimeDays);
                await sessionRepository.UpdateAsync(session);
            }

            if (session == null || session.AccountId != accountId || !session.IsActive)
            {
                context.Response.ContentType = "application/json";
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new { message = "Session has ended. Please log in again." });
                return;
            }
        }
        else
        {
            context.Response.ContentType = "application/json";
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { message = "Invalid token." });
            return;
        }
    }

    await next();
});

app.UseAuthorization();
app.MapControllers();
app.Run();
