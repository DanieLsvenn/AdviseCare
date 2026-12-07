using AdviseCare.Application.Contracts.Requests.TakeOnRequest;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;
using AdviseCare.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AdviseCare.Tests.MemberC;

internal static class FlagSeed
{
    public static Indicatorflag OpenFlag(TestHost host, Seed s, Supportcategory category, string status = "open")
    {
        var indicator = s.AddIndicator(s.Gpa, "lessThan", "5", category);
        var row = new Studentdata
        {
            StudentDataId = Guid.NewGuid(), DataAttributeId = s.Gpa.DataAttributeId, StudentId = s.Student.AccountId, TermId = s.Term.TermId,
            ProvenanceNote = "x", TransactionFrom = DateTime.UtcNow, ValidFrom = DateTime.UtcNow, IsMissing = true, Status = "active"
        };
        host.Db.Studentdata.Add(row);
        var flag = new Indicatorflag
        {
            IndicatorFlagId = Guid.NewGuid(), IndicatorId = indicator.IndicatorId, StudentDataId = row.StudentDataId, StudentId = s.Student.AccountId,
            TermId = s.Term.TermId, FlaggedAt = DateTime.UtcNow.AddDays(-1), Priority = "high", Severity = "high", Status = status
        };
        host.Db.Indicatorflags.Add(flag);
        host.Db.SaveChanges();
        return flag;
    }
}

// Function: TakeOnRequestService.CreateAsync (C6.1 advisor asks to take on a case or a flag)
public class TakeOnRequestService_CreateAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly ITakeOnRequestService _sut;

    public TakeOnRequestService_CreateAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<ITakeOnRequestService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: academic advisor asks for an unassigned academic case -> pending request, Programme Head notified")]
    public async Task UTCID01()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        var r = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest { CaseId = c.CaseId, Note = "  I teach PRF192  " });
        Assert.Equal("pending", r.Status);
        Assert.Equal("case", r.TargetType);
        Assert.Equal("I teach PRF192", r.Note);
        using var db = _host.FreshDb();
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.ProgrammeHead.AccountId && n.Title == "New take-on request"));
    }

    [Fact(DisplayName = "UTCID02 N: academic advisor asks for an open academic flag -> pending request on the flag")]
    public async Task UTCID02()
    {
        var flag = FlagSeed.OpenFlag(_host, _s, _s.AcademicCategory);
        var r = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest { IndicatorFlagId = flag.IndicatorFlagId });
        Assert.Equal("flag", r.TargetType);
        Assert.Equal(flag.IndicatorFlagId, r.IndicatorFlagId);
    }

    [Fact(DisplayName = "UTCID03 A: neither case nor flag given -> refused")]
    public async Task UTCID03()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest()));
    }

    [Fact(DisplayName = "UTCID04 A: both case and flag given -> refused")]
    public async Task UTCID04()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        var flag = FlagSeed.OpenFlag(_host, _s, _s.AcademicCategory);
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest { CaseId = c.CaseId, IndicatorFlagId = flag.IndicatorFlagId }));
    }

    [Fact(DisplayName = "UTCID05 A: wellbeing advisor asks for an academic case -> hidden as not found")]
    public async Task UTCID05()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.CreateAsync(_s.WellbeingAdvisor.AccountId, new CreateTakeOnRequestRequest { CaseId = c.CaseId }));
    }

    [Fact(DisplayName = "UTCID06 A: a case that already has an advisor -> refused")]
    public async Task UTCID06()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor2, "assigned");
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest { CaseId = c.CaseId }));
    }

    [Fact(DisplayName = "UTCID07 A: a second pending request by the same advisor for the same case -> refused")]
    public async Task UTCID07()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest { CaseId = c.CaseId });
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest { CaseId = c.CaseId }));
    }

    [Fact(DisplayName = "UTCID08 B: a flag that was dismissed is no longer open -> refused")]
    public async Task UTCID08()
    {
        var flag = FlagSeed.OpenFlag(_host, _s, _s.AcademicCategory, status: "dismissed");
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest { IndicatorFlagId = flag.IndicatorFlagId }));
    }

    [Fact(DisplayName = "UTCID09 B: a blank note is stored as no note")]
    public async Task UTCID09()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        var r = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest { CaseId = c.CaseId, Note = "   " });
        using var db = _host.FreshDb();
        Assert.Null((await db.Takeonrequests.SingleAsync(x => x.TakeOnRequestId == r.TakeOnRequestId)).Note);
    }
}

// Function: TakeOnRequestService.ApproveAsync (C6.2 Programme Head approves)
public class TakeOnRequestService_ApproveAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly ITakeOnRequestService _sut;

    public TakeOnRequestService_ApproveAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<ITakeOnRequestService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: approving a case request assigns the case to that advisor and cancels the other advisor's pending request")]
    public async Task UTCID01()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        var mine = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest { CaseId = c.CaseId });
        var other = await _sut.CreateAsync(_s.AcademicAdvisor2.AccountId, new CreateTakeOnRequestRequest { CaseId = c.CaseId });

        var r = await _sut.ApproveAsync(_s.ProgrammeHead.AccountId, mine.TakeOnRequestId);

        Assert.Equal("approved", r.Status);
        using var db = _host.FreshDb();
        var saved = await db.Cases.SingleAsync(x => x.CaseId == c.CaseId);
        Assert.Equal(_s.AcademicAdvisor.AccountId, saved.AdvisorId);
        Assert.Equal("assigned", saved.CurrentStage);
        Assert.Equal("approved", (await db.Takeonrequests.SingleAsync(x => x.TakeOnRequestId == mine.TakeOnRequestId)).Status);
        Assert.Equal("cancelled", (await db.Takeonrequests.SingleAsync(x => x.TakeOnRequestId == other.TakeOnRequestId)).Status);
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.AcademicAdvisor2.AccountId && n.Title == "Take-on request cancelled"));
    }

    [Fact(DisplayName = "UTCID02 N: approving a flag request opens a case from the flag for that advisor (flag status caseOpened)")]
    public async Task UTCID02()
    {
        var flag = FlagSeed.OpenFlag(_host, _s, _s.AcademicCategory);
        var req = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest { IndicatorFlagId = flag.IndicatorFlagId });

        await _sut.ApproveAsync(_s.ProgrammeHead.AccountId, req.TakeOnRequestId);

        using var db = _host.FreshDb();
        var savedFlag = await db.Indicatorflags.SingleAsync(f => f.IndicatorFlagId == flag.IndicatorFlagId);
        Assert.Equal("caseOpened", savedFlag.Status);
        var opened = await db.Cases.SingleAsync(x => x.CaseId == savedFlag.CaseId);
        Assert.Equal(_s.AcademicAdvisor.AccountId, opened.AdvisorId);
        Assert.Equal("pending", opened.CurrentStage); // waits for the student to accept it
        Assert.Equal("high", opened.Severity);
        Assert.Equal("approved", (await db.Takeonrequests.SingleAsync()).Status);
    }

    [Fact(DisplayName = "UTCID03 A: a request already approved cannot be approved again")]
    public async Task UTCID03()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        var req = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest { CaseId = c.CaseId });
        await _sut.ApproveAsync(_s.ProgrammeHead.AccountId, req.TakeOnRequestId);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ApproveAsync(_s.ProgrammeHead.AccountId, req.TakeOnRequestId));
    }

    [Fact(DisplayName = "UTCID04 A: the case was assigned directly meanwhile -> approve refused and the request is cancelled, not approved")]
    public async Task UTCID04()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        var req = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateTakeOnRequestRequest { CaseId = c.CaseId });
        await _host.Get<ICaseService>().AssignAsync(_s.ProgrammeHead.AccountId, c.CaseId, new AdviseCare.Application.Contracts.Requests.Case.AssignCaseRequest { AdvisorId = _s.AcademicAdvisor2.AccountId });
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ApproveAsync(_s.ProgrammeHead.AccountId, req.TakeOnRequestId));
        using var db = _host.FreshDb();
        Assert.Equal("cancelled", (await db.Takeonrequests.SingleAsync()).Status);
        Assert.Equal(_s.AcademicAdvisor2.AccountId, (await db.Cases.SingleAsync()).AdvisorId);
    }

    [Fact(DisplayName = "UTCID05 A: an unknown request id -> not found")]
    public async Task UTCID05()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.ApproveAsync(_s.ProgrammeHead.AccountId, Guid.NewGuid()));
    }
}
