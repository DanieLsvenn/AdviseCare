using AdviseCare.Application.Contracts.Requests.Escalation;
using AdviseCare.Application.Contracts.Requests.ExternalReferral;
using AdviseCare.Application.Contracts.Requests.Intervention;
using AdviseCare.Application.Contracts.Requests.Statistic;
using AdviseCare.Application.Contracts.Requests.SupportGrant;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;
using AdviseCare.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AdviseCare.Tests.Review;

// Shared set-up: a wellbeing case referred to the Welfare Officer, who accepted it (EX25)
internal static class WelfareFixture
{
    public static Case AcceptedWelfareCase(TestHost host, Seed s, Account? student = null)
    {
        var c = s.AddCase(student ?? s.Student, s.WellbeingCategory, s.WellbeingAdvisor, "referred", reason: "Cannot pay the tuition this term.");
        host.Db.Referrals.Add(new Referral
        {
            ReferralId = Guid.NewGuid(), CaseId = c.CaseId, FromAccountId = s.WellbeingAdvisor.AccountId, ToAccountId = s.WelfareOfficer.AccountId,
            ReferralReason = "Financial hardship", CreatedAt = DateTime.UtcNow.AddDays(-1), AcceptedAt = DateTime.UtcNow.AddHours(-20), Priority = "high", Status = "accepted"
        });
        host.Db.SaveChanges();
        return c;
    }

    public static Externalservice ExternalService(TestHost host, bool isActive = true)
    {
        var service = new Externalservice { ExternalServiceId = Guid.NewGuid(), ServiceName = "City Student Loan Office", ServiceType = "loan", ContactInfo = "028 1234 5678", IsActive = isActive };
        host.Db.Externalservices.Add(service);
        host.Db.SaveChanges();
        return service;
    }
}

// Function: InterventionService and SupportGrantService (EX25 interventions and grants)
public class Welfare_InterventionsAndGrants : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IInterventionService _interventions;
    private readonly ISupportGrantService _grants;

    public Welfare_InterventionsAndGrants()
    {
        _s = Seed.Build(_host);
        _interventions = _host.Get<IInterventionService>();
        _grants = _host.Get<ISupportGrantService>();
    }

    public void Dispose() => _host.Dispose();

    private Task<AdviseCare.Application.Contracts.Responses.Intervention.CreateInterventionResponse> LogAsync(Case c) =>
        _interventions.CreateAsync(_s.WelfareOfficer.AccountId, new CreateInterventionRequest { CaseId = c.CaseId, InterventionDate = DateTime.UtcNow, InterventionType = "loanArrangement", Status = "scheduled", Notes = "Meet the loan office" });

    [Fact(DisplayName = "UTCID01 N: the officer logs an intervention on an accepted welfare case")]
    public async Task UTCID01()
    {
        var c = WelfareFixture.AcceptedWelfareCase(_host, _s);
        var r = await LogAsync(c);
        Assert.Equal("scheduled", r.Status);
        Assert.False(r.IsClosed);
        Assert.Equal(_s.WelfareOfficer.AccountId, r.OfficerId);
    }

    [Fact(DisplayName = "UTCID02 A: an officer without an accepted referral cannot log an intervention")]
    public async Task UTCID02()
    {
        var c = _s.AddCase(_s.Student, _s.WellbeingCategory, _s.WellbeingAdvisor, "contacted");
        await Assert.ThrowsAsync<ForbiddenException>(() => LogAsync(c));
    }

    [Fact(DisplayName = "UTCID03 N: closing an intervention completes it and notifies the case's advisor")]
    public async Task UTCID03()
    {
        var c = WelfareFixture.AcceptedWelfareCase(_host, _s);
        var created = await LogAsync(c);
        var r = await _interventions.CloseAsync(_s.WelfareOfficer.AccountId, created.InterventionId, new CloseInterventionRequest { Outcome = "Loan approved" });
        Assert.Equal("completed", r.Status);
        Assert.True(r.IsClosed);
        using var db = _host.FreshDb();
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.WellbeingAdvisor.AccountId && n.Title == "Welfare intervention completed"));
    }

    [Fact(DisplayName = "UTCID04 N: a grant is recorded under an open intervention and can be revoked once")]
    public async Task UTCID04()
    {
        var c = WelfareFixture.AcceptedWelfareCase(_host, _s);
        var intervention = await LogAsync(c);
        var grant = await _grants.CreateAsync(_s.WelfareOfficer.AccountId, new CreateSupportGrantRequest { InterventionId = intervention.InterventionId, GrantType = "Emergency fund", GrantDescription = "2,000,000 VND", IssuedAt = DateTime.UtcNow });
        Assert.Equal("issued", grant.Status);
        Assert.True(await _grants.RevokeAsync(_s.WelfareOfficer.AccountId, grant.SupportGrantId));
        await Assert.ThrowsAsync<ConflictException>(() => _grants.RevokeAsync(_s.WelfareOfficer.AccountId, grant.SupportGrantId));
    }

    [Fact(DisplayName = "UTCID05 A: no grant under a closed intervention, and only its officer may add one")]
    public async Task UTCID05()
    {
        var c = WelfareFixture.AcceptedWelfareCase(_host, _s);
        var intervention = await LogAsync(c);
        await Assert.ThrowsAsync<ForbiddenException>(() => _grants.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateSupportGrantRequest { InterventionId = intervention.InterventionId, GrantType = "Fund", IssuedAt = DateTime.UtcNow }));
        await _interventions.CloseAsync(_s.WelfareOfficer.AccountId, intervention.InterventionId, new CloseInterventionRequest { Outcome = "Done" });
        await Assert.ThrowsAsync<ConflictException>(() => _grants.CreateAsync(_s.WelfareOfficer.AccountId, new CreateSupportGrantRequest { InterventionId = intervention.InterventionId, GrantType = "Fund", IssuedAt = DateTime.UtcNow }));
    }
}

// Function: ExternalReferralService (EX25 external referral, follow-up, overdue check) and EscalationService
public class Welfare_ExternalReferralsAndEscalations : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IExternalReferralService _external;
    private readonly IEscalationService _escalations;

    public Welfare_ExternalReferralsAndEscalations()
    {
        _s = Seed.Build(_host);
        _external = _host.Get<IExternalReferralService>();
        _escalations = _host.Get<IEscalationService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: sent -> followedUp -> closed")]
    public async Task UTCID01()
    {
        var c = WelfareFixture.AcceptedWelfareCase(_host, _s);
        var service = WelfareFixture.ExternalService(_host);
        var sent = await _external.CreateAsync(_s.WelfareOfficer.AccountId, new CreateExternalReferralRequest { CaseId = c.CaseId, ExternalServiceId = service.ExternalServiceId, FollowUpDueAt = DateTime.UtcNow.AddDays(7) });
        Assert.Equal("sent", sent.Status);
        var followed = await _external.UpdateAsync(sent.ExternalReferralId, new UpdateExternalReferralRequest { FollowUpOutcome = "Loan office called the student" });
        Assert.Equal("followedUp", followed.Status);
        var closed = await _external.CloseAsync(sent.ExternalReferralId);
        Assert.Equal("closed", closed.Status);
    }

    [Fact(DisplayName = "UTCID02 A: an inactive service gets no new referral; a sent referral cannot be closed before its follow-up")]
    public async Task UTCID02()
    {
        var c = WelfareFixture.AcceptedWelfareCase(_host, _s);
        var inactive = WelfareFixture.ExternalService(_host, isActive: false);
        await Assert.ThrowsAsync<ConflictException>(() => _external.CreateAsync(_s.WelfareOfficer.AccountId, new CreateExternalReferralRequest { CaseId = c.CaseId, ExternalServiceId = inactive.ExternalServiceId }));
        var active = WelfareFixture.ExternalService(_host);
        var sent = await _external.CreateAsync(_s.WelfareOfficer.AccountId, new CreateExternalReferralRequest { CaseId = c.CaseId, ExternalServiceId = active.ExternalServiceId });
        await Assert.ThrowsAsync<ConflictException>(() => _external.CloseAsync(sent.ExternalReferralId));
    }

    [Fact(DisplayName = "UTCID03 N: the overdue check marks only sent referrals whose follow-up date has passed; a follow-up clears the mark")]
    public async Task UTCID03()
    {
        var c = WelfareFixture.AcceptedWelfareCase(_host, _s);
        var service = WelfareFixture.ExternalService(_host);
        var due = await _external.CreateAsync(_s.WelfareOfficer.AccountId, new CreateExternalReferralRequest { CaseId = c.CaseId, ExternalServiceId = service.ExternalServiceId, FollowUpDueAt = DateTime.UtcNow.AddDays(1) });
        await _external.CreateAsync(_s.WelfareOfficer.AccountId, new CreateExternalReferralRequest { CaseId = c.CaseId, ExternalServiceId = service.ExternalServiceId, FollowUpDueAt = DateTime.UtcNow.AddDays(10) });

        Assert.Equal(1, await _external.MarkOverdueAsync(DateTime.UtcNow.AddDays(2)));
        Assert.Equal(0, await _external.MarkOverdueAsync(DateTime.UtcNow.AddDays(2)));
        var overdue = await _external.SearchAsync(new SearchExternalReferralRequest { IsOverdue = true });
        Assert.Equal(due.ExternalReferralId, Assert.Single(overdue).ExternalReferralId);

        var followed = await _external.UpdateAsync(due.ExternalReferralId, new UpdateExternalReferralRequest { FollowUpOutcome = "Done" });
        Assert.False(followed.IsOverdue);
    }

    [Fact(DisplayName = "UTCID04 N: the officer escalates to a Programme Head, who answers once")]
    public async Task UTCID04()
    {
        var c = WelfareFixture.AcceptedWelfareCase(_host, _s);
        var e = await _escalations.CreateAsync(_s.WelfareOfficer.AccountId, new CreateEscalationRequest { CaseId = c.CaseId, EscalatedTo = _s.ProgrammeHead.AccountId, Reason = "Needs a tuition deferral" });
        Assert.Equal("pending", e.Status);
        var r = await _escalations.RespondAsync(_s.ProgrammeHead.AccountId, e.EscalationId, new RespondEscalationRequest { Response = "Deferral approved" });
        Assert.Equal("responded", r.Status);
        await Assert.ThrowsAsync<ConflictException>(() => _escalations.RespondAsync(_s.ProgrammeHead.AccountId, e.EscalationId, new RespondEscalationRequest { Response = "again" }));
        using var db = _host.FreshDb();
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.WelfareOfficer.AccountId && n.Title == "Escalation answered"));
    }

    [Fact(DisplayName = "UTCID05 A: an escalation must go to an active Programme Head")]
    public async Task UTCID05()
    {
        var c = WelfareFixture.AcceptedWelfareCase(_host, _s);
        await Assert.ThrowsAsync<ValidationException>(() => _escalations.CreateAsync(_s.WelfareOfficer.AccountId, new CreateEscalationRequest { CaseId = c.CaseId, EscalatedTo = _s.AcademicAdvisor.AccountId, Reason = "x" }));
    }
}

// Function: StatisticService (UC-64 welfare statistics, UC-65 cohort data, BR-38 small groups hidden)
public class StatisticServiceTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IStatisticService _sut;

    public StatisticServiceTests()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IStatisticService>();
    }

    public void Dispose() => _host.Dispose();

    private List<Account> AddStudents(int count)
    {
        var students = new List<Account>();
        for (var i = 0; i < count; i++)
        {
            var a = new Account
            {
                AccountId = Guid.NewGuid(), FacultyId = _s.Faculty.FacultyId, Email = $"stat{i}@fpt.edu.vn", UserName = $"stat{i}", FullName = $"Student {i}",
                AuthProvider = "password", CreatedAt = DateTime.UtcNow, LinkStatus = "linked", PreferredLanguage = "en", Status = "active"
            };
            _host.Db.Accounts.Add(a);
            _host.Db.AccountRoles.Add(new AccountRole { AccountId = a.AccountId, RoleId = _s.Roles["Student"].RoleId, AssignedAt = DateTime.UtcNow });
            _host.Db.Studentprofiles.Add(new Studentprofile { StudentProfileId = Guid.NewGuid(), StudentId = a.AccountId, StudentCode = $"SE19{i:0000}", AcademicStatus = "enrolled" });
            students.Add(a);
        }
        _host.Db.SaveChanges();
        return students;
    }

    private GetWelfareStatisticRequest Range() => new() { From = DateTime.UtcNow.AddDays(-30), To = DateTime.UtcNow };

    [Fact(DisplayName = "UTCID01 N: a category with cases of 5 or more students shows its counts, interventions and grants included")]
    public async Task UTCID01()
    {
        var cases = AddStudents(5).Select(student => WelfareFixture.AcceptedWelfareCase(_host, _s, student)).ToList();
        var intervention = await _host.Get<IInterventionService>().CreateAsync(_s.WelfareOfficer.AccountId, new CreateInterventionRequest { CaseId = cases[0].CaseId, InterventionDate = DateTime.UtcNow, InterventionType = "financialAid", Status = "inProgress" });
        await _host.Get<ISupportGrantService>().CreateAsync(_s.WelfareOfficer.AccountId, new CreateSupportGrantRequest { InterventionId = intervention.InterventionId, GrantType = "Emergency fund", IssuedAt = DateTime.UtcNow });
        var cell = Assert.Single(await _sut.GetWelfareStatisticAsync(Range()));
        Assert.False(cell.IsSuppressed);
        Assert.Equal(1, cell.InterventionCount);
        Assert.Equal(1, cell.SupportGrantCount);
        Assert.Equal(5, cell.StudentCount);
        Assert.Equal(5, cell.CaseCount);
        Assert.Equal(5, cell.ReferredCaseCount);
    }

    [Fact(DisplayName = "UTCID02 B: a category with fewer than 5 students is hidden (counts null)")]
    public async Task UTCID02()
    {
        foreach (var student in AddStudents(4))
            WelfareFixture.AcceptedWelfareCase(_host, _s, student);
        var cell = Assert.Single(await _sut.GetWelfareStatisticAsync(Range()));
        Assert.True(cell.IsSuppressed);
        Assert.Null(cell.StudentCount);
        Assert.Null(cell.CaseCount);
    }

    [Fact(DisplayName = "UTCID03 A: the to date before the from date is refused")]
    public async Task UTCID03()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _sut.GetWelfareStatisticAsync(new GetWelfareStatisticRequest { From = DateTime.UtcNow, To = DateTime.UtcNow.AddDays(-3) }));
    }

    [Fact(DisplayName = "UTCID04 N: the welfare export is a file and is logged")]
    public async Task UTCID04()
    {
        foreach (var student in AddStudents(5))
            WelfareFixture.AcceptedWelfareCase(_host, _s, student);
        var file = await _sut.ExportWelfareStatisticAsync(_s.ProgrammeHead.AccountId, new ExportWelfareStatisticRequest { From = DateTime.UtcNow.AddDays(-30), To = DateTime.UtcNow, Format = "csv" });
        Assert.NotEmpty(file.Content);
        Assert.EndsWith(".csv", file.FileName);
        using var db = _host.FreshDb();
        Assert.True(await db.Activitylogs.AnyAsync(l => l.AccountId == _s.ProgrammeHead.AccountId && l.ActivityType == "statisticsExported"));
    }

    private async Task GrantStatisticsAsync(List<Account> students, double start)
    {
        _host.Db.Accesspolicies.Add(new Accesspolicy { AccessPolicyId = Guid.NewGuid(), ConsentPurposeId = _s.StatisticsPurpose.ConsentPurposeId, CreatedBy = _s.Steward.AccountId, RoleId = _s.Roles["Programme Head"].RoleId, Status = "active" });
        _host.Db.SaveChanges();
        var value = start;
        foreach (var student in students)
        {
            _s.AddConsent(student, _s.StatisticsPurpose, _s.Gpa);
            await _s.AddStudentValueAsync(student, _s.Gpa, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            value += 1;
        }
    }

    [Fact(DisplayName = "UTCID05 N: cohort data of 10 consenting students shows average, minimum and maximum")]
    public async Task UTCID05()
    {
        await GrantStatisticsAsync(AddStudents(10), 1);
        var cell = Assert.Single(await _sut.GetCohortStatisticAsync(_s.ProgrammeHead.AccountId, new GetCohortStatisticRequest { DataAttributeId = _s.Gpa.DataAttributeId, TermId = _s.Term.TermId }));
        Assert.False(cell.IsSuppressed);
        Assert.Equal(10, cell.StudentCount);
        Assert.Equal(5.5, cell.AverageValue);
        Assert.Equal(1, cell.MinValue);
        Assert.Equal(10, cell.MaxValue);
    }

    [Fact(DisplayName = "UTCID06 B: cohort data of fewer than 10 students is hidden and reads no value")]
    public async Task UTCID06()
    {
        await GrantStatisticsAsync(AddStudents(9), 1);
        var cell = Assert.Single(await _sut.GetCohortStatisticAsync(_s.ProgrammeHead.AccountId, new GetCohortStatisticRequest { DataAttributeId = _s.Gpa.DataAttributeId, TermId = _s.Term.TermId }));
        Assert.True(cell.IsSuppressed);
        Assert.Null(cell.AverageValue);
        using var db = _host.FreshDb();
        Assert.Empty(db.Accesslogs);
    }

    [Fact(DisplayName = "UTCID07 A: an attribute outside the statistics purpose has no cohort data")]
    public async Task UTCID07()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _sut.GetCohortStatisticAsync(_s.ProgrammeHead.AccountId, new GetCohortStatisticRequest { DataAttributeId = _s.Attendance.DataAttributeId, TermId = _s.Term.TermId }));
    }
}
