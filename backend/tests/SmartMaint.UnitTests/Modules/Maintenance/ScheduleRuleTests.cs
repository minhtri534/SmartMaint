using SmartMaint.Api.Entities.Maintenance;
using SmartMaint.Api.Modules.Maintenance;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Maintenance;

/// <summary>Audit 22/12, the fixed schedule: every due day is the start day + n periods, and no due day is lost.</summary>
public sealed class ScheduleRuleTests
{
    private static MaintenanceWorkOrderDetail Every(int frequency, FrequencyUnit unit, int leadDays = 0) =>
        new() { Frequency = frequency, FrequencyType = unit, LeadDays = leadDays };

    /// <summary>The due days one after the other, as if each got its work order.</summary>
    private static List<DateOnly> DueDays(DateOnly start, MaintenanceWorkOrderDetail trigger, int count)
    {
        var row = new MaintenanceWorkOrderAsset { StartTime = start };
        var days = new List<DateOnly>();
        while (days.Count < count)
        {
            row.LastDueDate = MaintenanceSchedule.NextDue(row, trigger);
            days.Add(row.LastDueDate!.Value);
        }

        return days;
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void NextDue_MonthlyFrom31Jan_ComesBackToThe31stAfterFebruary() =>
        Assert.Equal(
            [new(2027, 1, 31), new(2027, 2, 28), new(2027, 3, 31), new(2027, 4, 30), new(2027, 5, 31)],
            DueDays(new DateOnly(2027, 1, 31), Every(1, FrequencyUnit.Month), 5));

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void NextDue_YearlyFrom29Feb_ComesBackInTheNextLeapYear() =>
        Assert.Equal(
            [new(2028, 2, 29), new(2029, 2, 28), new(2030, 2, 28), new(2031, 2, 28), new(2032, 2, 29)],
            DueDays(new DateOnly(2028, 2, 29), Every(1, FrequencyUnit.Year), 5));

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void DueToGenerate_DailyThreeDaysAhead_TakesEveryDayFromTodayInOrder()
    {
        var today = new DateOnly(2026, 12, 22);
        var trigger = Every(1, FrequencyUnit.Day, leadDays: 3);
        var row = new MaintenanceWorkOrderAsset { StartTime = today };

        var made = new List<DateOnly>();
        while (MaintenanceSchedule.DueToGenerate(row, trigger, today) is { } due)
        {
            row.LastDueDate = due;
            made.Add(due);
        }

        Assert.Equal([today, today.AddDays(1), today.AddDays(2), today.AddDays(3)], made);
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void DueToGenerate_DaysMissedAndOneStillAhead_TakesTheOneAhead()
    {
        var today = new DateOnly(2026, 12, 22);
        var row = new MaintenanceWorkOrderAsset { StartTime = today.AddDays(-15) }; // weekly: -15, -8, -1, +6

        Assert.Equal(today.AddDays(6), MaintenanceSchedule.DueToGenerate(row, Every(1, FrequencyUnit.Week, leadDays: 6), today));
        Assert.Equal(today.AddDays(-1), MaintenanceSchedule.DueToGenerate(row, Every(1, FrequencyUnit.Week, leadDays: 5), today));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void SkipBefore_ADueDayToday_IsKept()
    {
        var today = new DateOnly(2026, 12, 22);
        var trigger = Every(1, FrequencyUnit.Week);
        var row = new MaintenanceWorkOrderAsset { StartTime = today.AddDays(-14) };

        Assert.Equal(2, MaintenanceSchedule.SkipBefore(row, trigger, today));
        Assert.Equal(today, MaintenanceSchedule.NextDue(row, trigger));
        Assert.Equal(0, MaintenanceSchedule.SkipBefore(row, trigger, today));
    }
}
