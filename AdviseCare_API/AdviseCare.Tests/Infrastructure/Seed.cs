using AdviseCare.Application.DTOs;
using AdviseCare.Application.Interfaces.Services;
using AdviseCare.Domain.Models;
using Microsoft.Extensions.DependencyInjection;

namespace AdviseCare.Tests.Infrastructure;

// Hand-built fixture data (literal names and values, no production code used to build expectations):
// the 7 roles, one faculty, one account per staff role, two students, an academic (AI-eligible) and a wellbeing
// support category, a consent purpose with two data attributes, a subject and the current term.
public sealed class Seed
{
    public const string Password = "123456";

    public Dictionary<string, Role> Roles { get; } = new();
    public Faculty Faculty { get; private set; } = null!;
    public Account Admin { get; private set; } = null!;
    public Account Steward { get; private set; } = null!;
    public Account ProgrammeHead { get; private set; } = null!;
    public Account AcademicAdvisor { get; private set; } = null!;
    public Account AcademicAdvisor2 { get; private set; } = null!;
    public Account WellbeingAdvisor { get; private set; } = null!;
    public Account WelfareOfficer { get; private set; } = null!;
    public Account Student { get; private set; } = null!;
    public Account Student2 { get; private set; } = null!;
    public Account AiAccount { get; private set; } = null!;
    public Consentpurpose Purpose { get; private set; } = null!;
    public Consentpurpose StatisticsPurpose { get; private set; } = null!;
    public Dataattribute Gpa { get; private set; } = null!;
    public Dataattribute Attendance { get; private set; } = null!;
    public Dataattribute ArchivedAttribute { get; private set; } = null!;
    public Supportcategory AcademicCategory { get; private set; } = null!;
    public Supportcategory WellbeingCategory { get; private set; } = null!;
    public Subject Subject { get; private set; } = null!;
    public Academicterm Term { get; private set; } = null!;

    private readonly TestHost _host;
    private Seed(TestHost host) { _host = host; }

    public static Seed Build(TestHost host)
    {
        var s = new Seed(host);
        s.Create();
        return s;
    }

    private void Create()
    {
        var db = _host.Db;
        foreach (var name in new[] { "System Administrator", "Data Protection Steward", "Academic Advisor", "Wellbeing Advisor", "Student Welfare Officer", "Student", "Programme Head" })
        {
            var role = new Role { RoleId = Guid.NewGuid(), RoleName = name };
            Roles[name] = role;
            db.Roles.Add(role);
        }
        Faculty = new Faculty { FacultyId = Guid.NewGuid(), FacultyCode = "SE", FacultyName = "Software Engineering", Status = "active" };
        db.Faculties.Add(Faculty);

        var hash = _host.Get<AdviseCare.Application.Interfaces.Security.IPasswordHasher>().Hash(Password);
        Admin = AddAccount("admin@fpt.edu.vn", "admin", "Le Van Admin", hash, "System Administrator");
        Steward = AddAccount("steward@fpt.edu.vn", "steward", "Tran Thi Steward", hash, "Data Protection Steward");
        ProgrammeHead = AddAccount("head@fpt.edu.vn", "head", "Pham Van Head", hash, "Programme Head");
        AcademicAdvisor = AddAccount("advisor@fpt.edu.vn", "advisor", "Nguyen Thi Lan", hash, "Academic Advisor");
        AcademicAdvisor2 = AddAccount("advisor2@fpt.edu.vn", "advisor2", "Do Van Minh", hash, "Academic Advisor");
        WellbeingAdvisor = AddAccount("wellbeing@fpt.edu.vn", "wellbeing", "Hoang Thi Mai", hash, "Wellbeing Advisor");
        WelfareOfficer = AddAccount("welfare@fpt.edu.vn", "welfare", "Vu Van Welfare", hash, "Student Welfare Officer");
        Student = AddAccount("an.nguyen@fpt.edu.vn", "se180001", "Nguyen Van An", hash, "Student");
        Student2 = AddAccount("binh.tran@fpt.edu.vn", "se180002", "Tran Thi Binh", hash, "Student");
        db.Studentprofiles.Add(new Studentprofile { StudentProfileId = Guid.NewGuid(), StudentId = Student.AccountId, StudentCode = "SE180001", AcademicStatus = "enrolled" });
        db.Studentprofiles.Add(new Studentprofile { StudentProfileId = Guid.NewGuid(), StudentId = Student2.AccountId, StudentCode = "SE180002", AcademicStatus = "enrolled" });

        AiAccount = new Account
        {
            AccountId = AiSystemAccount.AccountId, Email = "ai@advisecare.local", UserName = "advisecare-ai", FullName = "AdviseCare AI",
            CreatedAt = DateTime.UtcNow, LinkStatus = "notLinked", PreferredLanguage = "en", Status = "active", IsSystem = true, AuthProvider = "password"
        };
        db.Accounts.Add(AiAccount);

        Gpa = new Dataattribute { DataAttributeId = Guid.NewGuid(), AttributeName = "Term GPA", AttributeDescription = "GPA of the term", DataType = "numeric", Status = "active", IsSubjectSpecific = false };
        Attendance = new Dataattribute { DataAttributeId = Guid.NewGuid(), AttributeName = "Attendance rate", AttributeDescription = "Attendance %", DataType = "numeric", Status = "active", IsSubjectSpecific = false };
        ArchivedAttribute = new Dataattribute { DataAttributeId = Guid.NewGuid(), AttributeName = "Old scholarship flag", AttributeDescription = "Archived", DataType = "boolean", Status = "archived", IsSubjectSpecific = false };
        db.Dataattributes.AddRange(Gpa, Attendance, ArchivedAttribute);

        Purpose = new Consentpurpose { ConsentPurposeId = Guid.NewGuid(), CreatedBy = Steward.AccountId, PurposeName = "Academic advising", Description = "Advising on study results", IsForStatistics = false, Status = "active" };
        Purpose.DataAttributes.Add(Gpa);
        Purpose.DataAttributes.Add(Attendance);
        Purpose.DataAttributes.Add(ArchivedAttribute);
        StatisticsPurpose = new Consentpurpose { ConsentPurposeId = Guid.NewGuid(), CreatedBy = Steward.AccountId, PurposeName = "Anonymised statistics", Description = "Cohort statistics", IsForStatistics = true, Status = "active" };
        StatisticsPurpose.DataAttributes.Add(Gpa);
        db.Consentpurposes.AddRange(Purpose, StatisticsPurpose);

        AcademicCategory = new Supportcategory { SupportCategoryId = Guid.NewGuid(), ConsentPurposeId = Purpose.ConsentPurposeId, CreatedBy = Admin.AccountId, CategoryName = "Study results", Description = "Help with marks", SupportType = "academic", Status = "active", IsAiEligible = true };
        WellbeingCategory = new Supportcategory { SupportCategoryId = Guid.NewGuid(), ConsentPurposeId = Purpose.ConsentPurposeId, CreatedBy = Admin.AccountId, CategoryName = "Stress and anxiety", Description = "Wellbeing support", SupportType = "wellbeing", Status = "active", IsAiEligible = false };
        db.Supportcategories.AddRange(AcademicCategory, WellbeingCategory);

        Subject = new Subject { SubjectId = Guid.NewGuid(), FacultyId = Faculty.FacultyId, SubjectCode = "PRF192", SubjectName = "Programming Fundamentals", Status = "active" };
        db.Subjects.Add(Subject);
        Term = new Academicterm { TermId = Guid.NewGuid(), TermName = "Fall 2026", StartDate = new DateTime(2026, 9, 1), EndDate = new DateTime(2026, 12, 31), Status = "current" };
        db.Academicterms.Add(Term);

        // Academic Advisor role may read the advising purpose
        db.Accesspolicies.Add(new Accesspolicy { AccessPolicyId = Guid.NewGuid(), ConsentPurposeId = Purpose.ConsentPurposeId, CreatedBy = Steward.AccountId, RoleId = Roles["Academic Advisor"].RoleId, Status = "active" });
        db.Accesspolicies.Add(new Accesspolicy { AccessPolicyId = Guid.NewGuid(), ConsentPurposeId = StatisticsPurpose.ConsentPurposeId, CreatedBy = Steward.AccountId, RoleId = Roles["Academic Advisor"].RoleId, Status = "active" });
        db.SaveChanges();
    }

    private Account AddAccount(string email, string userName, string fullName, string hash, string roleName)
    {
        var account = new Account
        {
            AccountId = Guid.NewGuid(), FacultyId = Faculty.FacultyId, Email = email, UserName = userName, FullName = fullName, PasswordHash = hash,
            AuthProvider = "password", CreatedAt = DateTime.UtcNow, LinkStatus = "linked", PreferredLanguage = "en", Status = "active"
        };
        _host.Db.Accounts.Add(account);
        _host.Db.AccountRoles.Add(new AccountRole { AccountId = account.AccountId, RoleId = Roles[roleName].RoleId, AssignedAt = DateTime.UtcNow });
        return account;
    }

    // ---------- helpers used by several test classes ----------

    public Case AddCase(Account student, Supportcategory category, Account? advisor, string stage, string status = "open",
        string priority = "medium", string? severity = null, string reason = "I failed the PRF192 progress test and need a study plan.")
    {
        var c = new Case
        {
            CaseId = Guid.NewGuid(), StudentId = student.AccountId, AdvisorId = advisor?.AccountId, OpenedBy = student.AccountId,
            SupportCategoryId = category.SupportCategoryId, SubjectId = category.SupportType == "academic" ? Subject.SubjectId : null,
            RequestReason = reason, OpenedAt = DateTime.UtcNow.AddDays(-3), CurrentStage = stage, Priority = priority, Severity = severity, Status = status
        };
        _host.Db.Cases.Add(c);
        _host.Db.SaveChanges();
        return c;
    }

    public Casemessage AddMessage(Case c, Account author, string text, int minutesAgo = 10)
    {
        var m = new Casemessage { CaseMessageId = Guid.NewGuid(), CaseId = c.CaseId, AuthorId = author.AccountId, MessageText = text, CreatedAt = DateTime.UtcNow.AddMinutes(-minutesAgo), Origin = "human" };
        _host.Db.Casemessages.Add(m);
        _host.Db.SaveChanges();
        return m;
    }

    public Consent AddConsent(Account student, Consentpurpose purpose, Dataattribute attribute, DateTime? expiresAt = null, string status = "granted")
    {
        var consent = new Consent { ConsentId = Guid.NewGuid(), StudentId = student.AccountId, ConsentPurposeId = purpose.ConsentPurposeId, DataAttributeId = attribute.DataAttributeId, GrantedAt = DateTime.UtcNow.AddDays(-1), ExpiresAt = expiresAt, Status = status };
        _host.Db.Consents.Add(consent);
        _host.Db.SaveChanges();
        return consent;
    }

    // Writes one encrypted STUDENTDATA value through the real IAttributeKeyService (AES-256-GCM envelope encryption)
    public async Task<Studentdata> AddStudentValueAsync(Account student, Dataattribute attribute, string value, DateTime? recordedAt = null)
    {
        var rowId = Guid.NewGuid();
        var encrypted = (await _host.Get<IAttributeKeyService>().EncryptValuesAsync(new List<PlainAttributeValue>
        {
            new() { StudentId = student.AccountId, DataAttributeId = attribute.DataAttributeId, RowId = rowId, FieldName = "dataValue", Value = value }
        })).Single();
        var when = recordedAt ?? DateTime.UtcNow.AddHours(-1);
        var row = new Studentdata
        {
            StudentDataId = rowId, AttributeKeyId = encrypted.AttributeKeyId, DataAttributeId = attribute.DataAttributeId, StudentId = student.AccountId,
            TermId = Term.TermId, DataValue = encrypted.Payload, ProvenanceNote = "unit test", TransactionFrom = when, ValidFrom = when, IsMissing = false, Status = "active"
        };
        _host.Db.Studentdata.Add(row);
        await _host.Db.SaveChangesAsync();
        return row;
    }

    public Indicator AddIndicator(Dataattribute attribute, string op, string threshold, Supportcategory category, string status = "active", string severity = "high", string priority = "high")
    {
        var i = new Indicator
        {
            IndicatorId = Guid.NewGuid(), CreatedBy = Steward.AccountId, DataAttributeId = attribute.DataAttributeId, SupportCategoryId = category.SupportCategoryId,
            CreatedAt = DateTime.UtcNow.AddDays(-10), Description = "Low GPA", IndicatorName = "GPA below 5", ThresholdValue = threshold, ComparisonOperator = op,
            Priority = priority, Severity = severity, Status = status
        };
        _host.Db.Indicators.Add(i);
        _host.Db.SaveChanges();
        return i;
    }
}
