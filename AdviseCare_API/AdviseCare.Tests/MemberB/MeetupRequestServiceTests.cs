using AdviseCare.Application.Contracts.Requests.MeetupRequest;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;
using AdviseCare.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AdviseCare.Tests.MemberB;

// Function: MeetupRequestService.CreateAsync (B8, booking a meet-up on a case)
public class MeetupRequestService_CreateAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IMeetupRequestService _sut;

    public MeetupRequestService_CreateAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IMeetupRequestService>();
    }

    public void Dispose() => _host.Dispose();

    private CreateMeetupRequestRequest Request(Case c, DateOnly date, string start = "09:00", int duration = 30, string location = "Library", string reason = "Review my study plan") =>
        new() { CaseId = c.CaseId, MeetupDate = date, StartTime = start, DurationMinutes = duration, Location = location, Reason = reason, Room = "  " };

    [Fact(DisplayName = "UTCID01 N: student books 09:00-09:30 on a weekday for a contacted case -> pending request awaiting the advisor")]
    public async Task UTCID01()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        var monday = Dates.NextMonday();

        var r = await _sut.CreateAsync(_s.Student.AccountId, Request(c, monday));

        Assert.Equal("pending", r.Status);
        Assert.Equal(_s.AcademicAdvisor.AccountId, r.AwaitingResponseFrom);
        Assert.Equal(Dates.VnToUtc(monday, 9, 0), r.ProposedStartAt);
        Assert.Equal("09:30", r.LocalEndTime);
        Assert.Null(r.Room); // blank room is stored as no room
        using var db = _host.FreshDb();
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.AccountId == _s.AcademicAdvisor.AccountId && n.Title == "New meet-up request"));
    }

    [Fact(DisplayName = "UTCID02 B: a slot that ends exactly at 11:30 (11:15 + 15 min) is accepted")]
    public async Task UTCID02()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "followUp");
        var r = await _sut.CreateAsync(_s.AcademicAdvisor.AccountId, Request(c, Dates.NextMonday(), "11:15", 15));
        Assert.Equal("11:30", r.LocalEndTime);
        Assert.Equal(_s.Student.AccountId, r.AwaitingResponseFrom);
    }

    [Fact(DisplayName = "UTCID03 B: a slot that runs past 11:30 (11:15 + 30 min) is refused")]
    public async Task UTCID03()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        var ex = await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.Student.AccountId, Request(c, Dates.NextMonday(), "11:15", 30)));
        Assert.Contains("08:30-11:30 or 13:30-18:00", ex.Message);
    }

    [Fact(DisplayName = "UTCID04 A: a Saturday is refused")]
    public async Task UTCID04()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        var saturday = Dates.NextMonday().AddDays(5);
        var ex = await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.Student.AccountId, Request(c, saturday)));
        Assert.Contains("Monday to Friday", ex.Message);
    }

    [Fact(DisplayName = "UTCID05 A: a start time off the 15-minute step (09:10) is refused")]
    public async Task UTCID05()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.Student.AccountId, Request(c, Dates.NextMonday(), "09:10")));
    }

    [Fact(DisplayName = "UTCID06 A: a case still in stage assigned cannot book a meet-up")]
    public async Task UTCID06()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "assigned");
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateAsync(_s.Student.AccountId, Request(c, Dates.NextMonday())));
    }

    [Fact(DisplayName = "UTCID07 A: a second pending request on the same case is refused")]
    public async Task UTCID07()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        await _sut.CreateAsync(_s.Student.AccountId, Request(c, Dates.NextMonday()));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateAsync(_s.Student.AccountId, Request(c, Dates.NextMonday(), "14:00")));
    }

    [Fact(DisplayName = "UTCID08 A: a time overlapping the advisor's scheduled meet-up of another case is refused")]
    public async Task UTCID08()
    {
        var other = _s.AddCase(_s.Student2, _s.AcademicCategory, _s.AcademicAdvisor, "followUp");
        var monday = Dates.NextMonday();
        var otherRequest = new Meetuprequest
        {
            MeetupRequestId = Guid.NewGuid(), AdvisorId = _s.AcademicAdvisor.AccountId, CaseId = other.CaseId, ProposedBy = _s.Student2.AccountId, RequestedBy = _s.Student2.AccountId,
            Location = "Room A", Reason = "x", DurationMinutes = 60, CreatedAt = DateTime.UtcNow, ProposedStartAt = Dates.VnToUtc(monday, 9, 0), Status = "accepted"
        };
        _host.Db.Meetuprequests.Add(otherRequest);
        _host.Db.Meetupschedules.Add(new Meetupschedule { MeetupScheduleId = Guid.NewGuid(), MeetupRequestId = otherRequest.MeetupRequestId, Location = "Room A", DurationMinutes = 60, CreatedAt = DateTime.UtcNow, ScheduledStartAt = Dates.VnToUtc(monday, 9, 0), Status = "scheduled" });
        await _host.Db.SaveChangesAsync();
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");

        var ex = await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateAsync(_s.Student.AccountId, Request(c, monday, "09:30", 30)));
        Assert.Contains("advisor already has a meet-up", ex.Message);
    }

    [Fact(DisplayName = "UTCID09 A: an advisor who is not on the case is refused")]
    public async Task UTCID09()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        await Assert.ThrowsAnyAsync<AppException>(() => _sut.CreateAsync(_s.AcademicAdvisor2.AccountId, Request(c, Dates.NextMonday())));
        using var db = _host.FreshDb();
        Assert.Equal(0, await db.Meetuprequests.CountAsync());
    }

    [Fact(DisplayName = "UTCID10 A: a blank reason is refused")]
    public async Task UTCID10()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "contacted");
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.Student.AccountId, Request(c, Dates.NextMonday(), reason: "   ")));
    }
}

// Function: MeetupRequestService.AcceptAsync
public class MeetupRequestService_AcceptAsync : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IMeetupRequestService _sut;

    public MeetupRequestService_AcceptAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IMeetupRequestService>();
    }

    public void Dispose() => _host.Dispose();

    private async Task<(Case Case, Guid RequestId)> PendingRequestAsync(string stage = "contacted")
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, stage);
        var r = await _sut.CreateAsync(_s.Student.AccountId, new CreateMeetupRequestRequest
        {
            CaseId = c.CaseId, MeetupDate = Dates.NextMonday(), StartTime = "14:00", DurationMinutes = 45, Location = "Library", Reason = "Plan"
        });
        return (c, r.MeetupRequestId);
    }

    [Fact(DisplayName = "UTCID01 N: advisor accepts the student's request -> meet-up scheduled and case moves contacted -> followUp with a history row")]
    public async Task UTCID01()
    {
        var (c, id) = await PendingRequestAsync();

        var r = await _sut.AcceptAsync(_s.AcademicAdvisor.AccountId, id);

        Assert.Equal("accepted", r.Status);
        using var db = _host.FreshDb();
        var schedule = await db.Meetupschedules.SingleAsync(s => s.MeetupRequestId == id);
        Assert.Equal("scheduled", schedule.Status);
        Assert.Equal(45, schedule.DurationMinutes);
        Assert.Equal("followUp", (await db.Cases.SingleAsync(x => x.CaseId == c.CaseId)).CurrentStage);
        Assert.True(await db.Casestagehistories.AnyAsync(h => h.CaseId == c.CaseId && h.FromStage == "contacted" && h.ToStage == "followUp"));
    }

    [Fact(DisplayName = "UTCID02 N: accepting on a case already in followUp keeps the stage and adds no history row")]
    public async Task UTCID02()
    {
        var (c, id) = await PendingRequestAsync("followUp");
        await _sut.AcceptAsync(_s.AcademicAdvisor.AccountId, id);
        using var db = _host.FreshDb();
        Assert.Equal("followUp", (await db.Cases.SingleAsync(x => x.CaseId == c.CaseId)).CurrentStage);
        Assert.False(await db.Casestagehistories.AnyAsync(h => h.CaseId == c.CaseId));
    }

    [Fact(DisplayName = "UTCID03 A: the side that proposed the date cannot accept its own request")]
    public async Task UTCID03()
    {
        var (_, id) = await PendingRequestAsync();
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.AcceptAsync(_s.Student.AccountId, id));
    }

    [Fact(DisplayName = "UTCID04 A: a request that is already accepted cannot be accepted again")]
    public async Task UTCID04()
    {
        var (_, id) = await PendingRequestAsync();
        await _sut.AcceptAsync(_s.AcademicAdvisor.AccountId, id);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.AcceptAsync(_s.AcademicAdvisor.AccountId, id));
    }

    [Fact(DisplayName = "UTCID05 B: a request whose proposed time has already passed cannot be accepted")]
    public async Task UTCID05()
    {
        var (_, id) = await PendingRequestAsync();
        var req = await _host.Db.Meetuprequests.SingleAsync(r => r.MeetupRequestId == id);
        req.ProposedStartAt = DateTime.UtcNow.AddMinutes(-1);
        await _host.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<ConflictException>(() => _sut.AcceptAsync(_s.AcademicAdvisor.AccountId, id));
    }

    [Fact(DisplayName = "UTCID06 A: an unknown request id is reported as not found")]
    public async Task UTCID06()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.AcceptAsync(_s.AcademicAdvisor.AccountId, Guid.NewGuid()));
    }
}
