using System.Text;
using AdviseCare.Application.Contracts.Requests.StudentData;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AdviseCare.Tests.MemberC;

// Function: StudentDataService.CreateAsync (C1.1-C1.4 Excel/CSV import of student data, all-or-nothing, missing-value rows)
public class StudentDataService_CreateAsync : IDisposable
{
    private const string Mapping = "{\"studentIdentifier\":\"Student\",\"dataAttribute\":\"Data attribute\",\"value\":\"Value\",\"term\":\"Term\",\"validFrom\":\"Valid from\"}";
    private readonly TestHost _host = new();
    private readonly Seed _s;
    private readonly IStudentDataService _sut;

    public StudentDataService_CreateAsync()
    {
        _s = Seed.Build(_host);
        _sut = _host.Get<IStudentDataService>();
    }

    public void Dispose() => _host.Dispose();

    private static IFormFile Csv(string name, params string[] lines)
    {
        var bytes = Encoding.UTF8.GetBytes("Student,Data attribute,Value,Term,Valid from\n" + string.Join("\n", lines) + "\n");
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "File", name) { Headers = new HeaderDictionary(), ContentType = "text/csv" };
    }

    private Task<AdviseCare.Application.Contracts.Responses.StudentData.CreateStudentDataResponse> ImportAsync(IFormFile file) =>
        _sut.CreateAsync(_s.Admin.AccountId, new CreateStudentDataRequest { File = file, ColumnMapping = Mapping });

    [Fact(DisplayName = "UTCID01 N: two valid rows -> two encrypted rows saved (no plain text stored)")]
    public async Task UTCID01()
    {
        var r = await ImportAsync(Csv("fall.csv", "SE180001,Term GPA,6.0,Fall 2026,2026-11-12", "SE180002,Term GPA,7.5,Fall 2026,2026-11-12"));
        Assert.True(r.IsSuccess);
        using var db = _host.FreshDb();
        var rows = await db.Studentdata.Where(d => !d.IsMissing).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, d => Assert.NotNull(d.AttributeKeyId));
        Assert.DoesNotContain(rows, d => Encoding.UTF8.GetString(d.DataValue).Contains("7.5"));
    }

    [Fact(DisplayName = "UTCID02 A: one unknown term in the file -> nothing is imported (all-or-nothing) and the row is reported")]
    public async Task UTCID02()
    {
        var r = await ImportAsync(Csv("bad.csv", "SE180001,Term GPA,6.0,Fall 2026,2026-11-12", "SE180002,Term GPA,7.5,Winter 2099,2026-11-12"));
        Assert.False(r.IsSuccess);
        Assert.NotEmpty(r.Errors);
        using var db = _host.FreshDb();
        Assert.Equal(0, await db.Studentdata.CountAsync());
    }

    [Fact(DisplayName = "UTCID03 A: an unknown student code -> refused")]
    public async Task UTCID03()
    {
        var r = await ImportAsync(Csv("bad.csv", "SE999999,Term GPA,6.0,Fall 2026,2026-11-12"));
        Assert.False(r.IsSuccess);
    }

    [Fact(DisplayName = "UTCID04 N: first import of a term -> an enrolled student absent from the file gets a 'missing' row")]
    public async Task UTCID04()
    {
        await ImportAsync(Csv("fall.csv", "SE180001,Term GPA,6.0,Fall 2026,2026-11-12"));
        using var db = _host.FreshDb();
        Assert.True(await db.Studentdata.AnyAsync(d => d.StudentId == _s.Student2.AccountId && d.DataAttributeId == _s.Gpa.DataAttributeId && d.IsMissing));
    }

    [Fact(DisplayName = "UTCID05 B: an update file that leaves out a student who already has a value must not add a newer 'missing' row over that value")]
    public async Task UTCID05()
    {
        await ImportAsync(Csv("fall.csv", "SE180001,Term GPA,6.0,Fall 2026,2026-11-12", "SE180002,Term GPA,7.5,Fall 2026,2026-11-12"));
        await Task.Delay(20);
        await ImportAsync(Csv("fall_update.csv", "SE180002,Term GPA,8.0,Fall 2026,2026-11-20"));

        using var db = _host.FreshDb();
        var latestForStudent1 = await db.Studentdata
            .Where(d => d.StudentId == _s.Student.AccountId && d.DataAttributeId == _s.Gpa.DataAttributeId && d.TermId == _s.Term.TermId)
            .OrderByDescending(d => d.TransactionFrom).FirstAsync();
        Assert.False(latestForStudent1.IsMissing, "The 6.0 imported earlier is now hidden behind a newer 'missing' row.");
    }

    [Fact(DisplayName = "UTCID06 A: a mapping that names a column not in the file -> refused before any row is read")]
    public async Task UTCID06()
    {
        var r = await _sut.CreateAsync(_s.Admin.AccountId, new CreateStudentDataRequest
        {
            File = Csv("fall.csv", "SE180001,Term GPA,6.0,Fall 2026,2026-11-12"),
            ColumnMapping = Mapping.Replace("\"Valid from\"", "\"Recorded on\"")
        });
        Assert.False(r.IsSuccess);
        Assert.Contains(r.Errors, e => e.Messages.Any(m => m.Contains("Recorded on")));
    }
}
