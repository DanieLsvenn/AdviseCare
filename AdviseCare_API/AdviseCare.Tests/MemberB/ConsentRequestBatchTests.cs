using AdviseCare.Application.Contracts.Requests.ConsentRequest;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AdviseCare.Tests.MemberB;

// Function: ConsentRequestService.CreateBatchAsync (one request for several data attributes)
public class ConsentRequestService_CreateBatchAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IConsentRequestService _sut;

    public ConsentRequestService_CreateBatchAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IConsentRequestService>();
    }

    public void Dispose() => _host.Dispose();

    private CreateConsentRequestBatchRequest Batch(params Guid[] attributeIds) => new()
    {
        StudentId = _s.Student.AccountId,
        ConsentPurposeId = _s.Purpose.ConsentPurposeId,
        DataAttributeIds = attributeIds.ToList(),
        PurposeStated = "  To review your study results  "
    };

    [Fact(DisplayName = "UTCID01 N: two attributes -> two pending requests with the same reason and time, one student notification")]
    public async Task UTCID01()
    {
        var result = await _sut.CreateBatchAsync(_s.AcademicAdvisor.AccountId, Batch(_s.Gpa.DataAttributeId, _s.Attendance.DataAttributeId));

        Assert.Equal(2, result.Created.Count);
        Assert.Empty(result.SkippedAttributeNames);
        using var db = _host.FreshDb();
        var rows = await db.Consentrequests.Where(r => r.StudentId == _s.Student.AccountId).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal("pending", r.Status));
        Assert.All(rows, r => Assert.Equal("To review your study results", r.PurposeStated));
        Assert.Single(rows.Select(r => r.RequestedAt).Distinct());
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.AccountId == _s.Student.AccountId));
    }

    [Fact(DisplayName = "UTCID02 N: an attribute already shared is skipped and named, the rest is requested")]
    public async Task UTCID02()
    {
        _s.AddConsent(_s.Student, _s.Purpose, _s.Gpa);

        var result = await _sut.CreateBatchAsync(_s.AcademicAdvisor.AccountId, Batch(_s.Gpa.DataAttributeId, _s.Attendance.DataAttributeId));

        Assert.Single(result.Created);
        Assert.Equal(_s.Attendance.DataAttributeId, result.Created[0].DataAttributeId);
        Assert.Equal(new[] { _s.Gpa.AttributeName }, result.SkippedAttributeNames);
    }

    [Fact(DisplayName = "UTCID03 A: every attribute already requested -> refused, nothing new saved")]
    public async Task UTCID03()
    {
        await _sut.CreateBatchAsync(_s.AcademicAdvisor.AccountId, Batch(_s.Gpa.DataAttributeId));

        await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.CreateBatchAsync(_s.AcademicAdvisor.AccountId, Batch(_s.Gpa.DataAttributeId)));
        using var db = _host.FreshDb();
        Assert.Equal(1, await db.Consentrequests.CountAsync());
    }

    [Fact(DisplayName = "UTCID04 A: an archived attribute in the list refuses the whole batch")]
    public async Task UTCID04()
    {
        await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.CreateBatchAsync(_s.AcademicAdvisor.AccountId, Batch(_s.Gpa.DataAttributeId, _s.ArchivedAttribute.DataAttributeId)));
        using var db = _host.FreshDb();
        Assert.Equal(0, await db.Consentrequests.CountAsync());
    }

    [Fact(DisplayName = "UTCID05 A: an advisor whose role has no policy for the purpose is refused")]
    public async Task UTCID05()
    {
        await Assert.ThrowsAsync<ValidationException>(() =>
            _sut.CreateBatchAsync(_s.WellbeingAdvisor.AccountId, Batch(_s.Gpa.DataAttributeId)));
    }
}

// Function: ConsentRequestService.RespondAsync (the student shares some items and declines the others)
public class ConsentRequestService_RespondAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IConsentRequestService _sut;

    public ConsentRequestService_RespondAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IConsentRequestService>();
    }

    public void Dispose() => _host.Dispose();

    private async Task<(Guid gpa, Guid attendance)> SendAsync()
    {
        var result = await _sut.CreateBatchAsync(_s.AcademicAdvisor.AccountId, new CreateConsentRequestBatchRequest
        {
            StudentId = _s.Student.AccountId,
            ConsentPurposeId = _s.Purpose.ConsentPurposeId,
            DataAttributeIds = new() { _s.Gpa.DataAttributeId, _s.Attendance.DataAttributeId },
            PurposeStated = "To review your study results"
        });
        return (result.Created.First(r => r.DataAttributeId == _s.Gpa.DataAttributeId).ConsentRequestId,
            result.Created.First(r => r.DataAttributeId == _s.Attendance.DataAttributeId).ConsentRequestId);
    }

    [Fact(DisplayName = "UTCID01 N: grant one, deny the other -> one consent, statuses set, one advisor notification")]
    public async Task UTCID01()
    {
        var (gpa, attendance) = await SendAsync();

        var result = await _sut.RespondAsync(_s.Student.AccountId, new RespondConsentRequestsRequest
        {
            Decisions = new() { new() { ConsentRequestId = gpa, Grant = true }, new() { ConsentRequestId = attendance, Grant = false } }
        });

        Assert.Equal(1, result.GrantedCount);
        Assert.Equal(1, result.DeniedCount);
        using var db = _host.FreshDb();
        Assert.Equal("granted", (await db.Consentrequests.FindAsync(gpa))!.Status);
        Assert.Equal("denied", (await db.Consentrequests.FindAsync(attendance))!.Status);
        Assert.True(await db.Consents.AnyAsync(c => c.StudentId == _s.Student.AccountId && c.DataAttributeId == _s.Gpa.DataAttributeId && c.Status == "granted"));
        Assert.False(await db.Consents.AnyAsync(c => c.StudentId == _s.Student.AccountId && c.DataAttributeId == _s.Attendance.DataAttributeId));
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.AccountId == _s.AcademicAdvisor.AccountId));
    }

    [Fact(DisplayName = "UTCID02 A: another student cannot answer the requests")]
    public async Task UTCID02()
    {
        var (gpa, _) = await SendAsync();

        await Assert.ThrowsAsync<NotFoundException>(() => _sut.RespondAsync(_s.Student2.AccountId, new RespondConsentRequestsRequest
        {
            Decisions = new() { new() { ConsentRequestId = gpa, Grant = true } }
        }));
    }

    [Fact(DisplayName = "UTCID03 A: answering an already answered request is refused")]
    public async Task UTCID03()
    {
        var (gpa, _) = await SendAsync();
        await _sut.RespondAsync(_s.Student.AccountId, new RespondConsentRequestsRequest { Decisions = new() { new() { ConsentRequestId = gpa, Grant = false } } });

        await Assert.ThrowsAsync<ConflictException>(() => _sut.RespondAsync(_s.Student.AccountId, new RespondConsentRequestsRequest
        {
            Decisions = new() { new() { ConsentRequestId = gpa, Grant = true } }
        }));
    }
}
