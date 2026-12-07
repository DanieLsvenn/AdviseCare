using AdviseCare.Application.Contracts.Requests.CaseNote;
using AdviseCare.Application.Contracts.Requests.MeetupRequest;
using AdviseCare.Application.Contracts.Requests.Referral;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;
using CaseReq = AdviseCare.Application.Contracts.Requests.Case;

namespace AdviseCare.Tests.MemberD;

// Function: CaseService.CreateAsync (D2.1-D2.2 student support request; D4.2 advisor outreach)
public class CaseService_CreateAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly ICaseService _sut;

    public CaseService_CreateAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<ICaseService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: student requests academic support sharing GPA -> case pending/open/medium, CASE_ATTRIBUTE row, granted consent, Programme Head notified")]
    public async Task UTCID01()
    {
        var r = await _sut.CreateAsync(_s.Student.AccountId, new CaseReq.CreateCaseRequest
        {
            SupportCategoryId = _s.AcademicCategory.SupportCategoryId, SubjectId = _s.Subject.SubjectId, RequestReason = "  I failed the progress test  ",
            SharedAttributes = new() { new() { DataAttributeId = _s.Gpa.DataAttributeId, ShareReason = "So you can see my results" } }
        });

        using var db = _host.FreshDb();
        var c = await db.Cases.SingleAsync(x => x.CaseId == r.CaseId);
        Assert.Equal("pending", c.CurrentStage);
        Assert.Equal("open", c.Status);
        Assert.Equal("medium", c.Priority);
        Assert.Null(c.AdvisorId);
        Assert.Equal("I failed the progress test", c.RequestReason);
        Assert.Equal(1, await db.CaseAttributes.CountAsync(a => a.CaseId == r.CaseId && a.DataAttributeId == _s.Gpa.DataAttributeId));
        Assert.Equal(1, await db.Consents.CountAsync(x => x.StudentId == _s.Student.AccountId && x.DataAttributeId == _s.Gpa.DataAttributeId && x.Status == "granted"));
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.ProgrammeHead.AccountId));
    }

    [Fact(DisplayName = "UTCID02 N: academic advisor opens a case for a student (outreach) -> stage pending with that advisor until the student accepts, student notified")]
    public async Task UTCID02()
    {
        var r = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CaseReq.CreateCaseRequest
        {
            StudentId = _s.Student.AccountId, SupportCategoryId = _s.AcademicCategory.SupportCategoryId, RequestReason = "Low attendance in PRF192", Priority = "high"
        });
        using var db = _host.FreshDb();
        var c = await db.Cases.SingleAsync(x => x.CaseId == r.CaseId);
        Assert.Equal(_s.AcademicAdvisor.AccountId, c.AdvisorId);
        Assert.Equal("pending", c.CurrentStage);
        Assert.Equal("open", c.Status);
        Assert.Equal("high", c.Priority);
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.Student.AccountId && n.Title == "An advisor would like to open a case with you"));
    }

    [Fact(DisplayName = "UTCID03 A: a wellbeing request naming a subject is refused")]
    public async Task UTCID03()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.Student.AccountId, new CaseReq.CreateCaseRequest
        { SupportCategoryId = _s.WellbeingCategory.SupportCategoryId, SubjectId = _s.Subject.SubjectId, RequestReason = "stress" }));
    }

    [Fact(DisplayName = "UTCID04 A: sharing an attribute outside the category's purpose is refused and no case is created")]
    public async Task UTCID04()
    {
        var foreign = new AdviseCare.Domain.Models.Dataattribute { DataAttributeId = Guid.NewGuid(), AttributeName = "Tuition debt", AttributeDescription = "x", DataType = "numeric", Status = "active" };
        _host.Db.Dataattributes.Add(foreign);
        await _host.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.Student.AccountId, new CaseReq.CreateCaseRequest
        { SupportCategoryId = _s.AcademicCategory.SupportCategoryId, RequestReason = "help", SharedAttributes = new() { new() { DataAttributeId = foreign.DataAttributeId } } }));
        using var db = _host.FreshDb();
        Assert.Equal(0, await db.Cases.CountAsync());
    }

    [Fact(DisplayName = "UTCID05 A: a wellbeing advisor cannot open an academic case for a student")]
    public async Task UTCID05()
    {
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.CreateAsync(_s.WellbeingAdvisor.AccountId, new CaseReq.CreateCaseRequest
        { StudentId = _s.Student.AccountId, SupportCategoryId = _s.AcademicCategory.SupportCategoryId, RequestReason = "x" }));
    }

    [Fact(DisplayName = "UTCID06 B: a reason made only of spaces is refused")]
    public async Task UTCID06()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.Student.AccountId, new CaseReq.CreateCaseRequest
        { SupportCategoryId = _s.AcademicCategory.SupportCategoryId, RequestReason = "    " }));
    }

    [Fact(DisplayName = "UTCID07 A: an archived support category is refused")]
    public async Task UTCID07()
    {
        _s.AcademicCategory.Status = "archived";
        await _host.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.Student.AccountId, new CaseReq.CreateCaseRequest
        { SupportCategoryId = _s.AcademicCategory.SupportCategoryId, RequestReason = "help" }));
    }

    [Fact(DisplayName = "UTCID08 B: a share note of 1001 characters is refused")]
    public async Task UTCID08()
    {
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.Student.AccountId, new CaseReq.CreateCaseRequest
        {
            SupportCategoryId = _s.AcademicCategory.SupportCategoryId, RequestReason = "help",
            SharedAttributes = new() { new() { DataAttributeId = _s.Gpa.DataAttributeId, ShareReason = new string('x', 1001) } }
        }));
    }
}

// Function: CaseService.AssignAsync (D3.3 Programme Head matches a case)
public class CaseService_AssignAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly ICaseService _sut;

    public CaseService_AssignAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<ICaseService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: assign a pending academic case to an academic advisor -> stage assigned, history row, student and advisor notified")]
    public async Task UTCID01()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        var r = await _sut.AssignAsync(_s.ProgrammeHead.AccountId, c.CaseId, new CaseReq.AssignCaseRequest { AdvisorId = _s.AcademicAdvisor.AccountId });
        Assert.Equal("assigned", r.CurrentStage);
        using var db = _host.FreshDb();
        Assert.Equal(_s.AcademicAdvisor.AccountId, (await db.Cases.SingleAsync()).AdvisorId);
        Assert.True(await db.Casestagehistories.AnyAsync(h => h.CaseId == c.CaseId && h.ToStage == "assigned" && h.Reason == "Matched by the Programme Head"));
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.Student.AccountId));
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.AcademicAdvisor.AccountId));
    }

    [Fact(DisplayName = "UTCID02 A: assigning a wellbeing advisor to an academic case is refused")]
    public async Task UTCID02()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        await Assert.ThrowsAnyAsync<AppException>(() => _sut.AssignAsync(_s.ProgrammeHead.AccountId, c.CaseId, new CaseReq.AssignCaseRequest { AdvisorId = _s.WellbeingAdvisor.AccountId }));
        using var db = _host.FreshDb();
        Assert.Null((await db.Cases.SingleAsync()).AdvisorId);
    }

    [Fact(DisplayName = "UTCID03 A: a case that already has an advisor is refused (use reassign)")]
    public async Task UTCID03()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor2, "assigned");
        await Assert.ThrowsAsync<ConflictException>(() => _sut.AssignAsync(_s.ProgrammeHead.AccountId, c.CaseId, new CaseReq.AssignCaseRequest { AdvisorId = _s.AcademicAdvisor.AccountId }));
    }

    [Fact(DisplayName = "UTCID04 A: a closed case is refused")]
    public async Task UTCID04()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending", status: "closed");
        await Assert.ThrowsAsync<ConflictException>(() => _sut.AssignAsync(_s.ProgrammeHead.AccountId, c.CaseId, new CaseReq.AssignCaseRequest { AdvisorId = _s.AcademicAdvisor.AccountId }));
    }

    [Fact(DisplayName = "UTCID05 B: a deactivated advisor cannot be assigned")]
    public async Task UTCID05()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        _s.AcademicAdvisor.Status = "deactivated";
        await _host.Db.SaveChangesAsync();
        await Assert.ThrowsAnyAsync<AppException>(() => _sut.AssignAsync(_s.ProgrammeHead.AccountId, c.CaseId, new CaseReq.AssignCaseRequest { AdvisorId = _s.AcademicAdvisor.AccountId }));
    }

    [Fact(DisplayName = "UTCID06 A: an unknown case -> not found")]
    public async Task UTCID06()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.AssignAsync(_s.ProgrammeHead.AccountId, Guid.NewGuid(), new CaseReq.AssignCaseRequest { AdvisorId = _s.AcademicAdvisor.AccountId }));
    }
}

// Function: CaseService.ChangeStageAsync (D4.4 stage changes, close)
public class CaseService_ChangeStageAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly ICaseService _sut;

    public CaseService_ChangeStageAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<ICaseService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: advisor moves assigned -> contacted with a reason; one insert-only history row")]
    public async Task UTCID01()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "assigned");
        var r = await _sut.ChangeStageAsync(_s.AcademicAdvisor.AccountId, c.CaseId, new CaseReq.ChangeCaseStageRequest { ToStage = "contacted", Reason = "Called the student" });
        Assert.Equal("contacted", r.CurrentStage);
        using var db = _host.FreshDb();
        var h = await db.Casestagehistories.SingleAsync();
        Assert.Equal("assigned", h.FromStage);
        Assert.Equal("contacted", h.ToStage);
        Assert.Equal("Called the student", h.Reason);
    }

    [Fact(DisplayName = "UTCID02 N: closing a case sets status closed and closedAt, cancels its scheduled meet-up and notifies the student")]
    public async Task UTCID02()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        var meetups = _host.Get<IMeetupRequestService>();
        var req = await meetups.CreateAsync(_s.Student.AccountId, new CreateMeetupRequestRequest { CaseId = c.CaseId, MeetupDate = Dates.NextMonday(), StartTime = "09:00", DurationMinutes = 30, Location = "Library", Reason = "Plan" });
        await meetups.AcceptAsync(_s.AcademicAdvisor.AccountId, req.MeetupRequestId);

        await _sut.ChangeStageAsync(_s.AcademicAdvisor.AccountId, c.CaseId, new CaseReq.ChangeCaseStageRequest { ToStage = "closed", Reason = "Problem solved" });

        using var db = _host.FreshDb();
        var saved = await db.Cases.SingleAsync();
        Assert.Equal("closed", saved.Status);
        Assert.NotNull(saved.ClosedAt);
        Assert.Equal("cancelled", (await db.Meetupschedules.SingleAsync()).Status);
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.Student.AccountId && n.Title == "Your case has been closed"));
    }

    [Fact(DisplayName = "UTCID03 A: another advisor cannot change the stage")]
    public async Task UTCID03()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "assigned");
        await Assert.ThrowsAnyAsync<AppException>(() => _sut.ChangeStageAsync(_s.AcademicAdvisor2.AccountId, c.CaseId, new CaseReq.ChangeCaseStageRequest { ToStage = "contacted", Reason = "x" }));
    }

    [Fact(DisplayName = "UTCID04 B: moving to the stage the case is already at is refused")]
    public async Task UTCID04()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        await Assert.ThrowsAsync<ValidationException>(() => _sut.ChangeStageAsync(_s.AcademicAdvisor.AccountId, c.CaseId, new CaseReq.ChangeCaseStageRequest { ToStage = "contacted", Reason = "x" }));
    }

    [Fact(DisplayName = "UTCID05 A: a pending referral blocks stage changes")]
    public async Task UTCID05()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        await _host.Get<IReferralService>().CreateAsync(_s.AcademicAdvisor.AccountId, new CreateReferralRequest { CaseId = c.CaseId, ToAccountId = _s.AcademicAdvisor2.AccountId, ReferralReason = "Specialist in PRF192" });
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ChangeStageAsync(_s.AcademicAdvisor.AccountId, c.CaseId, new CaseReq.ChangeCaseStageRequest { ToStage = "followUp", Reason = "x" }));
    }

    [Fact(DisplayName = "UTCID06 A: a blank reason is refused")]
    public async Task UTCID06()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "assigned");
        await Assert.ThrowsAsync<ValidationException>(() => _sut.ChangeStageAsync(_s.AcademicAdvisor.AccountId, c.CaseId, new CaseReq.ChangeCaseStageRequest { ToStage = "contacted", Reason = " " }));
    }

    [Fact(DisplayName = "UTCID07 A: a closed case must be reopened first")]
    public async Task UTCID07()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "closed", status: "closed");
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ChangeStageAsync(_s.AcademicAdvisor.AccountId, c.CaseId, new CaseReq.ChangeCaseStageRequest { ToStage = "contacted", Reason = "x" }));
    }
}

// Function: CaseService.ChangeSeverityAsync / ChangePriorityAsync (C6.4, priority/severity by Programme Head and advisor)
public class CaseService_ChangeSeverityPriority : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly ICaseService _sut;

    public CaseService_ChangeSeverityPriority()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<ICaseService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: Programme Head rates an unrated case 'critical'")]
    public async Task UTCID01()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        await _sut.ChangeSeverityAsync(_s.ProgrammeHead.AccountId, c.CaseId, new CaseReq.ChangeCaseSeverityRequest { Severity = "critical" });
        using var db = _host.FreshDb();
        Assert.Equal("critical", (await db.Cases.SingleAsync()).Severity);
    }

    [Fact(DisplayName = "UTCID02 A: severity of a closed case cannot change")]
    public async Task UTCID02()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "closed", status: "closed");
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ChangeSeverityAsync(_s.ProgrammeHead.AccountId, c.CaseId, new CaseReq.ChangeCaseSeverityRequest { Severity = "low" }));
    }

    [Fact(DisplayName = "UTCID03 N: the case's advisor changes priority medium -> high")]
    public async Task UTCID03()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        await _sut.ChangePriorityAsync(_s.AcademicAdvisor.AccountId, c.CaseId, new CaseReq.ChangeCasePriorityRequest { Priority = "high" });
        using var db = _host.FreshDb();
        Assert.Equal("high", (await db.Cases.SingleAsync()).Priority);
    }

    [Fact(DisplayName = "UTCID04 A: the student of the case cannot change its priority")]
    public async Task UTCID04()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.ChangePriorityAsync(_s.Student.AccountId, c.CaseId, new CaseReq.ChangeCasePriorityRequest { Priority = "urgent" }));
    }

    [Fact(DisplayName = "UTCID05 B: the matching queue orders critical before unrated, unrated before high")]
    public async Task UTCID05()
    {
        var high = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending", severity: "high");
        var unrated = _s.AddCase(_s.Student2, _s.AcademicCategory, null, "pending");
        var critical = _s.AddCase(_s.Student2, _s.WellbeingCategory, null, "pending", severity: "critical");
        var queue = await _sut.GetMatchingQueueAsync();
        Assert.Equal(new[] { critical.CaseId, unrated.CaseId, high.CaseId }, queue.Select(q => q.CaseId).ToArray());
    }
}

// Function: CaseNoteService.FinalizeAsync (D4.3 no edits after finalize)
public class CaseNoteService_FinalizeAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly ICaseNoteService _sut;

    public CaseNoteService_FinalizeAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<ICaseNoteService>();
    }

    public void Dispose() => _host.Dispose();

    private async Task<Guid> DraftAsync()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        return (await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateCaseNoteRequest { CaseId = c.CaseId, NoteText = "Student will retake PRF192" })).CaseNoteId;
    }

    [Fact(DisplayName = "UTCID01 N: the author finalizes a draft")]
    public async Task UTCID01()
    {
        var id = await DraftAsync();
        Assert.True((await _sut.FinalizeAsync(_s.AcademicAdvisor.AccountId, id)).IsFinalized);
        using var db = _host.FreshDb();
        Assert.True((await db.Casenotes.SingleAsync()).IsFinalized);
    }

    [Fact(DisplayName = "UTCID02 A: a finalized note cannot be edited")]
    public async Task UTCID02()
    {
        var id = await DraftAsync();
        await _sut.FinalizeAsync(_s.AcademicAdvisor.AccountId, id);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.UpdateAsync(_s.AcademicAdvisor.AccountId, id, new UpdateCaseNoteRequest { NoteText = "changed" }));
        using var db = _host.FreshDb();
        Assert.Equal("Student will retake PRF192", (await db.Casenotes.SingleAsync()).NoteText);
    }

    [Fact(DisplayName = "UTCID03 A: finalizing twice is refused")]
    public async Task UTCID03()
    {
        var id = await DraftAsync();
        await _sut.FinalizeAsync(_s.AcademicAdvisor.AccountId, id);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.FinalizeAsync(_s.AcademicAdvisor.AccountId, id));
    }

    [Fact(DisplayName = "UTCID04 A: another advisor cannot finalize the note (not found)")]
    public async Task UTCID04()
    {
        var id = await DraftAsync();
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.FinalizeAsync(_s.AcademicAdvisor2.AccountId, id));
    }

    [Fact(DisplayName = "UTCID05 B: a note of only spaces cannot be created")]
    public async Task UTCID05()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateCaseNoteRequest { CaseId = c.CaseId, NoteText = "   " }));
    }
}

// Function: ReferralService.CreateAsync + AcceptAsync (D4.5 referrals)
public class ReferralService_CreateAccept : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IReferralService _sut;

    public ReferralService_CreateAccept()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IReferralService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: advisor refers a case to another academic advisor -> pending referral, case stage referred, receiver notified")]
    public async Task UTCID01()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        var r = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateReferralRequest { CaseId = c.CaseId, ToAccountId = _s.AcademicAdvisor2.AccountId, ReferralReason = "PRF192 specialist", Priority = "high" });
        Assert.Equal("pending", r.Status);
        using var db = _host.FreshDb();
        Assert.Equal("referred", (await db.Cases.SingleAsync()).CurrentStage);
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.AcademicAdvisor2.AccountId && n.Title == "New referral"));
    }

    [Fact(DisplayName = "UTCID02 N: the receiving advisor accepts -> becomes the case's advisor, stage assigned, student notified")]
    public async Task UTCID02()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        var r = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateReferralRequest { CaseId = c.CaseId, ToAccountId = _s.AcademicAdvisor2.AccountId, ReferralReason = "PRF192 specialist" });
        await _sut.AcceptAsync(_s.AcademicAdvisor2.AccountId, r.ReferralId);
        using var db = _host.FreshDb();
        var saved = await db.Cases.SingleAsync();
        Assert.Equal(_s.AcademicAdvisor2.AccountId, saved.AdvisorId);
        Assert.Equal("assigned", saved.CurrentStage);
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.Student.AccountId && n.Title == "Your case has a new advisor"));
    }

    [Fact(DisplayName = "UTCID03 N: the Welfare Officer accepts -> the advisor keeps the case")]
    public async Task UTCID03()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        var r = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateReferralRequest { CaseId = c.CaseId, ToAccountId = _s.WelfareOfficer.AccountId, ReferralReason = "Tuition loan" });
        await _sut.AcceptAsync(_s.WelfareOfficer.AccountId, r.ReferralId);
        using var db = _host.FreshDb();
        Assert.Equal(_s.AcademicAdvisor.AccountId, (await db.Cases.SingleAsync()).AdvisorId);
        Assert.Equal("accepted", (await db.Referrals.SingleAsync()).Status);
    }

    [Fact(DisplayName = "UTCID04 A: referring a case to yourself is refused")]
    public async Task UTCID04()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateReferralRequest { CaseId = c.CaseId, ToAccountId = _s.AcademicAdvisor.AccountId, ReferralReason = "x" }));
    }

    [Fact(DisplayName = "UTCID05 A: referring to a student account is refused")]
    public async Task UTCID05()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateReferralRequest { CaseId = c.CaseId, ToAccountId = _s.Student2.AccountId, ReferralReason = "x" }));
    }

    [Fact(DisplayName = "UTCID06 A: someone other than the receiver cannot accept")]
    public async Task UTCID06()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        var r = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateReferralRequest { CaseId = c.CaseId, ToAccountId = _s.AcademicAdvisor2.AccountId, ReferralReason = "x" });
        await Assert.ThrowsAnyAsync<AppException>(() => _sut.AcceptAsync(_s.WellbeingAdvisor.AccountId, r.ReferralId));
        using var db = _host.FreshDb();
        Assert.Equal("pending", (await db.Referrals.SingleAsync()).Status);
    }

    [Fact(DisplayName = "UTCID07 B: a second referral while one is pending is refused")]
    public async Task UTCID07()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateReferralRequest { CaseId = c.CaseId, ToAccountId = _s.AcademicAdvisor2.AccountId, ReferralReason = "x" });
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CreateReferralRequest { CaseId = c.CaseId, ToAccountId = _s.WelfareOfficer.AccountId, ReferralReason = "y" }));
    }
}
