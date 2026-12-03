namespace AdviseCare.Tests.Infrastructure;

public static class Dates
{
    // A Monday at least one week ahead in Vietnam time, so "in the future" holds whatever day the suite runs
    public static DateOnly NextMonday()
    {
        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var d = vnToday.AddDays(7);
        while (d.DayOfWeek != DayOfWeek.Monday) d = d.AddDays(1);
        return d;
    }

    // UTC instant of a Vietnam local date and time (UTC+7)
    public static DateTime VnToUtc(DateOnly date, int hour, int minute) =>
        DateTime.SpecifyKind(date.ToDateTime(new TimeOnly(hour, minute)).AddHours(-7), DateTimeKind.Utc);
}
