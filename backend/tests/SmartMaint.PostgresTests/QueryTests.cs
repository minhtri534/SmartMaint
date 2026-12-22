using System.Net;
using SmartMaint.Api.Modules.Analytics.Dtos;

namespace SmartMaint.PostgresTests;

/// <summary>
/// The reads of the main screens on Postgres with the seeded data: a query Npgsql cannot translate answers 500 here,
/// while the in-memory unit tests stay green. Every role is tried: the allowed ones get 200, the others 403.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class QueryTests(PostgresApi api)
{
    // The demo accounts of these names have the role of the same name.
    private static readonly string[] Roles = ["customer", "staff", "technician", "manager", "admin"];

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>{from}, {to} = the last 60 days; {next} = in a week.</summary>
    private static string Fill(string url) => url
        .Replace("{from}", $"{Today.AddDays(-60):yyyy-MM-dd}")
        .Replace("{to}", $"{Today:yyyy-MM-dd}")
        .Replace("{next}", $"{Today.AddDays(6):yyyy-MM-dd}");

    [PostgresTheory]
    [Trait(TestType.Key, TestType.Normal)]
    [InlineData("/api/auth/me", "customer staff technician manager admin")]
    [InlineData("/api/notifications?pageSize=100", "customer staff technician manager admin")]
    [InlineData("/api/priority-levels", "customer staff technician manager admin")]
    [InlineData("/api/service-types", "customer staff technician manager admin")]
    [InlineData("/api/buildings", "customer staff technician manager admin")]
    [InlineData("/api/technicians", "staff")]
    [InlineData("/api/cases?pageSize=100", "customer staff technician manager")]
    [InlineData("/api/cases?page=2&pageSize=3", "customer staff technician manager")]
    [InlineData("/api/analytics/overview", "staff manager")]
    [InlineData("/api/analytics/overview?from={from}&to={to}", "staff manager")]
    [InlineData("/api/analytics/attention", "staff manager")]
    [InlineData("/api/analytics/technicians?from={from}&to={to}", "manager")]
    [InlineData("/api/analytics/failures?from={from}&to={to}", "manager")]
    [InlineData("/api/facilities/tree", "staff manager admin")]
    [InlineData("/api/asset-register?pageSize=100&includeRetired=true", "staff manager admin")]
    [InlineData("/api/asset-register?search=split&status=OpenCase&sort=warranty_asc", "staff manager admin")]
    [InlineData("/api/asset-register?status=InService&sort=name_desc", "staff manager admin")]
    [InlineData("/api/asset-changes", "staff manager")]
    [InlineData("/api/maintenance/checklists", "staff manager")]
    [InlineData("/api/maintenance/plans", "staff manager")]
    [InlineData("/api/schedule?from={to}&to={next}", "staff technician manager")]
    [InlineData("/api/accounts?search=a&lastSignIn=desc", "admin")]
    [InlineData("/api/accounts/overview", "admin")]
    [InlineData("/api/accounts/building-staff", "admin")]
    [InlineData("/api/audit-logs?targetType=Case&operation=Create&role=Customer&from={from}&to={to}", "admin")]
    [InlineData("/api/audit-logs?oldestFirst=true", "admin")]
    [InlineData("/api/ai-activity", "admin")]
    [InlineData("/api/ai-activity/summary", "admin")]
    [InlineData("/api/catalog/case-categories", "admin")]
    [InlineData("/api/catalog/asset-categories", "admin")]
    [InlineData("/api/catalog/asset-types", "admin")]
    [InlineData("/api/catalog/manufacturers", "admin")]
    [InlineData("/api/catalog/specialties", "admin")]
    public async Task Screen_AnswersItsRoles_AndRefusesTheOthers(string url, string allowed)
    {
        var answers = new List<string>();
        foreach (var role in Roles)
        {
            answers.Add($"{role} {await api.StatusAsync(role, Fill(url))}");
        }

        Assert.Equal(
            Roles.Select(r => $"{r} {(allowed.Split(' ').Contains(r) ? HttpStatusCode.OK : HttpStatusCode.Forbidden)}"),
            answers);
    }

    public static TheoryData<ChartMetric> Metrics => new(Enum.GetValues<ChartMetric>());

    [PostgresTheory]
    [Trait(TestType.Key, TestType.Normal)]
    [MemberData(nameof(Metrics))]
    public async Task Chart_EveryMetricAndStep(ChartMetric metric)
    {
        foreach (var step in Enum.GetValues<ChartStep>())
        {
            var chart = await api.GetAsync("manager", Fill($"/api/analytics/chart?metric={metric}&step={step}&from={{from}}&to={{to}}"));
            Assert.NotEmpty(chart["points"]!.AsArray());
        }
    }

    public static TheoryData<ExportTab> Tabs => new(Enum.GetValues<ExportTab>());

    [PostgresTheory]
    [Trait(TestType.Key, TestType.Normal)]
    [MemberData(nameof(Tabs))]
    public async Task Export_EveryTab(ExportTab tab) =>
        Assert.Equal(HttpStatusCode.OK, await api.StatusAsync("manager", Fill($"/api/analytics/export?tab={tab}&from={{from}}&to={{to}}")));

    /// <summary>Every row a role sees in a list can also be opened by that role.</summary>
    [PostgresTheory]
    [Trait(TestType.Key, TestType.Normal)]
    [InlineData("/api/cases", "customer staff technician manager")]
    [InlineData("/api/asset-register", "staff manager admin")]
    [InlineData("/api/maintenance/plans", "staff manager")]
    [InlineData("/api/asset-changes", "staff manager")]
    public async Task EveryRowOfAList_Opens(string url, string roles)
    {
        foreach (var role in roles.Split(' '))
        {
            var list = await api.GetAsync(role, $"{url}?pageSize=100");
            // Some lists are pages ({ items }), the short ones plain arrays.
            var rows = list is System.Text.Json.Nodes.JsonArray all ? all : list["items"]!.AsArray();
            Assert.True(rows.Count > 0, $"{role} sees nothing in {url}: the seed no longer has a row for this role.");
            foreach (var row in rows)
            {
                var id = row!["id"]!.GetValue<long>();
                Assert.Equal(id, (await api.GetAsync(role, $"{url}/{id}"))["id"]!.GetValue<long>());
            }
        }
    }

    [PostgresFact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public async Task UnknownCase_NotFound() =>
        Assert.Equal(HttpStatusCode.NotFound, await api.StatusAsync("staff", "/api/cases/999999999"));
}
