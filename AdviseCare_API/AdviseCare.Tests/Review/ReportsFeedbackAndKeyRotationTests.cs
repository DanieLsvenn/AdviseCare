using System.ComponentModel.DataAnnotations;
using System.Text;
using AdviseCare.Application.Contracts.Requests.CaseFeedback;
using AdviseCare.Application.Contracts.Requests.Report;
using AdviseCare.Application.DTOs;
using AdviseCare.Application.Exceptions;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;
using AdviseCare.Tests.Infrastructure;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using ValidationException = AdviseCare.Application.Exceptions.ValidationException;

namespace AdviseCare.Tests.Review;

// Shared set-up: cases with fixed opening and closing dates, so report rows can be checked by value
internal static class ReportFixture
{
    public static readonly DateTime From = new(2026, 11, 1);
    public static readonly DateTime To = new(2026, 11, 30);

    public static Case CaseOn(TestHost host, Seed s, Account advisor, DateTime openedAt, DateTime? closedAt = null, Account? student = null, Supportcategory? category = null)
    {
        var c = s.AddCase(student ?? s.Student, category ?? s.AcademicCategory, advisor, closedAt == null ? "contacted" : "closed", closedAt == null ? "open" : "closed");
        c.OpenedAt = openedAt;
        c.ClosedAt = closedAt;
        host.Db.SaveChanges();
        return c;
    }

    public static void Rate(TestHost host, Case c, Account advisor, int rating)
    {
        host.Db.Casefeedbacks.Add(new Casefeedback
        {
            CaseFeedbackId = Guid.NewGuid(), CaseId = c.CaseId, AdvisorId = advisor.AccountId, CreatedBy = c.StudentId, CreatedAt = DateTime.UtcNow, Rating = rating
        });
        host.Db.SaveChanges();
    }
}

// Function: ReportService (UC-55 to UC-58, WF6 case report and caseload/closure report, view and export)
public class Report_CaseAndCaseloadReports : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IReportService _reports;

    public Report_CaseAndCaseloadReports()
    {
        _s = Seed.Build(_host);
        _reports = _host.Get<IReportService>();
    }

    public void Dispose() => _host.Dispose();

    [Fact(DisplayName = "UTCID01 N: the case report lists only cases opened in the range, both dates inclusive, oldest first")]
    public async Task UTCID01()
    {
        var first = ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor, new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc));
        var last = ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor, new DateTime(2026, 11, 30, 23, 59, 0, DateTimeKind.Utc));
        ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor, new DateTime(2026, 10, 31, 23, 59, 0, DateTimeKind.Utc));
        ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));

        var rows = await _reports.GetCaseReportAsync(new GetCaseReportRequest { From = ReportFixture.From, To = ReportFixture.To });

        Assert.Equal(new[] { first.CaseId, last.CaseId }, rows.Select(r => r.CaseId));
        Assert.Equal("SE180001", rows[0].StudentCode);
        Assert.Equal("Nguyen Thi Lan", rows[0].AdvisorFullName);
    }

    [Fact(DisplayName = "UTCID02 N: days to close is shown for closed cases only, rounded to 2 decimals")]
    public async Task UTCID02()
    {
        var opened = new DateTime(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc);
        ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor, opened, opened.AddDays(4).AddHours(12));
        ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor, opened.AddDays(1));

        var rows = await _reports.GetCaseReportAsync(new GetCaseReportRequest { From = ReportFixture.From, To = ReportFixture.To });

        Assert.Equal(4.5, rows[0].DaysToClose);
        Assert.Null(rows[1].DaysToClose);
    }

    [Fact(DisplayName = "UTCID03 N: the advisor, support type and status filters narrow the case report")]
    public async Task UTCID03()
    {
        var day = new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Utc);
        var mine = ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor, day, day.AddDays(2));
        ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor2, day);
        ReportFixture.CaseOn(_host, _s, _s.WellbeingAdvisor, day, category: _s.WellbeingCategory);

        var byAdvisor = await _reports.GetCaseReportAsync(new GetCaseReportRequest { From = ReportFixture.From, To = ReportFixture.To, AdvisorId = _s.AcademicAdvisor.AccountId });
        var byType = await _reports.GetCaseReportAsync(new GetCaseReportRequest { From = ReportFixture.From, To = ReportFixture.To, SupportType = "wellbeing" });
        var closed = await _reports.GetCaseReportAsync(new GetCaseReportRequest { From = ReportFixture.From, To = ReportFixture.To, Status = "closed" });

        Assert.Equal(mine.CaseId, Assert.Single(byAdvisor).CaseId);
        Assert.Equal("wellbeing", Assert.Single(byType).SupportType);
        Assert.Equal(mine.CaseId, Assert.Single(closed).CaseId);
    }

    [Fact(DisplayName = "UTCID04 A: a to date before the from date is refused")]
    public async Task UTCID04()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            _reports.GetCaseReportAsync(new GetCaseReportRequest { From = ReportFixture.To, To = ReportFixture.From }));
        Assert.Contains("must not be before", ex.Message);
    }

    [Fact(DisplayName = "UTCID05 A: a missing date is refused by the request validation and by the service")]
    public async Task UTCID05()
    {
        var request = new GetCaseReportRequest { From = ReportFixture.From };
        var errors = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), errors, true));
        Assert.Contains(errors, e => e.ErrorMessage == "To date is required.");
        await Assert.ThrowsAsync<ValidationException>(() => _reports.GetCaseReportAsync(request));
    }

    [Fact(DisplayName = "UTCID06 N: the csv export has a UTF-8 BOM, a header row, one row per case, quotes values with commas and logs the export")]
    public async Task UTCID06()
    {
        var day = new DateTime(2026, 11, 5, 9, 30, 0, DateTimeKind.Utc);
        var c = ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor, day, day.AddDays(2));
        _s.AcademicAdvisor.FullName = "Nguyen, Thi Lan";
        _host.Db.SaveChanges();

        var file = await _reports.ExportCaseReportAsync(_s.ProgrammeHead.AccountId,
            new ExportCaseReportRequest { From = ReportFixture.From, To = ReportFixture.To, Format = "csv" });

        Assert.Equal("text/csv", file.ContentType);
        Assert.Equal("cases_20261101_20261130.csv", file.FileName);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, file.Content.Take(3));
        var lines = Encoding.UTF8.GetString(file.Content, 3, file.Content.Length - 3).TrimEnd().Split(Environment.NewLine);
        Assert.Equal(2, lines.Length);
        Assert.StartsWith("Opened at (UTC),Closed at (UTC),Student,Student code,Advisor", lines[0]);
        Assert.StartsWith("2026-11-05 09:30,2026-11-07 09:30,Nguyen Van An,SE180001,\"Nguyen, Thi Lan\",academic", lines[1]);
        Assert.EndsWith(",closed,2", lines[1]);

        var log = Assert.Single(_host.FreshDb().Activitylogs.Where(l => l.ActivityType == "reportExported"));
        Assert.Equal(_s.ProgrammeHead.AccountId, log.AccountId);
        Assert.Contains("1 cases, 2026-11-01 to 2026-11-30", log.ActivityDetail);
        Assert.NotNull(c);
    }

    [Fact(DisplayName = "UTCID07 N: the xlsx export opens in Excel with a header row and one row per case")]
    public async Task UTCID07()
    {
        var day = new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc);
        ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor, day);
        ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor2, day.AddDays(1));

        var file = await _reports.ExportCaseReportAsync(_s.ProgrammeHead.AccountId,
            new ExportCaseReportRequest { From = ReportFixture.From, To = ReportFixture.To, Format = "xlsx" });

        Assert.Equal("cases_20261101_20261130.xlsx", file.FileName);
        using var book = new XLWorkbook(new MemoryStream(file.Content));
        var sheet = book.Worksheet("Cases");
        Assert.Equal("Opened at (UTC)", sheet.Cell(1, 1).GetString());
        Assert.Equal(3, sheet.LastRowUsed()!.RowNumber());
        Assert.Equal("Do Van Minh", sheet.Cell(3, 5).GetString());
    }

    [Fact(DisplayName = "UTCID08 N: the pdf export of the caseload report is a PDF file")]
    public async Task UTCID08()
    {
        ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor, new DateTime(2026, 11, 5, 0, 0, 0, DateTimeKind.Utc));

        var file = await _reports.ExportCaseloadClosureReportAsync(_s.ProgrammeHead.AccountId,
            new ExportCaseloadClosureReportRequest { From = ReportFixture.From, To = ReportFixture.To, Format = "pdf" });

        Assert.Equal("application/pdf", file.ContentType);
        Assert.Equal("caseload_closure_20261101_20261130.pdf", file.FileName);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(file.Content, 0, 4));
    }

    [Fact(DisplayName = "UTCID09 N: the caseload report counts open and closed cases per advisor, averages closing days and ratings, busiest first")]
    public async Task UTCID09()
    {
        var day = new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Utc);
        var c1 = ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor, day, day.AddDays(2));
        var c2 = ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor, day, day.AddDays(5));
        ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor, day);
        ReportFixture.CaseOn(_host, _s, _s.AcademicAdvisor2, day);
        ReportFixture.Rate(_host, c1, _s.AcademicAdvisor, 5);
        ReportFixture.Rate(_host, c2, _s.AcademicAdvisor, 4);

        var rows = await _reports.GetCaseloadClosureReportAsync(new GetCaseloadClosureReportRequest { From = ReportFixture.From, To = ReportFixture.To });

        Assert.Equal(2, rows.Count);
        var lan = rows[0];
        Assert.Equal(_s.AcademicAdvisor.AccountId, lan.AdvisorId);
        Assert.Equal(3, lan.TotalCases);
        Assert.Equal(2, lan.ClosedCases);
        Assert.Equal(1, lan.OpenCases);
        Assert.Equal(3.5, lan.AverageDaysToClose);
        Assert.Equal(4.5, lan.AverageRating);
        Assert.Equal(2, lan.RatingCount);
        var minh = rows[1];
        Assert.Null(minh.AverageDaysToClose);
        Assert.Null(minh.AverageRating);
        Assert.Equal(0, minh.RatingCount);
    }

    [Fact(DisplayName = "UTCID10 B: a case with no advisor yet (pending) is left out of the caseload report")]
    public async Task UTCID10()
    {
        var pending = _s.AddCase(_s.Student, _s.AcademicCategory, null, "pending");
        pending.OpenedAt = new DateTime(2026, 11, 3, 0, 0, 0, DateTimeKind.Utc);
        _host.Db.SaveChanges();

        var rows = await _reports.GetCaseloadClosureReportAsync(new GetCaseloadClosureReportRequest { From = ReportFixture.From, To = ReportFixture.To });

        Assert.Empty(rows);
    }

    [Fact(DisplayName = "UTCID11 A: an export format other than xlsx, csv or pdf is refused by the request validation")]
    public void UTCID11()
    {
        var request = new ExportCaseReportRequest { From = ReportFixture.From, To = ReportFixture.To, Format = "docx" };
        var errors = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), errors, true));
        Assert.Contains(errors, e => e.ErrorMessage == "Format must be xlsx, csv or pdf.");
    }
}

// Function: CaseFeedbackService (UC-60 rate a closed case, and the advisor's feedback summary)
public class CaseFeedback_RateClosedCase : IDisposable
{
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly ICaseFeedbackService _feedback;

    public CaseFeedback_RateClosedCase()
    {
        _s = Seed.Build(_host);
        _feedback = _host.Get<ICaseFeedbackService>();
    }

    public void Dispose() => _host.Dispose();

    private Case ClosedCase(Account? advisor = null) =>
        _s.AddCase(_s.Student, _s.AcademicCategory, advisor ?? _s.AcademicAdvisor, "closed", "closed");

    [Fact(DisplayName = "UTCID01 N: the student rates a closed case; the rating is saved for the advisor, logged, and the advisor is notified")]
    public async Task UTCID01()
    {
        var c = ClosedCase();

        var r = await _feedback.CreateAsync(_s.Student.AccountId, new CreateCaseFeedbackRequest { CaseId = c.CaseId, Rating = 4, Comment = "  Very helpful  " });

        Assert.Equal(4, r.Rating);
        Assert.Equal("Very helpful", r.Comment);
        Assert.Equal(_s.AcademicAdvisor.AccountId, r.AdvisorId);
        var db = _host.FreshDb();
        var saved = Assert.Single(db.Casefeedbacks);
        Assert.Equal(c.CaseId, saved.CaseId);
        Assert.Single(db.Activitylogs.Where(l => l.ActivityType == "caseFeedbackGiven" && l.AccountId == _s.Student.AccountId));
        var note = Assert.Single(db.Notifications.Where(n => n.AccountId == _s.AcademicAdvisor.AccountId));
        Assert.Contains("4/5", note.Message);
    }

    [Fact(DisplayName = "UTCID02 A: a case that is not closed cannot be rated")]
    public async Task UTCID02()
    {
        var c = _s.AddCase(_s.Student, _s.AcademicCategory, _s.AcademicAdvisor, "followUp");
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            _feedback.CreateAsync(_s.Student.AccountId, new CreateCaseFeedbackRequest { CaseId = c.CaseId, Rating = 5 }));
        Assert.Equal("A case can be rated once it is closed.", ex.Message);
    }

    [Fact(DisplayName = "UTCID03 A: a student cannot rate another student's case (shown as not found)")]
    public async Task UTCID03()
    {
        var c = ClosedCase();
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _feedback.CreateAsync(_s.Student2.AccountId, new CreateCaseFeedbackRequest { CaseId = c.CaseId, Rating = 5 }));
    }

    [Fact(DisplayName = "UTCID04 A: a case can be rated only once")]
    public async Task UTCID04()
    {
        var c = ClosedCase();
        await _feedback.CreateAsync(_s.Student.AccountId, new CreateCaseFeedbackRequest { CaseId = c.CaseId, Rating = 3 });
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            _feedback.CreateAsync(_s.Student.AccountId, new CreateCaseFeedbackRequest { CaseId = c.CaseId, Rating = 5 }));
        Assert.Equal("You have already rated this case.", ex.Message);
    }

    [Fact(DisplayName = "UTCID05 A: a case answered by AdviseCare AI cannot be rated")]
    public async Task UTCID05()
    {
        var c = ClosedCase(_s.AiAccount);
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            _feedback.CreateAsync(_s.Student.AccountId, new CreateCaseFeedbackRequest { CaseId = c.CaseId, Rating = 5 }));
        Assert.Equal("A case answered by AdviseCare AI cannot be rated.", ex.Message);
    }

    [Theory(DisplayName = "UTCID06 B: a rating outside 1 to 5 is refused by the request validation")]
    [InlineData(0)]
    [InlineData(6)]
    public void UTCID06(int rating)
    {
        var request = new CreateCaseFeedbackRequest { CaseId = Guid.NewGuid(), Rating = rating };
        var errors = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), errors, true));
        Assert.Contains(errors, e => e.ErrorMessage == "Rating must be between 1 and 5.");
    }

    [Fact(DisplayName = "UTCID07 N: the advisor summary averages the advisor's ratings to 2 decimals; no ratings gives no average")]
    public async Task UTCID07()
    {
        foreach (var rating in new[] { 5, 4, 4 })
            await _feedback.CreateAsync(_s.Student.AccountId, new CreateCaseFeedbackRequest { CaseId = ClosedCase().CaseId, Rating = rating });

        var lan = await _feedback.GetAdvisorSummaryAsync(_s.AcademicAdvisor.AccountId);
        var minh = await _feedback.GetAdvisorSummaryAsync(_s.AcademicAdvisor2.AccountId);

        Assert.Equal(3, lan.RatingCount);
        Assert.Equal(4.33, lan.AverageRating);
        Assert.Equal(3, lan.Feedbacks.Count);
        Assert.Equal(0, minh.RatingCount);
        Assert.Null(minh.AverageRating);
    }
}

// Function: AttributeKeyService.RewrapAsync (UC-29 rotate the master key: rewrap every active attribute key under the current version)
public class AttributeKey_MasterKeyRotation
{
    private static string KeyBytes(byte start) => Convert.ToBase64String(Enumerable.Range(start, 32).Select(i => (byte)i).ToArray());

    // Version 1 is the key TestHost uses by default (bytes 1..32); version 2 is a new key
    private static void Rotated(AdviseCare.Infrastructure.Configuration.EncryptionSettings s)
    {
        s.MasterKeys = new Dictionary<string, string> { ["1"] = KeyBytes(1), ["2"] = KeyBytes(100) };
        s.CurrentVersion = 2;
    }

    [Fact(DisplayName = "UTCID01 N: after rotation every active key is wrapped under the new version and the stored values still decrypt")]
    public async Task UTCID01()
    {
        var dbName = "Rotation-" + Guid.NewGuid();
        Guid studentId, attributeId, rowId, keyId;
        string oldWrapped;
        byte[] payload;
        using (var before = new TestHost(databaseName: dbName))
        {
            var s = Seed.Build(before);
            var row = await s.AddStudentValueAsync(s.Student, s.Gpa, "6.5");
            await s.AddStudentValueAsync(s.Student2, s.Gpa, "8.0");
            (studentId, attributeId, rowId, keyId, payload) = (row.StudentId, row.DataAttributeId, row.StudentDataId, row.AttributeKeyId!.Value, row.DataValue);
            oldWrapped = before.FreshDb().Attributekeys.Single(k => k.AttributeKeyId == keyId).WrappedKey;
        }

        using var after = new TestHost(configureEncryption: Rotated, databaseName: dbName);
        var keys = after.Get<IAttributeKeyService>();

        var r = await keys.RewrapAsync();

        Assert.Equal(2, r.CurrentMasterKeyVersion);
        Assert.Equal(2, r.RewrappedCount);
        Assert.Equal(new[] { 1, 2 }, r.ConfiguredVersions);
        Assert.Equal(new[] { 1 }, r.UnusedVersions);
        var db = after.FreshDb();
        Assert.All(db.Attributekeys.Where(k => k.Status == "active"), k => Assert.Equal(2, k.MasterKeyVersion));
        Assert.NotEqual(oldWrapped, db.Attributekeys.Single(k => k.AttributeKeyId == keyId).WrappedKey);

        var value = Assert.Single(await keys.DecryptValuesAsync(new List<EncryptedAttributeValue>
        {
            new() { AttributeKeyId = keyId, StudentId = studentId, DataAttributeId = attributeId, RowId = rowId, FieldName = "dataValue", Payload = payload }
        }));
        Assert.Equal("6.5", value.Value);
    }

    [Fact(DisplayName = "UTCID02 B: running the rotation again rewraps nothing")]
    public async Task UTCID02()
    {
        var dbName = "Rotation-" + Guid.NewGuid();
        using (var before = new TestHost(databaseName: dbName))
        {
            var s = Seed.Build(before);
            await s.AddStudentValueAsync(s.Student, s.Gpa, "6.5");
        }
        using var after = new TestHost(configureEncryption: Rotated, databaseName: dbName);
        await after.Get<IAttributeKeyService>().RewrapAsync();

        var again = await after.Get<IAttributeKeyService>().RewrapAsync();

        Assert.Equal(0, again.RewrappedCount);
    }

    [Fact(DisplayName = "UTCID03 A: a key whose old master key version is wrong is refused, and no key is changed")]
    public async Task UTCID03()
    {
        var dbName = "Rotation-" + Guid.NewGuid();
        using (var before = new TestHost(databaseName: dbName))
        {
            var s = Seed.Build(before);
            await s.AddStudentValueAsync(s.Student, s.Gpa, "6.5");
        }
        // Version 1 is configured with the wrong bytes, as if the old key were lost or mistyped
        using var after = new TestHost(configureEncryption: s =>
        {
            s.MasterKeys = new Dictionary<string, string> { ["1"] = KeyBytes(50), ["2"] = KeyBytes(100) };
            s.CurrentVersion = 2;
        }, databaseName: dbName);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => after.Get<IAttributeKeyService>().RewrapAsync());

        Assert.Contains("master key version 1 is missing or wrong", ex.Message);
        Assert.All(await after.FreshDb().Attributekeys.ToListAsync(), k => Assert.Equal(1, k.MasterKeyVersion));
    }
}
