using System.IdentityModel.Tokens.Jwt;
using AdviseCare.Application.Contracts.Requests.AcademicTerm;
using AdviseCare.Application.Contracts.Requests.Account;
using AdviseCare.Application.Contracts.Requests.IndicatorFlag;
using AdviseCare.Application.Contracts.Requests.TakeOnRequest;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;
using AdviseCare.Tests.Infrastructure;
using AdviseCare.Tests.MemberC;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AdviseCare.Tests.MemberA;

// Function: AccountService.LoginAsync (A1.3 sign in with email/username + password, A1.4 JWT + session)
public class AccountService_LoginAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IAccountService _sut;

    public AccountService_LoginAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IAccountService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: correct e-mail + password -> token with accountId, sessionId and roles; an active session is stored")]
    public async Task UTCID01()
    {
        var r = await _sut.LoginAsync(new LoginRequest { Identifier = "advisor@fpt.edu.vn", Password = Seed.Password, DeviceInfo = "Chrome on Windows" });

        Assert.Equal(_s.AcademicAdvisor.AccountId, r.AccountId);
        Assert.Contains("Academic Advisor", r.Roles);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(r.Token);
        Assert.Contains(jwt.Claims, c => c.Value == _s.AcademicAdvisor.AccountId.ToString());
        Assert.Contains(jwt.Claims, c => c.Value == r.SessionId.ToString());
        using var db = _host.FreshDb();
        var session = await db.Sessions.SingleAsync(x => x.SessionId == r.SessionId);
        Assert.True(session.IsActive);
        Assert.Equal("Chrome on Windows", session.DeviceInfo);
    }

    [Fact(DisplayName = "UTCID02 N: sign in by username with surrounding spaces")]
    public async Task UTCID02()
    {
        var r = await _sut.LoginAsync(new LoginRequest { Identifier = "  se180001 ", Password = Seed.Password });
        Assert.Equal(_s.Student.AccountId, r.AccountId);
    }

    [Fact(DisplayName = "UTCID03 A: wrong password -> Unauthorized with the generic message, no session")]
    public async Task UTCID03()
    {
        var ex = await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.LoginAsync(new LoginRequest { Identifier = "advisor@fpt.edu.vn", Password = "1234567" }));
        Assert.Equal("Invalid email/username or password.", ex.Message);
        using var db = _host.FreshDb();
        Assert.Equal(0, await db.Sessions.CountAsync());
    }

    [Fact(DisplayName = "UTCID04 A: unknown account -> the same generic Unauthorized message")]
    public async Task UTCID04()
    {
        var ex = await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.LoginAsync(new LoginRequest { Identifier = "nobody@fpt.edu.vn", Password = Seed.Password }));
        Assert.Equal("Invalid email/username or password.", ex.Message);
    }

    [Fact(DisplayName = "UTCID05 A: banned account with the right password -> Forbidden")]
    public async Task UTCID05()
    {
        _s.Student.Status = "banned";
        await _host.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.LoginAsync(new LoginRequest { Identifier = "se180001", Password = Seed.Password }));
    }

    [Fact(DisplayName = "UTCID06 B: the AI system account can never sign in with a password")]
    public async Task UTCID06()
    {
        _s.AiAccount.PasswordHash = _host.Get<AdviseCare.Application.Interfaces.Security.IPasswordHasher>().Hash(Seed.Password);
        await _host.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.LoginAsync(new LoginRequest { Identifier = "advisecare-ai", Password = Seed.Password }));
    }

    [Fact(DisplayName = "UTCID07 B: an account with no password yet (Google-only) -> Unauthorized")]
    public async Task UTCID07()
    {
        _s.WelfareOfficer.PasswordHash = null!;
        await _host.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<UnauthorizedException>(() => _sut.LoginAsync(new LoginRequest { Identifier = "welfare", Password = Seed.Password }));
    }
}

// Function: AcademicTermService.CreateAsync (A3.1 only one current term)
public class AcademicTermService_CreateAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IAcademicTermService _sut;

    public AcademicTermService_CreateAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IAcademicTermService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: creating an upcoming term keeps Fall 2026 current")]
    public async Task UTCID01()
    {
        var r = await _sut.CreateAsync(new CreateAcademicTermRequest { TermName = "Spring 2027", StartDate = new DateTime(2027, 1, 5), EndDate = new DateTime(2027, 4, 30), Status = "upcoming" });
        Assert.Equal("upcoming", r.Status);
        using var db = _host.FreshDb();
        Assert.Equal("current", (await db.Academicterms.SingleAsync(t => t.TermName == "Fall 2026")).Status);
    }

    [Fact(DisplayName = "UTCID02 N: creating a new current term moves Fall 2026 to past (only one current term)")]
    public async Task UTCID02()
    {
        await _sut.CreateAsync(new CreateAcademicTermRequest { TermName = "Spring 2027", StartDate = new DateTime(2027, 1, 5), EndDate = new DateTime(2027, 4, 30), Status = "current" });
        using var db = _host.FreshDb();
        Assert.Equal("past", (await db.Academicterms.SingleAsync(t => t.TermName == "Fall 2026")).Status);
        Assert.Equal(1, await db.Academicterms.CountAsync(t => t.Status == "current"));
    }

    [Fact(DisplayName = "UTCID03 B: end date equal to start date is refused")]
    public async Task UTCID03()
    {
        var d = new DateTime(2027, 1, 5);
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(new CreateAcademicTermRequest { TermName = "X", StartDate = d, EndDate = d }));
    }

    [Fact(DisplayName = "UTCID04 A: a duplicate term name (after trimming) is refused")]
    public async Task UTCID04()
    {
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateAsync(new CreateAcademicTermRequest { TermName = " Fall 2026 ", StartDate = new DateTime(2027, 1, 5), EndDate = new DateTime(2027, 4, 30) }));
    }

    [Fact(DisplayName = "UTCID05 A: missing dates are refused")]
    public async Task UTCID05()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(new CreateAcademicTermRequest { TermName = "Summer 2027" }));
    }
}

// Function: NotificationService.NotifyAsync (A4.2 in-app + e-mail according to preferences)
public class NotificationService_NotifyAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly INotificationService _sut;

    public NotificationService_NotifyAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<INotificationService>();
    }

    public void Dispose() => _host.Dispose();

    private void Preference(string channel, bool enabled)
    {
        _host.Db.Notificationpreferences.Add(new Notificationpreference { NotificationPreferenceId = Guid.NewGuid(), AccountId = _s.Student.AccountId, Channel = channel, IsEnabled = enabled });
        _host.Db.SaveChanges();
    }

    [Fact(DisplayName = "UTCID01 N: no preference rows -> unread in-app notification and an e-mail")]
    public async Task UTCID01()
    {
        await _sut.NotifyAsync(_s.Student.AccountId, "Case assigned", "Your advisor is Nguyen Thi Lan", "/cases/1");
        using var db = _host.FreshDb();
        var n = await db.Notifications.SingleAsync();
        Assert.False(n.IsRead);
        Assert.Equal("/cases/1", n.RedirectUrl);
        Assert.Contains(("an.nguyen@fpt.edu.vn", "Case assigned"), _host.Email.Sent);
        Assert.Equal(1, await _sut.GetMyUnreadCountAsync(_s.Student.AccountId));
    }

    [Fact(DisplayName = "UTCID02 N: e-mail channel off -> in-app only")]
    public async Task UTCID02()
    {
        Preference("email", false);
        await _sut.NotifyAsync(_s.Student.AccountId, "T", "M", null);
        Assert.Empty(_host.Email.Sent);
        using var db = _host.FreshDb();
        Assert.Equal(1, await db.Notifications.CountAsync());
    }

    [Fact(DisplayName = "UTCID03 N: in-app channel off -> e-mail only")]
    public async Task UTCID03()
    {
        Preference("inApp", false);
        await _sut.NotifyAsync(_s.Student.AccountId, "T", "M", null);
        Assert.Single(_host.Email.Sent);
        using var db = _host.FreshDb();
        Assert.Equal(0, await db.Notifications.CountAsync());
    }

    [Fact(DisplayName = "UTCID04 A: unknown account -> not found")]
    public async Task UTCID04()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.NotifyAsync(Guid.NewGuid(), "T", "M", null));
    }

    [Fact(DisplayName = "UTCID05 B: a failing mail server does not undo the in-app notification")]
    public async Task UTCID05()
    {
        using var host = new TestHost();
        var s = Seed.Build(host);
        // swap in a mail service that always fails for this one test
        var sut = new AdviseCare.Application.Services.NotificationService(
            host.Get<AdviseCare.Application.Interfaces.Repository.IGenericRepository<Notification>>(),
            host.Get<AdviseCare.Application.Interfaces.Repository.IGenericRepository<Account>>(),
            host.Get<AdviseCare.Application.Interfaces.Repository.IGenericRepository<Notificationpreference>>(),
            new FailingEmail(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<AdviseCare.Application.Services.NotificationService>.Instance);
        await sut.NotifyAsync(s.Student.AccountId, "T", "M", null);
        using var db = host.FreshDb();
        Assert.Equal(1, await db.Notifications.CountAsync());
    }

    private sealed class FailingEmail : AdviseCare.Application.Interfaces.Email.IEmailService
    {
        public Task SendAccountLinkingEmailAsync(string toEmail, string fullName, string token) => throw new IOException("SMTP down");
        public Task SendPasswordResetEmailAsync(string toEmail, string fullName, string token) => throw new IOException("SMTP down");
        public Task SendNotificationEmailAsync(string toEmail, string fullName, string title, string message, string? redirectUrl) => throw new IOException("SMTP down");
    }
}

// Function: IndicatorFlagService.CheckAsync (A7.2 flag check)
public class IndicatorFlagService_CheckAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IIndicatorFlagService _sut;

    public IndicatorFlagService_CheckAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IIndicatorFlagService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: GPA 4.2 under rule 'GPA lessThan 5' -> one open flag with the rule's severity, Programme Head notified")]
    public async Task UTCID01()
    {
        var rule = _s.AddIndicator(_s.Gpa, "lessThan", "5", _s.AcademicCategory, severity: "high");
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "4.2");
        await _s.AddStudentValueAsync(_s.Student2, _s.Gpa, "7.8");

        var r = await _sut.CheckAsync(_s.ProgrammeHead.AccountId);

        Assert.Equal(1, r.RaisedCount);
        using var db = _host.FreshDb();
        var flag = await db.Indicatorflags.SingleAsync();
        Assert.Equal(_s.Student.AccountId, flag.StudentId);
        Assert.Equal(rule.IndicatorId, flag.IndicatorId);
        Assert.Equal("open", flag.Status);
        Assert.Equal("high", flag.Severity);
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.ProgrammeHead.AccountId && n.Title == "New students in need"));
    }

    [Fact(DisplayName = "UTCID02 B: a value equal to the threshold (5) does not hit 'lessThan 5'")]
    public async Task UTCID02()
    {
        _s.AddIndicator(_s.Gpa, "lessThan", "5", _s.AcademicCategory);
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "5");
        Assert.Equal(0, (await _sut.CheckAsync(_s.ProgrammeHead.AccountId)).RaisedCount);
    }

    [Fact(DisplayName = "UTCID03 N: running the check twice does not raise a second flag")]
    public async Task UTCID03()
    {
        _s.AddIndicator(_s.Gpa, "lessThan", "5", _s.AcademicCategory);
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "4.2");
        await _sut.CheckAsync(_s.ProgrammeHead.AccountId);
        var second = await _sut.CheckAsync(_s.ProgrammeHead.AccountId);
        Assert.Equal(0, second.RaisedCount);
        using var db = _host.FreshDb();
        Assert.Equal(1, await db.Indicatorflags.CountAsync());
    }

    [Fact(DisplayName = "UTCID04 N: a newer value 6.0 clears the open flag")]
    public async Task UTCID04()
    {
        _s.AddIndicator(_s.Gpa, "lessThan", "5", _s.AcademicCategory);
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "4.2", DateTime.UtcNow.AddDays(-2));
        await _sut.CheckAsync(_s.ProgrammeHead.AccountId);
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "6.0", DateTime.UtcNow.AddHours(-1));

        var r = await _sut.CheckAsync(_s.ProgrammeHead.AccountId);

        Assert.Equal(1, r.ClearedCount);
        using var db = _host.FreshDb();
        Assert.Equal("cleared", (await db.Indicatorflags.SingleAsync()).Status);
    }

    [Fact(DisplayName = "UTCID05 A: a dismissed flag is not raised again for the same student, rule and term")]
    public async Task UTCID05()
    {
        _s.AddIndicator(_s.Gpa, "lessThan", "5", _s.AcademicCategory);
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "4.2");
        await _sut.CheckAsync(_s.ProgrammeHead.AccountId);
        var flagId = (await _host.FreshDb().Indicatorflags.SingleAsync()).IndicatorFlagId;
        await _sut.DismissAsync(_s.ProgrammeHead.AccountId, flagId, new DismissIndicatorFlagRequest { DismissReason = "Already talked to the student" });

        Assert.Equal(0, (await _sut.CheckAsync(_s.ProgrammeHead.AccountId)).RaisedCount);
    }

    [Fact(DisplayName = "UTCID06 A: a draft rule is ignored")]
    public async Task UTCID06()
    {
        _s.AddIndicator(_s.Gpa, "lessThan", "5", _s.AcademicCategory, status: "draft");
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "1.0");
        Assert.Equal(0, (await _sut.CheckAsync(_s.ProgrammeHead.AccountId)).RaisedCount);
    }

    [Fact(DisplayName = "UTCID07 A: a student who is not enrolled (e.g. suspended) is not checked")]
    public async Task UTCID07()
    {
        _s.AddIndicator(_s.Gpa, "lessThan", "5", _s.AcademicCategory);
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "1.0");
        (await _host.Db.Studentprofiles.SingleAsync(p => p.StudentId == _s.Student.AccountId)).AcademicStatus = "suspended";
        await _host.Db.SaveChangesAsync();
        Assert.Equal(0, (await _sut.CheckAsync(_s.ProgrammeHead.AccountId)).RaisedCount);
    }

    [Fact(DisplayName = "UTCID08 B: a non-numeric value under a numeric rule never hits")]
    public async Task UTCID08()
    {
        _s.AddIndicator(_s.Gpa, "lessThan", "5", _s.AcademicCategory);
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "N/A");
        Assert.Equal(0, (await _sut.CheckAsync(_s.ProgrammeHead.AccountId)).RaisedCount);
    }
}

// Function: IndicatorFlagService.DismissAsync (A7.3 dismiss with a reason)
public class IndicatorFlagService_DismissAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IIndicatorFlagService _sut;

    public IndicatorFlagService_DismissAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IIndicatorFlagService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: dismissing an open flag stores the reason and who resolved it, and cancels pending take-on requests")]
    public async Task UTCID01()
    {
        var flag = FlagSeed.OpenFlag(_host, _s, _s.AcademicCategory);
        await _host.Get<ITakeOnRequestService>().CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest { IndicatorFlagId = flag.IndicatorFlagId });

        var r = await _sut.DismissAsync(_s.ProgrammeHead.AccountId, flag.IndicatorFlagId, new DismissIndicatorFlagRequest { DismissReason = "  Known medical leave " });

        Assert.Equal("dismissed", r.Status);
        Assert.Equal("Known medical leave", r.DismissReason);
        using var db = _host.FreshDb();
        var saved = await db.Indicatorflags.SingleAsync();
        Assert.Equal(_s.ProgrammeHead.AccountId, saved.ResolvedBy);
        Assert.NotNull(saved.ResolvedAt);
        Assert.Equal("cancelled", (await db.Takeonrequests.SingleAsync()).Status);
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.AcademicAdvisor.AccountId && n.Title == "Take-on request cancelled"));
    }

    [Fact(DisplayName = "UTCID02 A: a blank reason is refused and the flag stays open")]
    public async Task UTCID02()
    {
        var flag = FlagSeed.OpenFlag(_host, _s, _s.AcademicCategory);
        await Assert.ThrowsAsync<ValidationException>(() => _sut.DismissAsync(_s.ProgrammeHead.AccountId, flag.IndicatorFlagId, new DismissIndicatorFlagRequest { DismissReason = "  " }));
        using var db = _host.FreshDb();
        Assert.Equal("open", (await db.Indicatorflags.SingleAsync()).Status);
    }

    [Fact(DisplayName = "UTCID03 A: a flag that already has a case cannot be dismissed")]
    public async Task UTCID03()
    {
        var flag = FlagSeed.OpenFlag(_host, _s, _s.AcademicCategory, status: "caseOpened");
        await Assert.ThrowsAsync<ConflictException>(() => _sut.DismissAsync(_s.ProgrammeHead.AccountId, flag.IndicatorFlagId, new DismissIndicatorFlagRequest { DismissReason = "x" }));
    }

    [Fact(DisplayName = "UTCID04 A: an unknown flag -> not found")]
    public async Task UTCID04()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.DismissAsync(_s.ProgrammeHead.AccountId, Guid.NewGuid(), new DismissIndicatorFlagRequest { DismissReason = "x" }));
    }
}
