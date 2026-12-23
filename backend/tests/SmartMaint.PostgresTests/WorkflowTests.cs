using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartMaint.Api.Data;

namespace SmartMaint.PostgresTests;

/// <summary>The main workflows from their first to their last step, through the API and on Postgres.</summary>
[Collection(PostgresCollection.Name)]
public sealed class WorkflowTests(PostgresApi api)
{
    private static long Id(JsonNode node) => node["id"]!.GetValue<long>();

    private static string Text(JsonNode node, string field) => node[field]!.GetValue<string>();

    private static JsonNode Named(JsonNode list, string field, string value) =>
        (list as JsonArray ?? list["items"]!.AsArray()).Single(x => Text(x!, field) == value)!;

    /// <summary>The first asset of the caller's list whose name contains the text (as typed in the search box).</summary>
    private async Task<JsonNode> AssetAsync(string search) =>
        (await api.GetAsync("staff", $"/api/asset-register?search={Uri.EscapeDataString(search)}"))["items"]!.AsArray().Single()!;

    private async Task<long> TechnicianAsync(string fullName) =>
        Id(Named(await api.GetAsync("staff", "/api/technicians"), "fullName", fullName));

    [PostgresFact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task Incident_FromReportToClosedAndRated()
    {
        var asset = await AssetAsync("#AC-1201");
        var fault = Named(await api.GetAsync("customer", "/api/service-types"), "name", "Not cooling");
        var reported = await api.PostAsync("customer", "/api/cases", new
        {
            title = "Postgres test: the room is warm",
            description = "The air conditioner runs but the room does not get cold.",
            serviceTypeId = Id(fault),
            roomId = asset["location"]!["roomId"]!.GetValue<long>(),
            assetId = Id(asset),
            urgency = "high",
        });
        var url = $"/api/cases/{Id(reported)}";
        Assert.Equal("pending", Text(reported, "status"));

        var start = DateTimeOffset.UtcNow.AddDays(1);
        var approved = await api.PostAsync("staff", $"{url}/approve", new
        {
            urgency = "high",
            technicianId = await TechnicianAsync("Pham Minh Duc"),
            plannedStartAt = start,
            plannedEndAt = start.AddHours(2),
        });
        Assert.Equal("approved", Text(approved, "status"));

        await api.PostAsync("duc", $"{url}/accept");
        var started = await api.PostAsync("duc", $"{url}/start");
        Assert.Equal("in_progress", Text(started, "status"));
        foreach (var task in started["tasks"]!.AsArray())
        {
            await api.PostAsync("duc", $"{url}/tasks/{Id(task!)}", new { status = "pass", note = "Cleaned and refilled.", dangerous = false });
        }

        await api.PostAsync("duc", $"{url}/costs", new { name = "Refrigerant", amount = 250000, receiptCode = "PG-1" });
        var completed = await api.PostAsync("duc", $"{url}/complete", new { });
        Assert.Equal("completed", Text(completed, "status"));

        var form = await api.GetAsync("staff", url);
        var closed = await api.PutAsync("staff", url, new
        {
            urgency = Text(form, "urgency"),
            serviceTypeId = form["serviceTypeId"]!.GetValue<long>(),
            plannedStartAt = form["plannedStartAt"]!.GetValue<DateTimeOffset>(),
            plannedEndAt = form["plannedEndAt"]!.GetValue<DateTimeOffset>(),
            tasks = form["tasks"]!.AsArray().Select(t => new { id = Id(t!), name = Text(t!, "name") }),
            title = Text(form, "title"),
            description = Text(form, "description"),
            statusChange = "close",
        });
        Assert.Equal("closed", Text(closed, "status"));

        var rated = await api.PostAsync("customer", $"{url}/rating", new { stars = 5, comment = "Quick and clean." });
        Assert.Equal(5, rated["rating"]!["stars"]!.GetValue<int>());

        // Each side was told, and the Administrator can see who did it.
        var code = Text(reported, "code");
        Assert.Contains(code, (await api.GetAsync("customer", "/api/notifications?pageSize=100")).ToJsonString());
        Assert.Contains(code, (await api.GetAsync("duc", "/api/notifications?pageSize=100")).ToJsonString());
        Assert.Contains((await api.GetAsync("admin", "/api/audit-logs?targetType=Case&pageSize=100"))["items"]!.AsArray(),
            row => row!["targetId"]?.GetValue<long>() == Id(reported));
    }

    [PostgresFact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task PreventivePlan_FromDraftThroughApprovalToWorkOrder()
    {
        var checklist = await api.PostAsync("staff", "/api/maintenance/checklists", new
        {
            name = "Postgres test: door lock check",
            tasks = new[] { new { name = "Oil the lock" }, new { name = "Try both keys" } },
        });
        var asset = await AssetAsync("#DL-501");
        // Due days are counted in Vietnam time.
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var plan = await api.PostAsync("staff", "/api/maintenance/plans", new
        {
            name = "Postgres test: door locks",
            startDate = today,
            endDate = today.AddDays(60),
            autoAddAssets = false,
            trigger = new
            {
                assetTypeId = asset["typeId"]!.GetValue<long>(),
                checklistId = Id(checklist),
                priority = "normal",
                estimatedHours = 1,
                frequency = 1,
                frequencyType = "month",
                leadDays = 0,
                assets = new[]
                {
                    new
                    {
                        assetId = Id(asset), technicianId = await TechnicianAsync("Pham Minh Duc"),
                        startDate = today, endDate = today.AddDays(60),
                    },
                },
            },
        });
        var url = $"/api/maintenance/plans/{Id(plan)}";
        Assert.Equal("pending_approval", Text(plan, "status"));
        Assert.Empty((await api.GetAsync("manager", $"{url}/work-orders")).AsArray());

        var approved = await api.PostAsync("manager", $"{url}/approve");
        Assert.Equal("active", Text(approved, "status"));

        // The first service is due today, so approving makes its work order at once, with the checklist as its tasks.
        var workOrder = Assert.Single((await api.GetAsync("staff", $"{url}/work-orders")).AsArray())!;
        var opened = await api.GetAsync("duc", $"/api/cases/{Id(workOrder)}");
        Assert.True(opened["isPreventive"]!.GetValue<bool>());
        Assert.Equal(["Oil the lock", "Try both keys"], opened["tasks"]!.AsArray().Select(t => Text(t!, "name")).Order());
    }

    [PostgresFact]
    [Trait(TestType.Key, TestType.Normal)]
    public async Task ChangeList_Approved_PutsTheNewRoomAndAssetInTheBuilding()
    {
        var list = Named(await api.GetAsync("manager", "/api/asset-changes"), "title", "Fit-out of room 503");

        var approved = await api.PostAsync("manager", $"/api/asset-changes/{Id(list)}/approve");

        Assert.Equal("approved", Text(approved, "status"));
        Assert.Equal("503", Text((await AssetAsync("#AC-503"))["location"]!, "roomName"));
        // Its line for AC-501 only moves the warranty: every other detail stays.
        using var scope = api.Services.CreateScope();
        var edited = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Assets.SingleAsync(a => a.Name.Contains("#AC-501"));
        Assert.Equal(new DateOnly(2028, 6, 30), edited.WarrantyEndDate);
        Assert.Equal("FTKC50UVMV", edited.Model);
        Assert.Equal(new DateOnly(2022, 5, 10), edited.ProductionDate);
    }
}
