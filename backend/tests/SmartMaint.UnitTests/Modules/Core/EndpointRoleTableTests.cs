using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Controllers;
using SmartMaint.Api.Data.Conventions;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.UnitTests.Common;

namespace SmartMaint.UnitTests.Modules.Core;

/// <summary>
/// The permission table of the whole API (finding BR-3): one row per endpoint, compared with the real attributes of every
/// controller action. A new endpoint without a row, a removed one or a changed role fails and is named in the message;
/// change the row on purpose, in the same commit.
/// </summary>
public sealed class EndpointRoleTableTests
{
    /// <summary>Method, route, then who may call it: roles, "signed-in" (any role) or "public" (no sign-in).</summary>
    private const string Table = """
        // Accounts
        GET    api/accounts/overview                                       admin
        GET    api/accounts                                                admin
        GET    api/accounts/building-staff                                 admin
        GET    api/accounts/{id:long}                                      admin
        POST   api/accounts                                                admin
        PUT    api/accounts/{id:long}                                      admin
        POST   api/accounts/{id:long}/deactivate                           admin
        POST   api/accounts/{id:long}/reactivate                           admin
        POST   api/accounts/{id:long}/reset-password                       admin
        POST   api/accounts/{id:long}/unlock                               admin
        DELETE api/accounts/{id:long}                                      admin
        // AiActivity
        GET    api/ai-activity                                             admin
        GET    api/ai-activity/summary                                     admin
        // Ai
        POST   api/ai/request-suggestion                                   customer
        POST   api/ai/technician-suggestion                                staff
        POST   api/ai/slot-explanation                                     staff, manager
        GET    api/ai/chat                                                 customer, staff, technician, manager
        POST   api/ai/chat                                                 customer, staff, technician, manager
        // Analytics
        GET    api/analytics/overview                                      staff, manager
        GET    api/analytics/technicians                                   manager
        GET    api/analytics/failures                                      manager
        GET    api/analytics/attention                                     staff, manager
        GET    api/analytics/chart                                         manager
        GET    api/analytics/export                                        manager
        // AssetChanges
        GET    api/asset-changes                                           staff, manager
        GET    api/asset-changes/{id:long}                                 staff, manager
        POST   api/asset-changes                                           staff
        PUT    api/asset-changes/{id:long}                                 staff
        DELETE api/asset-changes/{id:long}                                 staff
        POST   api/asset-changes/{id:long}/submit                          staff
        POST   api/asset-changes/{id:long}/withdraw                        staff
        POST   api/asset-changes/{id:long}/approve                         manager
        POST   api/asset-changes/{id:long}/reject                          manager
        // Assets
        GET    api/asset-register                                          staff, manager, admin
        GET    api/asset-register/{id:long}                                staff, manager, admin
        GET    api/asset-register/{id:long}/qr-target                      customer, staff, technician, manager, admin
        // AuditLogs
        GET    api/audit-logs                                              admin
        // Auth
        POST   api/auth/login                                              public
        GET    api/auth/me                                                 signed-in
        POST   api/auth/change-password                                    signed-in
        // Cases
        GET    api/cases                                                   customer, staff, technician, manager
        GET    api/cases/{id:long}                                         customer, staff, technician, manager
        GET    api/cases/{id:long}/follower-options                        staff
        PUT    api/cases/{id:long}/followers                               staff
        POST   api/cases/{id:long}/reassign                                staff
        PUT    api/cases/{id:long}/costs/{costId:long}                     technician
        POST   api/cases                                                   customer
        POST   api/cases/{id:long}/cancel                                  customer, staff
        POST   api/cases/{id:long}/approve                                 staff
        POST   api/cases/{id:long}/reject                                  staff
        PUT    api/cases/{id:long}                                         staff
        POST   api/cases/{id:long}/accept                                  technician
        POST   api/cases/{id:long}/decline                                 technician
        POST   api/cases/{id:long}/start                                   technician
        POST   api/cases/{id:long}/hold                                    technician
        PUT    api/cases/{id:long}/hours                                   technician
        POST   api/cases/{id:long}/costs                                   technician
        POST   api/cases/{id:long}/resume                                  technician
        POST   api/cases/{id:long}/complete                                technician
        POST   api/cases/{id:long}/rating                                  customer
        POST   api/cases/{id:long}/due                                     staff
        POST   api/cases/{id:long}/not-fixed                               customer
        POST   api/cases/{id:long}/not-fixed/accept                        staff
        POST   api/cases/{id:long}/reopen                                  staff
        POST   api/cases/{id:long}/not-fixed/decline                       staff
        PUT    api/cases/{id:long}/costs                                   staff
        POST   api/cases/{id:long}/tasks/{taskId:long}                     technician
        POST   api/cases/{id:long}/tasks/{taskId:long}/third-party         staff
        POST   api/cases/{id:long}/acknowledge                             staff
        POST   api/cases/{id:long}/log                                     staff
        PUT    api/cases/{id:long}/incident-report                         staff
        POST   api/cases/{id:long}/request-decision                        technician
        POST   api/cases/{id:long}/outsource                               staff
        // CatalogAdmin
        GET    api/catalog/case-categories                                 admin
        POST   api/catalog/case-categories                                 admin
        PUT    api/catalog/case-categories/{id:long}                       admin
        DELETE api/catalog/case-categories/{id:long}                       admin
        POST   api/catalog/case-categories/{id:long}/archive               admin
        POST   api/catalog/case-categories/{id:long}/restore               admin
        GET    api/catalog/asset-categories                                admin
        POST   api/catalog/asset-categories                                admin
        PUT    api/catalog/asset-categories/{id:long}                      admin
        DELETE api/catalog/asset-categories/{id:long}                      admin
        GET    api/catalog/asset-types                                     admin
        POST   api/catalog/asset-types                                     admin
        PUT    api/catalog/asset-types/{id:long}                           admin
        DELETE api/catalog/asset-types/{id:long}                           admin
        GET    api/catalog/manufacturers                                   admin
        POST   api/catalog/manufacturers                                   admin
        PUT    api/catalog/manufacturers/{id:long}                         admin
        DELETE api/catalog/manufacturers/{id:long}                         admin
        GET    api/catalog/specialties                                     admin
        POST   api/catalog/specialties                                     admin
        PUT    api/catalog/specialties/{id:long}                           admin
        DELETE api/catalog/specialties/{id:long}                           admin
        POST   api/catalog/specialties/{id:long}/archive                   admin
        POST   api/catalog/specialties/{id:long}/restore                   admin
        // Catalog
        GET    api/service-types                                           customer, staff, technician, manager, admin
        GET    api/buildings                                               customer, staff, technician, manager, admin
        GET    api/assets                                                  customer, staff, technician, manager, admin
        GET    api/technicians                                             staff
        GET    api/asset-types                                             staff, manager, admin
        GET    api/manufacturers                                           staff, manager, admin
        GET    api/specialties                                             staff, admin
        // Facilities
        GET    api/facilities/tree                                         staff, manager, admin
        GET    api/facilities/floors/{id:long}/plan                        staff, technician, manager, admin
        // Maintenance
        GET    api/maintenance/checklists                                  staff, manager
        POST   api/maintenance/checklists                                  staff
        PUT    api/maintenance/checklists/{id:long}                        staff
        DELETE api/maintenance/checklists/{id:long}                        staff
        GET    api/maintenance/plans                                       staff, manager
        GET    api/maintenance/plans/{id:long}                             staff, manager
        GET    api/maintenance/plans/{id:long}/work-orders                 staff, manager
        POST   api/maintenance/plans                                       staff
        PUT    api/maintenance/plans/{id:long}                             staff
        POST   api/maintenance/plans/{id:long}/triggers                    staff
        PUT    api/maintenance/plans/{id:long}/triggers/{triggerId:long}   staff
        DELETE api/maintenance/plans/{id:long}/triggers/{triggerId:long}   staff
        POST   api/maintenance/plans/{id:long}/approve                     manager
        POST   api/maintenance/plans/{id:long}/reject                      manager
        POST   api/maintenance/plans/{id:long}/pause                       staff
        POST   api/maintenance/plans/{id:long}/resume                      staff
        POST   api/maintenance/plans/{id:long}/archive                     staff
        // Notifications
        GET    api/notifications                                           signed-in
        // PriorityLevels
        GET    api/priority-levels                                         signed-in
        PUT    api/priority-levels/{id:long}/sla                           admin
        // Schedule
        GET    api/schedule                                                staff, technician, manager
        POST   api/schedule/suggestions                                    staff, manager
        """;

    [Fact]
    [Trait(TestType.Key, TestType.Normal)]
    public void EveryEndpoint_HasExactlyTheRolesOfTheTable()
    {
        var differences = Differences(Parse(Table), ActualEndpoints());

        Assert.True(differences.Count == 0,
            "The API and the table in EndpointRoleTableTests differ:" + Environment.NewLine + string.Join(Environment.NewLine, differences));
    }

    [Fact]
    [Trait(TestType.Key, TestType.Abnormal)]
    public void ChangedRoleNewAndRemovedEndpoint_AreNamed()
    {
        var table = Parse("""
            // Comments and empty lines are skipped

            GET    api/cases        staff, manager
            DELETE api/cases/{id}   staff
            """);
        var actual = new Dictionary<string, string> { ["GET api/cases"] = "staff", ["POST api/cases"] = "customer" };

        Assert.Equal(
            [
                "DELETE api/cases/{id}: in the table (staff), but the API has no such endpoint",
                "GET api/cases: the API allows staff, the table says staff, manager",
                "POST api/cases: new endpoint without a row (who may call it: customer)",
            ],
            Differences(table, actual));
    }

    [Theory]
    [Trait(TestType.Key, TestType.Boundary)]
    [InlineData(null, null, "signed-in")]
    [InlineData("admin", null, "admin")]
    [InlineData(null, "manager,staff", "staff, manager")]
    // ASP.NET Core checks the controller's rule AND the action's: an action can narrow the roles, never widen them.
    [InlineData("staff,manager", "manager,admin", "manager")]
    [InlineData("staff", "admin", "nobody")]
    public void ControllerAndActionRoles_BothApply(string? controller, string? action, string expected) =>
        Assert.Equal(expected, Allowed(controller, action));

    private static Dictionary<string, string> Parse(string table) =>
        table.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(line => !line.StartsWith("//", StringComparison.Ordinal))
            .Select(line => line.Split(' ', 3, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .ToDictionary(parts => $"{parts[0]} {parts[1]}", parts => parts[2]);

    private static List<string> Differences(Dictionary<string, string> table, Dictionary<string, string> actual) =>
        table.Keys.Union(actual.Keys).Order(StringComparer.Ordinal)
            .Select(endpoint => (table.GetValueOrDefault(endpoint), actual.GetValueOrDefault(endpoint)) switch
            {
                (null, var roles) => $"{endpoint}: new endpoint without a row (who may call it: {roles})",
                (var roles, null) => $"{endpoint}: in the table ({roles}), but the API has no such endpoint",
                var (expected, roles) when expected != roles => $"{endpoint}: the API allows {roles}, the table says {expected}",
                _ => null,
            })
            .OfType<string>()
            .ToList();

    private static Dictionary<string, string> ActualEndpoints()
    {
        var endpoints = new Dictionary<string, string>();
        foreach (var controller in typeof(AuthController).Assembly.GetTypes().Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract))
        {
            foreach (var action in controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                foreach (var http in action.GetCustomAttributes<HttpMethodAttribute>())
                {
                    var route = string.Join('/', new[] { controller.GetCustomAttribute<RouteAttribute>()?.Template, http.Template }
                        .Where(part => !string.IsNullOrEmpty(part)));
                    // Add fails on two actions with the same method and route.
                    endpoints.Add($"{http.HttpMethods.Single()} {route}", RolesOf(controller, action));
                }
            }
        }

        return endpoints;
    }

    private static string RolesOf(Type controller, MethodInfo action) =>
        action.IsDefined(typeof(AllowAnonymousAttribute)) || controller.IsDefined(typeof(AllowAnonymousAttribute))
            ? "public"
            : Allowed(controller.GetCustomAttribute<AuthorizeRolesAttribute>()?.Roles, action.GetCustomAttribute<AuthorizeRolesAttribute>()?.Roles);

    /// <summary>No rule at all still needs a signed-in user (the fallback policy of the API).</summary>
    private static string Allowed(string? controllerRoles, string? actionRoles)
    {
        var rules = new[] { controllerRoles, actionRoles }.OfType<string>().Select(r => r.Split(',')).ToList();
        if (rules.Count == 0)
        {
            return "signed-in";
        }

        var roles = EnumText.AllTexts<UserRole>().Where(role => rules.All(rule => rule.Contains(role))).ToList();
        return roles.Count == 0 ? "nobody" : string.Join(", ", roles);
    }
}
