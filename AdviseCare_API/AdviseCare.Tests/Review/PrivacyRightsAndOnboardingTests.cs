using AdviseCare.Application.Contracts.Requests.AccessLog;
using AdviseCare.Application.Contracts.Requests.Account;
using AdviseCare.Application.Contracts.Requests.CorrectionRequest;
using AdviseCare.Application.Contracts.Requests.EmergencyAccessRequest;
using AdviseCare.Application.Contracts.Requests.StudentData;
using AdviseCare.Application.DTOs;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Excel;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;
using AdviseCare.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace AdviseCare.Tests.Review;

// Function: AccessLogService flag and review (WF5 access log follow-up)
public class AccessLogService_FlagAndReview : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IAccessLogService _sut;

    public AccessLogService_FlagAndReview()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IAccessLogService>();
    }

    public void Dispose() => _host.Dispose();

    private Accesslog AddLog()
    {
        var log = new Accesslog { AccessLogId = Guid.NewGuid(), AccessorId = _s.AcademicAdvisor.AccountId, RecordedUserId = _s.Student.AccountId, ConsentPurposeId = _s.Purpose.ConsentPurposeId, AccessedResource = "Term GPA", AccessedAt = DateTime.UtcNow.AddHours(-2), IsFlagged = false };
        _host.Db.Accesslogs.Add(log);
        _host.Db.SaveChanges();
        return log;
    }

    [Fact(DisplayName = "UTCID01 N: the student flags an access to their record; every Steward is notified and the entry is unreviewed")]
    public async Task UTCID01()
    {
        var log = AddLog();
        Assert.True(await _sut.FlagMineAsync(_s.Student.AccountId, log.AccessLogId));
        using var db = _host.FreshDb();
        var saved = await db.Accesslogs.SingleAsync();
        Assert.True(saved.IsFlagged);
        Assert.Equal("unreviewed", saved.Status);
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.Steward.AccountId && n.Title == "Access log entry flagged"));
    }

    [Fact(DisplayName = "UTCID02 A: a student cannot flag another student's entry")]
    public async Task UTCID02()
    {
        var log = AddLog();
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.FlagMineAsync(_s.Student2.AccountId, log.AccessLogId));
    }

    [Fact(DisplayName = "UTCID03 N: the Steward flags and then reviews an entry (confirmedIssue); the entry itself is unchanged")]
    public async Task UTCID03()
    {
        var log = AddLog();
        await _sut.FlagAsync(log.AccessLogId);
        await _sut.ReviewAsync(log.AccessLogId, new ReviewAccessLogRequest { Status = "confirmedIssue" });
        using var db = _host.FreshDb();
        var saved = await db.Accesslogs.SingleAsync();
        Assert.Equal("confirmedIssue", saved.Status);
        Assert.Equal("Term GPA", saved.AccessedResource);
        Assert.Equal(_s.AcademicAdvisor.AccountId, saved.AccessorId);
    }

    [Fact(DisplayName = "UTCID04 B: an entry that is not flagged cannot be reviewed, and a flagged one cannot be flagged again")]
    public async Task UTCID04()
    {
        var log = AddLog();
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ReviewAsync(log.AccessLogId, new ReviewAccessLogRequest { Status = "cleared" }));
        await _sut.FlagAsync(log.AccessLogId);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.FlagAsync(log.AccessLogId));
    }
}

// Function: EmergencyAccessRequestService (WF5 emergency access, State_6)
public class EmergencyAccessRequestServiceTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IEmergencyAccessRequestService _sut;

    public EmergencyAccessRequestServiceTests()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IEmergencyAccessRequestService>();
    }

    public void Dispose() => _host.Dispose();

    private Task<AdviseCare.Application.Contracts.Responses.EmergencyAccessRequest.CreateEmergencyAccessRequestResponse> RequestAsync() =>
        _sut.CreateAsync(_s.WellbeingAdvisor.AccountId, new CreateEmergencyAccessRequestRequest { StudentId = _s.Student.AccountId, Justification = "The student wrote about self-harm tonight." });

    [Fact(DisplayName = "UTCID01 N: an approved request opens a time-limited emergency access without consent")]
    public async Task UTCID01()
    {
        var request = await RequestAsync();
        Assert.Equal("pending", request.Status);
        Assert.True(await _sut.ApproveAsync(_s.Steward.AccountId, request.EmergencyAccessRequestId, new ApproveEmergencyAccessRequestRequest { ScopeExpiresAt = DateTime.UtcNow.AddHours(4) }));
        var decision = (await _host.Get<IAccessGuardService>().CheckAccessAsync(_s.WellbeingAdvisor.AccountId, _s.Student.AccountId, new List<Guid> { _s.Gpa.DataAttributeId }, null)).Single();
        Assert.True(decision.IsAllowed);
        Assert.True(decision.IsEmergencyAccess);
        using var db = _host.FreshDb();
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.WellbeingAdvisor.AccountId && n.Title == "Emergency access approved"));
    }

    [Fact(DisplayName = "UTCID02 A: the access window must end in the future")]
    public async Task UTCID02()
    {
        var request = await RequestAsync();
        await Assert.ThrowsAsync<ValidationException>(() => _sut.ApproveAsync(_s.Steward.AccountId, request.EmergencyAccessRequestId, new ApproveEmergencyAccessRequestRequest { ScopeExpiresAt = DateTime.UtcNow.AddMinutes(-1) }));
    }

    [Fact(DisplayName = "UTCID03 N: a rejected request gives no access and the requester is told why")]
    public async Task UTCID03()
    {
        var request = await RequestAsync();
        Assert.True(await _sut.RejectAsync(_s.Steward.AccountId, request.EmergencyAccessRequestId, new RejectEmergencyAccessRequestRequest { RejectionReason = "Contact the student through the case first." }));
        var decision = (await _host.Get<IAccessGuardService>().CheckAccessAsync(_s.WellbeingAdvisor.AccountId, _s.Student.AccountId, new List<Guid> { _s.Gpa.DataAttributeId }, null)).Single();
        Assert.False(decision.IsAllowed);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ApproveAsync(_s.Steward.AccountId, request.EmergencyAccessRequestId, new ApproveEmergencyAccessRequestRequest { ScopeExpiresAt = DateTime.UtcNow.AddHours(1) }));
    }

    [Fact(DisplayName = "UTCID04 B: a second request while one is pending is refused")]
    public async Task UTCID04()
    {
        await RequestAsync();
        await Assert.ThrowsAsync<ConflictException>(() => RequestAsync());
    }
}

// Function: CorrectionRequestService (WF5 correction requests) and StudentDataService.ExportMyDataAsync (personal data export)
public class CorrectionAndExportTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;

    public CorrectionAndExportTests()
    {
        _s = Seed.Build(_host);
    }

    public void Dispose() => _host.Dispose();

    private async Task<(Studentdata Row, AdviseCare.Application.Contracts.Responses.CorrectionRequest.CreateCorrectionRequestResponse Request)> SubmitAsync()
    {
        var row = await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "5.5");
        _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa);
        var request = await _host.Get<ICorrectionRequestService>().CreateAsync(_s.Student.AccountId, new CreateCorrectionRequestRequest
        {
            ConsentPurposeId = _s.Purpose.ConsentPurposeId, StudentDataId = row.StudentDataId, Explanation = "The retake mark was not counted.", ProposedValue = "6.5"
        });
        return (row, request);
    }

    [Fact(DisplayName = "UTCID01 N: an approved correction adds a new value row (the old one stays) and notifies the student")]
    public async Task UTCID01()
    {
        var (_, request) = await SubmitAsync();
        Assert.Equal("pending", request.Status);
        var approved = await _host.Get<ICorrectionRequestService>().ApproveAsync(_s.AcademicAdvisor.AccountId, request.CorrectionRequestId, new ReviewCorrectionRequestRequest { DecisionNotes = "Checked with the lecturer" });
        Assert.Equal("approved", approved.Status);
        using var db = _host.FreshDb();
        Assert.Equal(2, await db.Studentdata.CountAsync());
        Assert.True(await db.Studentdata.AnyAsync(d => d.Status == "correction"));
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.Student.AccountId && n.Title == "Correction request approved"));
    }

    [Fact(DisplayName = "UTCID02 A: a proposed value that does not fit the numeric attribute is refused")]
    public async Task UTCID02()
    {
        var row = await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "5.5");
        _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa);
        await Assert.ThrowsAsync<ValidationException>(() => _host.Get<ICorrectionRequestService>().CreateAsync(_s.Student.AccountId, new CreateCorrectionRequestRequest
        {
            ConsentPurposeId = _s.Purpose.ConsentPurposeId, StudentDataId = row.StudentDataId, Explanation = "x", ProposedValue = "six"
        }));
    }

    [Fact(DisplayName = "UTCID03 B: a second pending request for the same value is refused; a withdrawn one cannot be reviewed")]
    public async Task UTCID03()
    {
        var (row, request) = await SubmitAsync();
        var service = _host.Get<ICorrectionRequestService>();
        await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(_s.Student.AccountId, new CreateCorrectionRequestRequest
        {
            ConsentPurposeId = _s.Purpose.ConsentPurposeId, StudentDataId = row.StudentDataId, Explanation = "again", ProposedValue = "7"
        }));
        await service.WithdrawAsync(_s.Student.AccountId, request.CorrectionRequestId);
        await Assert.ThrowsAsync<ConflictException>(() => service.RejectAsync(_s.AcademicAdvisor.AccountId, request.CorrectionRequestId, new ReviewCorrectionRequestRequest { DecisionNotes = "x" }));
    }

    [Fact(DisplayName = "UTCID04 N: the student exports their own data as JSON with their values decrypted, and the export is logged")]
    public async Task UTCID04()
    {
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "7.25");
        var file = await _host.Get<IStudentDataService>().ExportMyDataAsync(_s.Student.AccountId);
        Assert.Equal("application/json", file.ContentType);
        var json = System.Text.Encoding.UTF8.GetString(file.Content);
        Assert.Contains("7.25", json);
        Assert.Contains("SE180001", json);
        using var _ = JsonDocument.Parse(file.Content);
        using var db = _host.FreshDb();
        Assert.True(await db.Activitylogs.AnyAsync(l => l.AccountId == _s.Student.AccountId && l.ActivityType == "dataExported"));
    }
}

// Function: AccountService linking emails and Google linking (WF1 account onboarding)
public class AccountService_Linking : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IAccountService _sut;
    private readonly Account _newStudent;

    public AccountService_Linking()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IAccountService>();
        _newStudent = new Account
        {
            AccountId = Guid.NewGuid(), FacultyId = _s.Faculty.FacultyId, Email = "chi.le@fpt.edu.vn", UserName = "se180003", FullName = "Le Thi Chi",
            AuthProvider = "password", CreatedAt = DateTime.UtcNow, LinkStatus = "notLinked", PreferredLanguage = "en", Status = "active"
        };
        _host.Db.Accounts.Add(_newStudent);
        _host.Db.AccountRoles.Add(new AccountRole { AccountId = _newStudent.AccountId, RoleId = _s.Roles["Student"].RoleId, AssignedAt = DateTime.UtcNow });
        _host.Db.SaveChanges();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: a linking email is sent to an unlinked account (status emailSent, link valid 7 days); a linked account is skipped")]
    public async Task UTCID01()
    {
        var r = await _sut.SendLinkingEmailsAsync(new SendLinkingEmailRequest { AccountIds = new List<Guid> { _newStudent.AccountId, _s.Student.AccountId } });
        Assert.Equal(1, r.SentCount);
        Assert.Contains(_s.Student.AccountId, r.SkippedAccountIds);
        Assert.True(_host.Email.LinkingTokens.ContainsKey(_newStudent.Email));
        using var db = _host.FreshDb();
        var saved = await db.Accounts.SingleAsync(a => a.AccountId == _newStudent.AccountId);
        Assert.Equal("emailSent", saved.LinkStatus);
        Assert.InRange(saved.ResetTokenExpiresAt!.Value, DateTime.UtcNow.AddDays(6.9), DateTime.UtcNow.AddDays(7.1));
    }

    [Fact(DisplayName = "UTCID02 A: only linked or inactive accounts chosen -> nothing sent (409)")]
    public async Task UTCID02()
    {
        await Assert.ThrowsAsync<ConflictException>(() => _sut.SendLinkingEmailsAsync(new SendLinkingEmailRequest { AccountIds = new List<Guid> { _s.Student.AccountId } }));
    }

    [Fact(DisplayName = "UTCID03 N: the link plus the matching Google account links the account and signs in")]
    public async Task UTCID03()
    {
        await _sut.SendLinkingEmailsAsync(new SendLinkingEmailRequest { AccountIds = new List<Guid> { _newStudent.AccountId } });
        _host.Google.User = new GoogleUserInfo { Email = "chi.le@fpt.edu.vn", Name = "Le Thi Chi", GoogleId = "google-123" };
        var login = await _sut.LinkGoogleAccountAsync(new LinkGoogleAccountRequest { Token = _host.Email.LinkingTokens[_newStudent.Email], IdToken = "valid-google-token", DeviceInfo = "test" });
        Assert.False(string.IsNullOrEmpty(login.Token));
        using var db = _host.FreshDb();
        var saved = await db.Accounts.SingleAsync(a => a.AccountId == _newStudent.AccountId);
        Assert.Equal("linked", saved.LinkStatus);
        Assert.Equal("google-123", saved.GoogleId);
        Assert.Null(saved.ResetToken);
    }

    [Fact(DisplayName = "UTCID04 A: a Google account with another email is refused and the account stays unlinked")]
    public async Task UTCID04()
    {
        await _sut.SendLinkingEmailsAsync(new SendLinkingEmailRequest { AccountIds = new List<Guid> { _newStudent.AccountId } });
        _host.Google.User = new GoogleUserInfo { Email = "someone.else@gmail.com", Name = "Someone", GoogleId = "google-999" };
        await Assert.ThrowsAsync<ValidationException>(() => _sut.LinkGoogleAccountAsync(new LinkGoogleAccountRequest { Token = _host.Email.LinkingTokens[_newStudent.Email], IdToken = "valid-google-token" }));
        using var db = _host.FreshDb();
        Assert.Equal("emailSent", (await db.Accounts.SingleAsync(a => a.AccountId == _newStudent.AccountId)).LinkStatus);
    }

    [Fact(DisplayName = "UTCID05 A: a used or unknown linking token is refused")]
    public async Task UTCID05()
    {
        _host.Google.User = new GoogleUserInfo { Email = "chi.le@fpt.edu.vn", Name = "Le Thi Chi", GoogleId = "google-123" };
        await Assert.ThrowsAsync<ValidationException>(() => _sut.LinkGoogleAccountAsync(new LinkGoogleAccountRequest { Token = "not-a-token", IdToken = "valid-google-token" }));
    }
}

// Function: TranscriptPdfReader and StudentDataService.PreviewTranscriptsAsync (UC-67 Import Transcript PDFs), with the repository's mock PDFs
public class TranscriptImportTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;

    public TranscriptImportTests()
    {
        _s = Seed.Build(_host);
    }

    public void Dispose() => _host.Dispose();

    private static byte[] Pdf(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestData", name));

    private static IFormFile Upload(string name, byte[] content) =>
        new FormFile(new MemoryStream(content), 0, content.Length, "files", name) { Headers = new HeaderDictionary(), ContentType = "application/pdf" };

    [Fact(DisplayName = "UTCID01 N: the grade transcript of SE180099 is read with its student code and subject rows")]
    public void UTCID01()
    {
        var parsed = _host.Get<ITranscriptPdfReader>().Read(Pdf("Transcript_SE180099.pdf"));
        Assert.Empty(parsed.Errors);
        Assert.Equal("SE180099", parsed.StudentCode);
        Assert.NotEmpty(parsed.Rows);
    }

    [Fact(DisplayName = "UTCID02 N: the attendance file is read as an attendance import")]
    public void UTCID02()
    {
        var grade = _host.Get<ITranscriptPdfReader>().Read(Pdf("Transcript_SE182739.pdf"));
        var attendance = _host.Get<ITranscriptPdfReader>().Read(Pdf("Attendance_SE182739.pdf"));
        Assert.Equal("SE182739", attendance.StudentCode);
        Assert.NotEqual(grade.ImportType, attendance.ImportType);
    }

    [Fact(DisplayName = "UTCID03 A: the invalid mock transcript (mark 45 for DBI202) is read without throwing; the range is checked later by the import")]
    public void UTCID03()
    {
        var parsed = _host.Get<ITranscriptPdfReader>().Read(Pdf("Transcript_SE182739_invalid.pdf"));
        Assert.Equal("45", parsed.Rows.Single(r => r.SubjectCode == "DBI202").Value);
    }

    [Fact(DisplayName = "UTCID04 A: the preview marks a non-PDF file and an unknown student, and is not valid")]
    public async Task UTCID04()
    {
        _host.Db.Dataattributes.Add(new Dataattribute { DataAttributeId = Guid.NewGuid(), AttributeName = "Subject mark", AttributeDescription = "Mark of a subject", DataType = "numeric", Status = "active", IsSubjectSpecific = true });
        var attendance = await _host.Db.Dataattributes.SingleAsync(a => a.AttributeName == "Attendance rate");
        attendance.IsSubjectSpecific = true;
        await _host.Db.SaveChangesAsync();

        var preview = await _host.Get<IStudentDataService>().PreviewTranscriptsAsync(new PreviewTranscriptsRequest
        {
            Files = new List<IFormFile> { Upload("notes.txt", new byte[] { 1, 2, 3 }), Upload("Transcript_SE180099.pdf", Pdf("Transcript_SE180099.pdf")) }
        });
        Assert.False(preview.IsValid);
        Assert.Equal(2, preview.Files.Count);
        Assert.Equal(0, preview.InsertCount);
    }

    [Fact(DisplayName = "UTCID05 A: no file -> refused")]
    public async Task UTCID05()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _host.Get<IStudentDataService>().PreviewTranscriptsAsync(new PreviewTranscriptsRequest { Files = new List<IFormFile>() }));
    }
}
