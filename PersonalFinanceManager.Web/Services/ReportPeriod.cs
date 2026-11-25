namespace PersonalFinanceManager.Web.Services;

// The period a report covers: a named choice from the period buttons, turned into dates (D-80)
public record ReportPeriod(string Key, DateOnly From, DateOnly To, string Label)
{
    public const string ThisMonth = "thisMonth", LastMonth = "lastMonth", ThisYear = "thisYear", Custom = "custom";

    // "today" is passed in (not read from the clock here), so tests can pick any date
    public static ReportPeriod Resolve(string? key, DateOnly? from, DateOnly? to, DateOnly today)
    {
        var monthStart = new DateOnly(today.Year, today.Month, 1);

        switch (key)
        {
            case LastMonth:
                var lastStart = monthStart.AddMonths(-1);
                return new(LastMonth, lastStart, monthStart.AddDays(-1), lastStart.ToString("MMMM yyyy"));

            case ThisYear:
                return new(ThisYear, new DateOnly(today.Year, 1, 1), new DateOnly(today.Year, 12, 31), today.Year.ToString());

            case Custom:
                // Missing dates fall back to this month; dates in the wrong order are swapped
                var start = from ?? monthStart;
                var end = to ?? monthStart.AddMonths(1).AddDays(-1);
                if (start > end)
                    (start, end) = (end, start);
                return new(Custom, start, end, $"{start:d MMM yyyy} – {end:d MMM yyyy}");

            default:
                return new(ThisMonth, monthStart, monthStart.AddMonths(1).AddDays(-1), monthStart.ToString("MMMM yyyy"));
        }
    }
}
