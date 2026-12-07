using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using CaseReq = AdviseCare.Application.Contracts.Requests.Case;

namespace AdviseCare.Tests.Review;

// Function: CaseService.ChangeStageAsync follows State_1_Case (T-01)
public class CaseService_StageMachine : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly ICaseService _sut;

    public CaseService_StageMachine()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<ICaseService>();
    }

    public void Dispose() => _host.Dispose();

    [Theory(DisplayName = "UTCID01 N: the moves on the state machine are allowed")]
    [InlineData("assigned", "contacted")]
    [InlineData("contacted", "followUp")]
    [InlineData("referred", "followUp")]
    [InlineData("assigned", "closed")]
    [InlineData("contacted", "closed")]
    [InlineData("followUp", "closed")]
    public async Task UTCID01(string from, string to)
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, from);
        var r = await _sut.ChangeStageAsync(_s.AcademicAdvisor.AccountId, c.CaseId, new CaseReq.ChangeCaseStageRequest { ToStage = to, Reason = "Next step" });
        Assert.Equal(to, r.CurrentStage);
    }

    [Theory(DisplayName = "UTCID02 A: moves that are not on the state machine are refused and nothing is saved")]
    [InlineData("followUp", "contacted")]
    [InlineData("assigned", "followUp")]
    [InlineData("referred", "contacted")]
    [InlineData("referred", "closed")]
    public async Task UTCID02(string from, string to)
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, from);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ChangeStageAsync(_s.AcademicAdvisor.AccountId, c.CaseId, new CaseReq.ChangeCaseStageRequest { ToStage = to, Reason = "x" }));
        using var db = _host.FreshDb();
        Assert.Equal(from, (await db.Cases.SingleAsync()).CurrentStage);
        Assert.Empty(db.Casestagehistories);
    }
}

// Function: ErasureRequestService.ExecuteAsync (WF5 erasure, State_7; T-02 a held request can go ahead once the attribute is withdrawn everywhere)
public class ErasureRequestService_ExecuteAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IErasureRequestService _sut;
    private readonly IConsentService _consents;

    public ErasureRequestService_ExecuteAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IErasureRequestService>();
        _consents = _host.Get<IConsentService>();
    }

    public void Dispose() => _host.Dispose();

    private async Task<Guid> QueueAsync()
    {
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "6.5");
        var consent = _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa);
        await _consents.WithdrawAsync(_s.Student.AccountId, consent.ConsentId);
        using var db = _host.FreshDb();
        return (await db.Erasurerequests.SingleAsync()).ErasureRequestId;
    }

    [Fact(DisplayName = "UTCID01 N: executing destroys the key, clears the values, completes the request and notifies the student")]
    public async Task UTCID01()
    {
        var id = await QueueAsync();
        Assert.True(await _sut.ExecuteAsync(_s.Steward.AccountId, id));
        using var db = _host.FreshDb();
        var request = await db.Erasurerequests.Include(e => e.AttributeKey).SingleAsync();
        Assert.Equal("completed", request.Status);
        Assert.Equal(_s.Steward.AccountId, request.ExecutedBy);
        Assert.Equal("destroyed", request.AttributeKey.Status);
        Assert.Null(request.AttributeKey.WrappedKey);
        var row = await db.Studentdata.SingleAsync();
        Assert.Null(row.DataValue);
        Assert.NotNull(row.ErasedAt);
        Assert.True(await db.Notifications.AnyAsync(n => n.AccountId == _s.Student.AccountId && n.Title == "Your data has been erased"));
    }

    [Fact(DisplayName = "UTCID02 A: while the attribute is shared again the request is refused (409) and stays pending")]
    public async Task UTCID02()
    {
        var id = await QueueAsync();
        _s.AddConsent(_s.Student, _s.StatisticsPurpose, _s.Gpa);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ExecuteAsync(_s.Steward.AccountId, id));
        using var db = _host.FreshDb();
        Assert.Equal("pending", (await db.Erasurerequests.SingleAsync()).Status);
    }

    [Fact(DisplayName = "UTCID03 N: once the re-shared attribute is withdrawn again, the same request moves to the new withdrawal and can be executed")]
    public async Task UTCID03()
    {
        var id = await QueueAsync();
        var again = _s.AddConsent(_s.Student, _s.StatisticsPurpose, _s.Gpa);
        await _consents.WithdrawAsync(_s.Student.AccountId, again.ConsentId);
        using (var db = _host.FreshDb())
        {
            var request = await db.Erasurerequests.SingleAsync();
            Assert.Equal(id, request.ErasureRequestId);
            Assert.Equal(again.ConsentId, request.ConsentId);
        }
        Assert.True(await _sut.ExecuteAsync(_s.Steward.AccountId, id));
    }

    [Fact(DisplayName = "UTCID04 B: a completed request cannot be executed twice")]
    public async Task UTCID04()
    {
        var id = await QueueAsync();
        await _sut.ExecuteAsync(_s.Steward.AccountId, id);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ExecuteAsync(_s.Steward.AccountId, id));
    }
}
