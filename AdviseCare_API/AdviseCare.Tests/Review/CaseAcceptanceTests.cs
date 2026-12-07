using AdviseCare.Application.Contracts.Requests.CaseMessage;
using AdviseCare.Application.Contracts.Requests.Referral;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;
using AdviseCare.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using CaseReq = AdviseCare.Application.Contracts.Requests.Case;

namespace AdviseCare.Tests.Review;

// Function: CaseService.AcceptAsync / DeclineAsync - a case an advisor opens for a student (EX3) only starts once the student accepts it
public class CaseService_StudentAcceptance : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly ICaseService _sut;

    public CaseService_StudentAcceptance()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<ICaseService>();
    }

    public void Dispose() => _host.Dispose();

    private async Task<Guid> OutreachAsync()
    {
        var r = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, new CaseReq.CreateCaseRequest
        {
            StudentId = _s.Student.AccountId, SupportCategoryId = _s.AcademicCategory.SupportCategoryId, RequestReason = "Low attendance in PRF192"
        });
        return r.CaseId;
    }

    [Fact(DisplayName = "UTCID01 N: the student accepts -> stage assigned, history row signed by the student, advisor notified")]
    public async Task UTCID01()
    {
        var caseId = await OutreachAsync();
        var r = await _sut.AcceptAsync(_s.Student.AccountId, caseId, new CaseReq.AcceptCaseRequest());
        Assert.Equal("assigned", r.CurrentStage);
        Assert.Equal("open", r.Status);
        using var db = _host.FreshDb();
        Assert.True(await db.Casestagehistories.AnyAsync(h => h.CaseId == caseId && h.FromStage == "pending" && h.ToStage == "assigned" && h.ChangedBy == _s.Student.AccountId));
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.AcademicAdvisor.AccountId && n.Title == "The student accepted your case"));
    }

    [Fact(DisplayName = "UTCID02 N: accepting while sharing GPA records CASE_ATTRIBUTE and grants the consent in the same save")]
    public async Task UTCID02()
    {
        var caseId = await OutreachAsync();
        await _sut.AcceptAsync(_s.Student.AccountId, caseId, new CaseReq.AcceptCaseRequest
        {
            SharedAttributes = new() { new() { DataAttributeId = _s.Gpa.DataAttributeId, ShareReason = "So you can see my results" } }
        });
        using var db = _host.FreshDb();
        Assert.Equal("assigned", (await db.Cases.SingleAsync()).CurrentStage);
        Assert.Equal(1, await db.CaseAttributes.CountAsync(a => a.CaseId == caseId && a.DataAttributeId == _s.Gpa.DataAttributeId));
        Assert.Equal(1, await db.Consents.CountAsync(c => c.StudentId == _s.Student.AccountId && c.DataAttributeId == _s.Gpa.DataAttributeId && c.Status == "granted"));
    }

    [Fact(DisplayName = "UTCID03 N: the student declines -> stage closed, status closed, advisor notified with the reason")]
    public async Task UTCID03()
    {
        var caseId = await OutreachAsync();
        var r = await _sut.DeclineAsync(_s.Student.AccountId, caseId, new CaseReq.DeclineCaseRequest { Reason = "I already get help from my tutor" });
        Assert.Equal("closed", r.CurrentStage);
        Assert.Equal("closed", r.Status);
        Assert.NotNull(r.ClosedAt);
        using var db = _host.FreshDb();
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.AcademicAdvisor.AccountId && n.Title == "The student declined your case" && n.Message.Contains("tutor")));
    }

    [Fact(DisplayName = "UTCID04 A: a declined case cannot be reopened by the advisor")]
    public async Task UTCID04()
    {
        var caseId = await OutreachAsync();
        await _sut.DeclineAsync(_s.Student.AccountId, caseId, new CaseReq.DeclineCaseRequest());
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ReopenAsync(_s.AcademicAdvisor.AccountId, caseId, new CaseReq.ReopenCaseRequest { Reason = "Try again" }));
        using var db = _host.FreshDb();
        Assert.Equal("closed", (await db.Cases.SingleAsync()).Status);
    }

    [Fact(DisplayName = "UTCID05 A: another student cannot answer the case (not found), and an answered case cannot be answered again")]
    public async Task UTCID05()
    {
        var caseId = await OutreachAsync();
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.AcceptAsync(_s.Student2.AccountId, caseId, new CaseReq.AcceptCaseRequest()));
        await _sut.AcceptAsync(_s.Student.AccountId, caseId, new CaseReq.AcceptCaseRequest());
        await Assert.ThrowsAsync<ConflictException>(() => _sut.AcceptAsync(_s.Student.AccountId, caseId, new CaseReq.AcceptCaseRequest()));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.DeclineAsync(_s.Student.AccountId, caseId, new CaseReq.DeclineCaseRequest()));
    }

    [Fact(DisplayName = "UTCID06 A: a case the student asked for (no advisor yet) is not waiting for the student's answer")]
    public async Task UTCID06()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        await Assert.ThrowsAsync<ConflictException>(() => _sut.AcceptAsync(_s.Student.AccountId, c.CaseId, new CaseReq.AcceptCaseRequest()));
    }

    [Fact(DisplayName = "UTCID07 A: before the student accepts, the advisor cannot move the case on, refer it, write to the student or read data through it")]
    public async Task UTCID07()
    {
        var caseId = await OutreachAsync();
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ChangeStageAsync(_s.AcademicAdvisor.AccountId, caseId, new CaseReq.ChangeCaseStageRequest { ToStage = "contacted", Reason = "Met" }));
        await Assert.ThrowsAsync<ConflictException>(() => _host.Get<IReferralService>().CreateAsync(_s.AcademicAdvisor.AccountId,
            new CreateReferralRequest { CaseId = caseId, ToAccountId = _s.AcademicAdvisor2.AccountId, ReferralReason = "Specialist" }));
        await Assert.ThrowsAsync<ConflictException>(() => _host.Get<ICaseMessageService>().CreateAsync(_s.AcademicAdvisor.AccountId,
            new CreateCaseMessageRequest { CaseId = caseId, MessageText = "Hello" }));
        await Assert.ThrowsAsync<ConflictException>(() => _host.Get<ICaseMessageService>().CreateAsync(_s.Student.AccountId,
            new CreateCaseMessageRequest { CaseId = caseId, MessageText = "Hello" }));
        await Assert.ThrowsAsync<ForbiddenException>(() => _host.Get<IStudentDataService>().GetStudentDataAsync(_s.AcademicAdvisor.AccountId, _s.Student.AccountId, caseId, null));
        using var db = _host.FreshDb();
        Assert.Equal("pending", (await db.Cases.SingleAsync()).CurrentStage);
        Assert.Empty(db.Casemessages);
        Assert.Empty(db.Referrals);
    }

    [Fact(DisplayName = "UTCID08 N: the advisor can withdraw the case before the student answers -> closed, student notified, cannot be reopened")]
    public async Task UTCID08()
    {
        var caseId = await OutreachAsync();
        var r = await _sut.ChangeStageAsync(_s.AcademicAdvisor.AccountId, caseId, new CaseReq.ChangeCaseStageRequest { ToStage = "closed", Reason = "Opened by mistake" });
        Assert.Equal("closed", r.Status);
        using var db = _host.FreshDb();
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.Student.AccountId && n.Title == "An advisor withdrew a case"));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ReopenAsync(_s.AcademicAdvisor.AccountId, caseId, new CaseReq.ReopenCaseRequest { Reason = "x" }));
    }

    [Fact(DisplayName = "UTCID09 N: after accepting, the advisor works on the case as usual (contacted, message)")]
    public async Task UTCID09()
    {
        var caseId = await OutreachAsync();
        await _sut.AcceptAsync(_s.Student.AccountId, caseId, new CaseReq.AcceptCaseRequest());
        var r = await _sut.ChangeStageAsync(_s.AcademicAdvisor.AccountId, caseId, new CaseReq.ChangeCaseStageRequest { ToStage = "contacted", Reason = "Met in office hours" });
        Assert.Equal("contacted", r.CurrentStage);
        await _host.Get<ICaseMessageService>().CreateAsync(_s.AcademicAdvisor.AccountId, new CreateCaseMessageRequest { CaseId = caseId, MessageText = "Thanks for meeting" });
        using var db = _host.FreshDb();
        Assert.Equal(1, await db.Casemessages.CountAsync());
    }

    [Fact(DisplayName = "UTCID10 N: a student-requested pending case still goes through matching, not student acceptance")]
    public async Task UTCID10()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        var r = await _sut.AssignAsync(_s.ProgrammeHead.AccountId, c.CaseId, new CaseReq.AssignCaseRequest { AdvisorId = _s.AcademicAdvisor.AccountId });
        Assert.Equal("assigned", r.CurrentStage);
        var queue = await _sut.GetMatchingQueueAsync();
        Assert.Empty(queue);
    }
}
