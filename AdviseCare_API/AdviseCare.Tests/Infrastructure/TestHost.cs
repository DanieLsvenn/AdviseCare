using AdviseCare.Application.DTOs;
using AdviseCare.Application.Interfaces.Email;
using AdviseCare.Application.Interfaces.Excel;
using AdviseCare.Application.Interfaces.Repository;
using AdviseCare.Application.Interfaces.Security;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Application.Interfaces.Storage;
using AdviseCare.Application.Services;
using AdviseCare.Domain.Models;
using AdviseCare.Infrastructure.Ai;
using AdviseCare.Infrastructure.Configuration;
using AdviseCare.Infrastructure.Excel;
using AdviseCare.Infrastructure.Repository;
using AdviseCare.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AdviseCare.Tests.Infrastructure;

// Builds the real service graph of Program.cs (real services, real GenericRepository, real AES-GCM encryption,
// real password hashing and JWT) on an EF Core InMemory database. Only the external systems are replaced:
// Gmail (RecordingEmailService), Supabase (FakeStorageService), Google sign-in (FakeGoogleTokenValidator)
// and Gemini (FakeAiProvider). Every test gets its own database.
public sealed class TestHost : IDisposable
{
    private readonly ServiceProvider _root;
    private readonly IServiceScope _scope;

    public FakeAiProvider AiProvider { get; } = new();
    public RecordingEmailService Email { get; } = new();
    public FakeGoogleTokenValidator Google { get; } = new();
    public AiSettings AiSettings { get; } = new() { Enabled = true, ApiKey = "test-key", Model = "fake-model" };

    // One in-memory store for all hosts, so two hosts given the same databaseName see the same data
    // (used to read data written under one master key configuration with another one)
    private static readonly InMemoryDatabaseRoot SharedRoot = new();

    public TestHost(Action<AiSettings>? configureAi = null, Action<EncryptionSettings>? configureEncryption = null, string? databaseName = null)
    {
        configureAi?.Invoke(AiSettings);
        var dbName = databaseName ?? "AdviseCareTest-" + Guid.NewGuid();
        var services = new ServiceCollection();

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "unit-test-signing-key-that-is-long-enough-1234567890",
            ["Jwt:Issuer"] = "AdviseCare.Tests",
            ["Jwt:Audience"] = "AdviseCare.Tests",
            ["Jwt:ExpiresInMinutes"] = "60"
        }).Build();
        services.AddSingleton<IConfiguration>(config);

        services.AddDbContext<AdviseCareContext>(o => o
            .UseInMemoryDatabase(dbName, SharedRoot)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
        services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
        services.AddLogging();

        // Member A
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IStudentProfileService, StudentProfileService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<ISessionService, SessionService>();
        services.AddScoped<IActivityLogService, ActivityLogService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<INotificationPreferenceService, NotificationPreferenceService>();
        services.AddScoped<IFacultyService, FacultyService>();
        services.AddScoped<IProgrammeService, ProgrammeService>();
        services.AddScoped<IAcademicTermService, AcademicTermService>();
        services.AddScoped<ISubjectService, SubjectService>();
        services.AddScoped<IIndicatorFlagService, IndicatorFlagService>();
        services.AddScoped<IIndicatorService, IndicatorService>();
        services.AddScoped<IAiAssistService, AiAssistService>();
        services.AddScoped<IAiCaseService, AiCaseService>();
        // Member B
        services.AddScoped<IDataAttributeService, DataAttributeService>();
        services.AddScoped<IConsentPurposeService, ConsentPurposeService>();
        services.AddScoped<IAccessPolicyService, AccessPolicyService>();
        services.AddScoped<IAccessGuardService, AccessGuardService>();
        services.AddScoped<IConsentService, ConsentService>();
        services.AddScoped<IConsentRequestService, ConsentRequestService>();
        services.AddScoped<IAccessLogService, AccessLogService>();
        services.AddScoped<IErasureRequestService, ErasureRequestService>();
        services.AddScoped<IEmergencyAccessRequestService, EmergencyAccessRequestService>();
        services.AddScoped<IAttributeKeyService, AttributeKeyService>();
        // Member C
        services.AddScoped<IStudentDataService, StudentDataService>();
        services.AddScoped<ICorrectionRequestService, CorrectionRequestService>();
        services.AddScoped<IExternalServiceService, ExternalServiceService>();
        services.AddScoped<IExternalReferralService, ExternalReferralService>();
        services.AddScoped<IInterventionService, InterventionService>();
        services.AddScoped<ITakeOnRequestService, TakeOnRequestService>();
        services.AddScoped<ISupportGrantService, SupportGrantService>();
        services.AddScoped<IEscalationService, EscalationService>();
        // Member D
        services.AddScoped<ISupportCategoryService, SupportCategoryService>();
        services.AddScoped<ICaseService, CaseService>();
        services.AddScoped<ICaseAccessService, CaseAccessService>();
        services.AddScoped<ICaseNoteService, CaseNoteService>();
        services.AddScoped<ICaseMessageService, CaseMessageService>();
        services.AddScoped<IMeetupRequestService, MeetupRequestService>();
        services.AddScoped<IReferralService, ReferralService>();
        services.AddScoped<ICaseChangeRequestService, CaseChangeRequestService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IStatisticService, StatisticService>();
        services.AddScoped<ICaseFeedbackService, CaseFeedbackService>();

        // Security and encryption: real implementations with test keys
        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddOptions<EncryptionSettings>().Configure(s =>
        {
            s.MasterKeys = new Dictionary<string, string> { ["1"] = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray()) };
            s.CurrentVersion = 1;
            configureEncryption?.Invoke(s);
        });
        services.AddScoped<IDataEncryptor, AesGcmDataEncryptor>();

        // Files: real readers/writers
        services.AddScoped<IExcelReader, ExcelReader>();
        services.AddScoped<ICsvReader, CsvReader>();
        services.AddScoped<IExcelWriter, ExcelWriter>();
        services.AddScoped<IPdfWriter, SimplePdfWriter>();
        services.AddScoped<ITranscriptPdfReader, TranscriptPdfReader>();

        // External systems: fakes
        services.AddSingleton<IEmailService>(Email);
        services.AddSingleton<IStorageService, FakeStorageService>();
        services.AddSingleton<IGoogleTokenValidator>(Google);
        services.AddSingleton<IAiProvider>(AiProvider);
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(AiSettings));
        services.AddScoped<IAiService, AiService>();

        _root = services.BuildServiceProvider();
        _scope = _root.CreateScope();
    }

    public AdviseCareContext Db => _scope.ServiceProvider.GetRequiredService<AdviseCareContext>();
    public T Get<T>() where T : notnull => _scope.ServiceProvider.GetRequiredService<T>();

    // A fresh DbContext on the same database, to read what was really saved (not the tracked objects of the service's context)
    public AdviseCareContext FreshDb()
    {
        var scope = _root.CreateScope();
        return scope.ServiceProvider.GetRequiredService<AdviseCareContext>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _root.Dispose();
    }
}

public sealed class RecordingEmailService : IEmailService
{
    public List<(string To, string Title)> Sent { get; } = new();
    public Dictionary<string, string> LinkingTokens { get; } = new();
    public Task SendAccountLinkingEmailAsync(string toEmail, string fullName, string token) { Sent.Add((toEmail, "linking")); LinkingTokens[toEmail] = token; return Task.CompletedTask; }
    public Task SendPasswordResetEmailAsync(string toEmail, string fullName, string token) { Sent.Add((toEmail, "reset")); return Task.CompletedTask; }
    public Task SendNotificationEmailAsync(string toEmail, string fullName, string title, string message, string? redirectUrl) { Sent.Add((toEmail, title)); return Task.CompletedTask; }
}

public sealed class FakeStorageService : IStorageService
{
    public Task<string> UploadAvatarAsync(Stream content, string path, string contentType) => Task.FromResult("https://storage.test/" + path);
}

// Stands in for Google Identity: a test sets the Google user an ID token stands for; with none set, every token is refused
public sealed class FakeGoogleTokenValidator : IGoogleTokenValidator
{
    public GoogleUserInfo? User { get; set; }
    public Task<GoogleUserInfo> ValidateAsync(string idToken) =>
        User != null && idToken == "valid-google-token" ? Task.FromResult(User) : throw new InvalidOperationException("Invalid Google token.");
}

// Stands in for Gemini. Each test sets the reply text or the failure; the prompts it received are kept so a test can
// check what left the system (for example that personal data was redacted before the call).
public sealed class FakeAiProvider : IAiProvider
{
    public string ReplyText { get; set; } = "Please review the lecture slides for week 3 and contact your lecturer.";
    public Exception? Failure { get; set; }
    public List<AiProviderRequest> Requests { get; } = new();

    public Task<AiProviderResponse> GenerateAsync(AiProviderRequest request)
    {
        Requests.Add(request);
        if (Failure != null)
            throw Failure;
        return Task.FromResult(new AiProviderResponse { Text = ReplyText, Model = "fake-model", InputTokenCount = 120, OutputTokenCount = 40 });
    }
}
