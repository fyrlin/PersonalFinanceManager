using PersonalFinanceManager.Web.Services;

namespace PersonalFinanceManager.Tests;

// The period buttons turned into dates (D-80); "today" is fixed so the results are predictable
public class ReportPeriodTests
{
    private static readonly DateOnly Today = new(2026, 11, 26);

    [Fact]
    public void ThisMonth_IsTheDefault()
    {
        var p = ReportPeriod.Resolve(null, null, null, Today);

        Assert.Equal((ReportPeriod.ThisMonth, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), "November 2026"),
            (p.Key, p.From, p.To, p.Label));
    }

    [Fact]
    public void LastMonth()
    {
        var p = ReportPeriod.Resolve(ReportPeriod.LastMonth, null, null, Today);

        Assert.Equal((new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31), "October 2026"), (p.From, p.To, p.Label));
    }

    [Fact]
    public void LastMonth_InJanuary_IsDecemberOfTheYearBefore()
    {
        var p = ReportPeriod.Resolve(ReportPeriod.LastMonth, null, null, new DateOnly(2027, 1, 15));

        Assert.Equal((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)), (p.From, p.To));
    }

    [Fact]
    public void ThisMonth_InFebruaryOfALeapYear_EndsOnThe29th()
    {
        var p = ReportPeriod.Resolve(ReportPeriod.ThisMonth, null, null, new DateOnly(2028, 2, 10));

        Assert.Equal(new DateOnly(2028, 2, 29), p.To);
    }

    [Fact]
    public void ThisYear()
    {
        var p = ReportPeriod.Resolve(ReportPeriod.ThisYear, null, null, Today);

        Assert.Equal((new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), "2026"), (p.From, p.To, p.Label));
    }

    [Fact]
    public void Custom_UsesTheGivenDates()
    {
        var p = ReportPeriod.Resolve(ReportPeriod.Custom, new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 20), Today);

        Assert.Equal((new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 20), "5 Oct 2026 – 20 Oct 2026"), (p.From, p.To, p.Label));
    }

    [Fact]
    public void Custom_DatesInTheWrongOrder_AreSwapped()
    {
        var p = ReportPeriod.Resolve(ReportPeriod.Custom, new DateOnly(2026, 10, 20), new DateOnly(2026, 10, 5), Today);

        Assert.Equal((new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 20)), (p.From, p.To));
    }

    [Fact]
    public void Custom_WithoutDates_FallsBackToThisMonth()
    {
        var p = ReportPeriod.Resolve(ReportPeriod.Custom, null, null, Today);

        Assert.Equal((ReportPeriod.Custom, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)), (p.Key, p.From, p.To));
    }

    [Fact]
    public void UnknownPeriod_IsTreatedAsThisMonth()
    {
        Assert.Equal(ReportPeriod.ThisMonth, ReportPeriod.Resolve("nonsense", null, null, Today).Key);
    }
}
