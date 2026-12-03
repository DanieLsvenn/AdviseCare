using AdviseCare.Application.Contracts.Requests.Consent;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;
using AdviseCare.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AdviseCare.Tests.MemberB;

// Function: AccessGuardService.CheckAccessAsync (B2.1 "if you consent, we serve")
public class AccessGuardService_CheckAccessAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IAccessGuardService _sut;

    public AccessGuardService_CheckAccessAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IAccessGuardService>();
    }

    public void Dispose() => _host.Dispose();

    private async Task<AdviseCare.Application.DTOs.AccessDecision> CheckAsync(Account accessor, Guid? purposeId = null) =>
        (await _sut.CheckAccessAsync(accessor.AccountId, _s.Student.AccountId, new List<Guid> { _s.Gpa.DataAttributeId }, purposeId)).Single();

    [Fact(DisplayName = "UTCID01 N: granted consent + active purpose + active policy for the advisor's role -> allowed under that purpose")]
    public async Task UTCID01()
    {
        _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa);
        var d = await CheckAsync(_s.AcademicAdvisor);
        Assert.True(d.IsAllowed);
        Assert.Equal(_s.Purpose.ConsentPurposeId, d.ConsentPurposeId);
        Assert.False(d.IsEmergencyAccess);
    }

    [Fact(DisplayName = "UTCID02 A: no consent -> refused")]
    public async Task UTCID02()
    {
        Assert.False((await CheckAsync(_s.AcademicAdvisor)).IsAllowed);
    }

    [Fact(DisplayName = "UTCID03 A: consent granted but the accessor's role has no policy (Wellbeing Advisor) -> refused")]
    public async Task UTCID03()
    {
        _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa);
        Assert.False((await CheckAsync(_s.WellbeingAdvisor)).IsAllowed);
    }

    [Fact(DisplayName = "UTCID04 B: consent that expired one minute ago -> refused")]
    public async Task UTCID04()
    {
        _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa, expiresAt: DateTime.UtcNow.AddMinutes(-1));
        Assert.False((await CheckAsync(_s.AcademicAdvisor)).IsAllowed);
    }

    [Fact(DisplayName = "UTCID05 A: purpose deactivated after the consent was given -> refused")]
    public async Task UTCID05()
    {
        _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa);
        _s.Purpose.Status = "inactive";
        await _host.Db.SaveChangesAsync();
        Assert.False((await CheckAsync(_s.AcademicAdvisor)).IsAllowed);
    }

    [Fact(DisplayName = "UTCID06 A: consent only under the statistics purpose never opens a single student's value when no purpose is named")]
    public async Task UTCID06()
    {
        _s.AddConsent(_s.Student, _s.StatisticsPurpose, _s.Gpa);
        Assert.False((await CheckAsync(_s.AcademicAdvisor)).IsAllowed);
    }

    [Fact(DisplayName = "UTCID07 N: approved, unexpired emergency access with no consent -> allowed as emergency access without a purpose")]
    public async Task UTCID07()
    {
        _host.Db.Emergencyaccessrequests.Add(new Emergencyaccessrequest
        {
            EmergencyAccessRequestId = Guid.NewGuid(), RequestedBy = _s.WellbeingAdvisor.AccountId, StewardId = _s.Steward.AccountId, StudentId = _s.Student.AccountId,
            Justification = "Student missing for a week", RequestedAt = DateTime.UtcNow.AddHours(-2), DecidedAt = DateTime.UtcNow.AddHours(-1),
            ScopeExpiresAt = DateTime.UtcNow.AddHours(4), Status = "approved"
        });
        await _host.Db.SaveChangesAsync();
        var d = await CheckAsync(_s.WellbeingAdvisor);
        Assert.True(d.IsAllowed);
        Assert.True(d.IsEmergencyAccess);
        Assert.Null(d.ConsentPurposeId);
    }

    [Fact(DisplayName = "UTCID08 B: a student always reads their own data, with no consent row")]
    public async Task UTCID08()
    {
        Assert.True((await CheckAsync(_s.Student)).IsAllowed);
    }
}

// Function: ConsentService.CreateAsync (B3.1 grant consent)
public class ConsentService_CreateAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IConsentService _sut;

    public ConsentService_CreateAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IConsentService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: student grants two attributes -> two granted consents and two history rows")]
    public async Task UTCID01()
    {
        var result = await _sut.CreateAsync(_s.Student.AccountId, new CreateConsentRequest
        {
            ConsentPurposeId = _s.Purpose.ConsentPurposeId, DataAttributeIds = new() { _s.Gpa.DataAttributeId, _s.Attendance.DataAttributeId }
        });
        Assert.Equal(2, result.Count);
        Assert.All(result, c => Assert.Equal("granted", c.Status));
        using var db = _host.FreshDb();
        Assert.Equal(2, await db.Consents.CountAsync(c => c.StudentId == _s.Student.AccountId && c.Status == "granted"));
        Assert.Equal(2, await db.Consenthistories.CountAsync());
    }

    [Fact(DisplayName = "UTCID02 N: granting an attribute that is already granted does not add a second row")]
    public async Task UTCID02()
    {
        _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa);
        await _sut.CreateAsync(_s.Student.AccountId, new CreateConsentRequest { ConsentPurposeId = _s.Purpose.ConsentPurposeId, DataAttributeIds = new() { _s.Gpa.DataAttributeId } });
        using var db = _host.FreshDb();
        Assert.Equal(1, await db.Consents.CountAsync(c => c.StudentId == _s.Student.AccountId));
    }

    [Fact(DisplayName = "UTCID03 A: a staff account cannot grant consent")]
    public async Task UTCID03()
    {
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.CreateAsync(_s.AcademicAdvisor.AccountId,
            new CreateConsentRequest { ConsentPurposeId = _s.Purpose.ConsentPurposeId, DataAttributeIds = new() { _s.Gpa.DataAttributeId } }));
    }

    [Fact(DisplayName = "UTCID04 A: an archived attribute cannot be shared")]
    public async Task UTCID04()
    {
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateAsync(_s.Student.AccountId,
            new CreateConsentRequest { ConsentPurposeId = _s.Purpose.ConsentPurposeId, DataAttributeIds = new() { _s.ArchivedAttribute.DataAttributeId } }));
    }

    [Fact(DisplayName = "UTCID05 A: an attribute not covered by the purpose is refused and nothing is saved")]
    public async Task UTCID05()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.Student.AccountId,
            new CreateConsentRequest { ConsentPurposeId = _s.StatisticsPurpose.ConsentPurposeId, DataAttributeIds = new() { _s.Attendance.DataAttributeId } }));
        using var db = _host.FreshDb();
        Assert.Equal(0, await db.Consents.CountAsync());
    }

    [Fact(DisplayName = "UTCID06 B: an expiry date equal to now (not in the future) is refused")]
    public async Task UTCID06()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.Student.AccountId,
            new CreateConsentRequest { ConsentPurposeId = _s.Purpose.ConsentPurposeId, DataAttributeIds = new() { _s.Gpa.DataAttributeId }, ExpiresAt = DateTime.UtcNow }));
    }

    [Fact(DisplayName = "UTCID07 N: re-granting an expired consent renews the same row (new expiry, no second row)")]
    public async Task UTCID07()
    {
        var old = _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa, expiresAt: DateTime.UtcNow.AddDays(-1));
        var newExpiry = DateTime.UtcNow.AddMonths(3);
        var result = await _sut.CreateAsync(_s.Student.AccountId, new CreateConsentRequest { ConsentPurposeId = _s.Purpose.ConsentPurposeId, DataAttributeIds = new() { _s.Gpa.DataAttributeId }, ExpiresAt = newExpiry });
        Assert.Equal(old.ConsentId, result.Single().ConsentId);
        Assert.False(result.Single().IsExpired);
        using var db = _host.FreshDb();
        Assert.Equal(1, await db.Consents.CountAsync());
    }
}

// Function: ConsentService.WithdrawAsync (B3.1 withdraw + B4.2 erasure queue)
public class ConsentService_WithdrawAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IConsentService _sut;

    public ConsentService_WithdrawAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IConsentService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: withdrawing the only consent on a stored value -> consent withdrawn and one pending erasure request queued")]
    public async Task UTCID01()
    {
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "6.5");
        var consent = _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa);

        Assert.True(await _sut.WithdrawAsync(_s.Student.AccountId, consent.ConsentId));

        using var db = _host.FreshDb();
        var saved = await db.Consents.SingleAsync(c => c.ConsentId == consent.ConsentId);
        Assert.Equal("withdrawn", saved.Status);
        Assert.NotNull(saved.WithdrawnAt);
        Assert.Equal(1, await db.Erasurerequests.CountAsync(e => e.Status == "pending" && e.ConsentId == consent.ConsentId));
    }

    [Fact(DisplayName = "UTCID02 N: the attribute is still shared under another purpose -> no erasure request")]
    public async Task UTCID02()
    {
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "6.5");
        var consent = _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa);
        _s.AddConsent(_s.Student, _s.StatisticsPurpose, _s.Gpa);
        await _sut.WithdrawAsync(_s.Student.AccountId, consent.ConsentId);
        using var db = _host.FreshDb();
        Assert.Equal(0, await db.Erasurerequests.CountAsync());
    }

    [Fact(DisplayName = "UTCID03 A: another student's consent is reported as not found and stays granted")]
    public async Task UTCID03()
    {
        var consent = _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa);
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.WithdrawAsync(_s.Student2.AccountId, consent.ConsentId));
        using var db = _host.FreshDb();
        Assert.Equal("granted", (await db.Consents.SingleAsync()).Status);
    }

    [Fact(DisplayName = "UTCID04 A: withdrawing twice is refused")]
    public async Task UTCID04()
    {
        var consent = _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa);
        await _sut.WithdrawAsync(_s.Student.AccountId, consent.ConsentId);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.WithdrawAsync(_s.Student.AccountId, consent.ConsentId));
    }

    [Fact(DisplayName = "UTCID05 B: after withdrawal the advisor's access check is refused at once")]
    public async Task UTCID05()
    {
        var consent = _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa);
        await _sut.WithdrawAsync(_s.Student.AccountId, consent.ConsentId);
        var d = (await _host.Get<IAccessGuardService>().CheckAccessAsync(_s.AcademicAdvisor.AccountId, _s.Student.AccountId, new() { _s.Gpa.DataAttributeId }, null)).Single();
        Assert.False(d.IsAllowed);
    }
}
