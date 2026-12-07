using AdviseCare.Application.Contracts.Requests.Indicator;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AdviseCare.Tests.Review;

// Function: IndicatorService (UC-61 Manage Early-Support Indicators, BR-33; State_9_Indicator draft -> active -> archived)
public class IndicatorServiceTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IIndicatorService _sut;

    public IndicatorServiceTests()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IIndicatorService>();
    }

    public void Dispose() => _host.Dispose();

    private CreateIndicatorRequest GpaBelow(string threshold = "5", string name = "GPA below 5", string op = "lessThan") => new()
    {
        IndicatorName = name, Description = "Term GPA under the pass line", DataAttributeId = _s.Gpa.DataAttributeId,
        ComparisonOperator = op, ThresholdValue = threshold, Severity = "high", Priority = "high", SupportCategoryId = _s.AcademicCategory.SupportCategoryId
    };

    [Fact(DisplayName = "UTCID01 N: a new indicator is saved as a draft and raises no flag")]
    public async Task UTCID01()
    {
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "3.2");
        var r = await _sut.CreateAsync(_s.Steward.AccountId, GpaBelow());
        Assert.Equal("draft", r.Status);
        Assert.Null(r.RaisedCount);
        using var db = _host.FreshDb();
        Assert.Equal("draft", (await db.Indicators.SingleAsync()).Status);
        Assert.Empty(db.Indicatorflags);
    }

    [Fact(DisplayName = "UTCID02 N: activating a draft runs the check at once and flags the student under the threshold")]
    public async Task UTCID02()
    {
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "3.2");
        await _s.AddStudentValueAsync(_s.Student2, _s.Gpa, "8.1");
        var draft = await _sut.CreateAsync(_s.Steward.AccountId, GpaBelow());
        var r = await _sut.ActivateAsync(_s.Steward.AccountId, draft.IndicatorId);
        Assert.Equal("active", r.Status);
        Assert.Equal(1, r.RaisedCount);
        Assert.Equal(1, r.OpenFlagCount);
        using var db = _host.FreshDb();
        var flag = await db.Indicatorflags.SingleAsync();
        Assert.Equal(_s.Student.AccountId, flag.StudentId);
        Assert.Equal("open", flag.Status);
    }

    [Fact(DisplayName = "UTCID03 N: changing an active rule re-runs the check (raising the threshold flags one more student)")]
    public async Task UTCID03()
    {
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "3.2");
        await _s.AddStudentValueAsync(_s.Student2, _s.Gpa, "6.0");
        var draft = await _sut.CreateAsync(_s.Steward.AccountId, GpaBelow());
        await _sut.ActivateAsync(_s.Steward.AccountId, draft.IndicatorId);
        var update = GpaBelow("7");
        var r = await _sut.UpdateAsync(_s.Steward.AccountId, draft.IndicatorId, new UpdateIndicatorRequest
        {
            IndicatorName = update.IndicatorName, Description = update.Description, DataAttributeId = update.DataAttributeId, ComparisonOperator = update.ComparisonOperator,
            ThresholdValue = update.ThresholdValue, Severity = update.Severity, Priority = update.Priority, SupportCategoryId = update.SupportCategoryId
        });
        Assert.Equal(1, r.RaisedCount);
        Assert.Equal(2, r.OpenFlagCount);
    }

    [Fact(DisplayName = "UTCID04 N: archiving keeps the flags already raised and the rule raises no new ones")]
    public async Task UTCID04()
    {
        await _s.AddStudentValueAsync(_s.Student, _s.Gpa, "3.2");
        var draft = await _sut.CreateAsync(_s.Steward.AccountId, GpaBelow());
        await _sut.ActivateAsync(_s.Steward.AccountId, draft.IndicatorId);
        var r = await _sut.ArchiveAsync(_s.Steward.AccountId, draft.IndicatorId);
        Assert.Equal("archived", r.Status);
        await _s.AddStudentValueAsync(_s.Student2, _s.Gpa, "2.0");
        await _host.Get<IIndicatorFlagService>().CheckAsync(_s.Steward.AccountId);
        using var db = _host.FreshDb();
        var flag = await db.Indicatorflags.SingleAsync();
        Assert.Equal(_s.Student.AccountId, flag.StudentId);
    }

    [Fact(DisplayName = "UTCID05 A: a threshold that does not fit the numeric attribute is refused (MSG-69) and nothing is saved")]
    public async Task UTCID05()
    {
        var e = await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.Steward.AccountId, GpaBelow("five")));
        Assert.Contains("does not fit the numeric data attribute", e.Message);
        using var db = _host.FreshDb();
        Assert.Empty(db.Indicators);
    }

    [Fact(DisplayName = "UTCID06 A: a duplicate name is refused")]
    public async Task UTCID06()
    {
        await _sut.CreateAsync(_s.Steward.AccountId, GpaBelow());
        await Assert.ThrowsAsync<ConflictException>(() => _sut.CreateAsync(_s.Steward.AccountId, GpaBelow("4")));
    }

    [Fact(DisplayName = "UTCID07 A: an archived data attribute cannot be watched")]
    public async Task UTCID07()
    {
        var request = GpaBelow();
        request.DataAttributeId = _s.ArchivedAttribute.DataAttributeId;
        request.ComparisonOperator = "equal";
        request.ThresholdValue = "true";
        await Assert.ThrowsAsync<ValidationException>(() => _sut.CreateAsync(_s.Steward.AccountId, request));
    }

    [Fact(DisplayName = "UTCID08 B: only a draft can be activated, and an archived rule can be neither changed nor archived again")]
    public async Task UTCID08()
    {
        var draft = await _sut.CreateAsync(_s.Steward.AccountId, GpaBelow());
        await _sut.ActivateAsync(_s.Steward.AccountId, draft.IndicatorId);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ActivateAsync(_s.Steward.AccountId, draft.IndicatorId));
        await _sut.ArchiveAsync(_s.Steward.AccountId, draft.IndicatorId);
        await Assert.ThrowsAsync<ConflictException>(() => _sut.ArchiveAsync(_s.Steward.AccountId, draft.IndicatorId));
        await Assert.ThrowsAsync<ConflictException>(() => _sut.UpdateAsync(_s.Steward.AccountId, draft.IndicatorId, new UpdateIndicatorRequest
        {
            IndicatorName = "x", DataAttributeId = _s.Gpa.DataAttributeId, ComparisonOperator = "lessThan", ThresholdValue = "5",
            Severity = "high", Priority = "high", SupportCategoryId = _s.AcademicCategory.SupportCategoryId
        }));
    }

    [Fact(DisplayName = "UTCID09 N: search filters by status")]
    public async Task UTCID09()
    {
        var a = await _sut.CreateAsync(_s.Steward.AccountId, GpaBelow());
        await _sut.CreateAsync(_s.Steward.AccountId, GpaBelow("50", "Low attendance"));
        await _sut.ActivateAsync(_s.Steward.AccountId, a.IndicatorId);
        var active = await _sut.SearchAsync(new SearchIndicatorRequest { Status = "active" });
        Assert.Equal("GPA below 5", Assert.Single(active).IndicatorName);
        Assert.Equal(2, (await _sut.GetAll()).Count);
    }
}
