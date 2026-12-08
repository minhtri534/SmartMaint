using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Controllers;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Core;

/// <summary>
/// NFR-02 route check (BM02 SR-06, SR-08): every action of every controller says who may call it. An action with no
/// role rule still needs a signed-in user (fallback policy), so anonymous access must be asked for on purpose.
/// </summary>
public sealed class RouteRolesTests
{
    private static readonly Type[] Controllers = typeof(AuthController).Assembly.GetTypes()
        .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
        .ToArray();

    private static IEnumerable<MethodInfo> Actions(Type controller) =>
        controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

    /// <summary>The roles that may call an action: its own rule, else its controller's; null = any signed-in user.</summary>
    private static string? RolesOf(MethodInfo action) =>
        (action.GetCustomAttribute<AuthorizeRolesAttribute>() ?? action.DeclaringType!.GetCustomAttribute<AuthorizeRolesAttribute>())?.Roles;

    private static MethodInfo Action<T>(string name) => typeof(T).GetMethod(name)!;

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void EveryAction_HasRoleRuleOrIsOpenOnPurpose()
    {
        var anonymous = new List<string>();
        var anyUser = new List<string>();
        foreach (var action in Controllers.SelectMany(Actions))
        {
            var name = $"{action.DeclaringType!.Name}.{action.Name}";
            if (action.GetCustomAttribute<AllowAnonymousAttribute>() is not null
                || action.DeclaringType.GetCustomAttribute<AllowAnonymousAttribute>() is not null)
            {
                anonymous.Add(name);
            }
            else if (RolesOf(action) is null)
            {
                anyUser.Add(name);
            }
        }

        // Only signing in is public; the other open actions are the caller's own account and notifications, and the
        // read-only list of priority levels every form shows.
        Assert.Equal(["AuthController.Login"], anonymous);
        Assert.All(anyUser, n => Assert.Matches("^(AuthController|NotificationsController)\\.|^PriorityLevelsController\\.List$", n));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void AnalyticsReports_ManagersOnly_StaffKeepTheirHome()
    {
        Assert.Equal("manager", RolesOf(Action<AnalyticsController>(nameof(AnalyticsController.Failures))));
        Assert.Equal("manager", RolesOf(Action<AnalyticsController>(nameof(AnalyticsController.Export))));
        Assert.Equal("manager", RolesOf(Action<AnalyticsController>(nameof(AnalyticsController.Technicians))));
        Assert.Equal("manager", RolesOf(Action<AnalyticsController>(nameof(AnalyticsController.Chart))));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void ChecklistChanges_StaffOnly_NotTheAdministrator()
    {
        Assert.Equal("staff", RolesOf(Action<MaintenanceController>(nameof(MaintenanceController.CreateChecklist))));
        Assert.Equal("staff", RolesOf(Action<MaintenanceController>(nameof(MaintenanceController.UpdateChecklist))));
        Assert.Equal("staff", RolesOf(Action<MaintenanceController>(nameof(MaintenanceController.DeleteChecklist))));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void ChecklistList_StaffAndManagers()
    {
        Assert.Equal("staff,manager", RolesOf(Action<MaintenanceController>(nameof(MaintenanceController.Checklists))));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Boundary)]
    public void StaffHome_OverviewAndAttention_StaffAndManagers()
    {
        Assert.Equal("staff,manager", RolesOf(Action<AnalyticsController>(nameof(AnalyticsController.Overview))));
        Assert.Equal("staff,manager", RolesOf(Action<AnalyticsController>(nameof(AnalyticsController.Attention))));
    }
}
