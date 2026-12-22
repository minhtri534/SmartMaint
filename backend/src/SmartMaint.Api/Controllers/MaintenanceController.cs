using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SmartMaint.Api.Common.Security;
using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Modules.Maintenance;
using SmartMaint.Api.Modules.Maintenance.Dtos;

namespace SmartMaint.Api.Controllers;

/// <summary>
/// F2 preventive maintenance: checklist templates (Staff edit, Manager read) and plans (Staff make, Manager approve, both read).
/// The work orders themselves are cases (CasesController: tasks, complete-checklist).
/// </summary>
[ApiController]
[Route("api/maintenance")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
public sealed class MaintenanceController(IChecklistService checklists, IMaintenancePlanService plans) : ControllerBase
{
    // ----- checklist templates -----

    [HttpGet("checklists")]
    [AuthorizeRoles(UserRole.Staff, UserRole.Manager)]
    public Task<IReadOnlyList<ChecklistResponse>> Checklists(CancellationToken ct) => checklists.ListAsync(ct);

    [HttpPost("checklists")]
    [AuthorizeRoles(UserRole.Staff)]
    public Task<ChecklistResponse> CreateChecklist(ChecklistRequest request, CancellationToken ct) =>
        checklists.SaveAsync(null, request, ct);

    [HttpPut("checklists/{id:long}")]
    [AuthorizeRoles(UserRole.Staff)]
    public Task<ChecklistResponse> UpdateChecklist(long id, ChecklistRequest request, CancellationToken ct) =>
        checklists.SaveAsync(id, request, ct);

    [HttpDelete("checklists/{id:long}")]
    [AuthorizeRoles(UserRole.Staff)]
    public Task DeleteChecklist(long id, CancellationToken ct) => checklists.DeleteAsync(id, ct);

    // ----- plans (PM-01..03; meeting note 18/11: triggers, a work orders tab, archive) -----

    [HttpGet("plans")]
    [AuthorizeRoles(UserRole.Staff, UserRole.Manager)]
    public Task<IReadOnlyList<PlanSummaryResponse>> Plans(CancellationToken ct) => plans.ListAsync(ct);

    [HttpGet("plans/{id:long}")]
    [AuthorizeRoles(UserRole.Staff, UserRole.Manager)]
    public Task<PlanDetailResponse> Plan(long id, CancellationToken ct) => plans.GetAsync(id, ct);

    [HttpGet("plans/{id:long}/work-orders")]
    [AuthorizeRoles(UserRole.Staff, UserRole.Manager)]
    public Task<IReadOnlyList<PlanWorkOrderResponse>> PlanWorkOrders(long id, CancellationToken ct) =>
        plans.WorkOrdersAsync(id, ct);

    [HttpPost("plans")]
    [AuthorizeRoles(UserRole.Staff)]
    public Task<PlanDetailResponse> CreatePlan(NewPlanRequest request, CancellationToken ct) => plans.CreateAsync(request, ct);

    [HttpPut("plans/{id:long}")]
    [AuthorizeRoles(UserRole.Staff)]
    public Task<PlanDetailResponse> UpdatePlan(long id, PlanRequest request, CancellationToken ct) =>
        plans.UpdateAsync(id, request, ct);

    // ----- triggers (meeting note 01/12: edited apart from the plan) -----

    [HttpPost("plans/{id:long}/triggers")]
    [AuthorizeRoles(UserRole.Staff)]
    public Task<PlanDetailResponse> AddTrigger(long id, TriggerRequest request, CancellationToken ct) =>
        plans.AddTriggerAsync(id, request, ct);

    [HttpPut("plans/{id:long}/triggers/{triggerId:long}")]
    [AuthorizeRoles(UserRole.Staff)]
    public Task<PlanDetailResponse> UpdateTrigger(long id, long triggerId, TriggerRequest request, CancellationToken ct) =>
        plans.UpdateTriggerAsync(id, triggerId, request, ct);

    [HttpDelete("plans/{id:long}/triggers/{triggerId:long}")]
    [AuthorizeRoles(UserRole.Staff)]
    public Task<PlanDetailResponse> DeleteTrigger(long id, long triggerId, [FromQuery] int? version, CancellationToken ct) =>
        plans.DeleteTriggerAsync(id, triggerId, ct, version);

    [HttpPost("plans/{id:long}/approve")]
    [AuthorizeRoles(UserRole.Manager)]
    public Task<PlanDetailResponse> Approve(
        long id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ApprovePlanRequest? request, CancellationToken ct) =>
        plans.ApproveAsync(id, ct, request?.Version);

    [HttpPost("plans/{id:long}/reject")]
    [AuthorizeRoles(UserRole.Manager)]
    public Task<PlanDetailResponse> Reject(long id, RejectPlanRequest request, CancellationToken ct) =>
        plans.RejectAsync(id, request, ct);

    [HttpPost("plans/{id:long}/pause")]
    [AuthorizeRoles(UserRole.Staff)]
    public Task<PlanDetailResponse> Pause(long id, CancellationToken ct) => plans.PauseAsync(id, ct);

    [HttpPost("plans/{id:long}/resume")]
    [AuthorizeRoles(UserRole.Staff)]
    public Task<PlanDetailResponse> Resume(long id, CancellationToken ct) => plans.ResumeAsync(id, ct);

    [HttpPost("plans/{id:long}/archive")]
    [AuthorizeRoles(UserRole.Staff)]
    public Task<PlanDetailResponse> Archive(long id, CancellationToken ct) => plans.ArchiveAsync(id, ct);
}
