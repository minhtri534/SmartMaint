using Microsoft.EntityFrameworkCore;
using SmartMaint.Api.Data;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Entities.Core;
using SmartMaint.Api.Modules.Audit;
using SmartMaint.Api.Modules.PriorityLevels.Dtos;

namespace SmartMaint.Api.Modules.PriorityLevels;

internal sealed class PriorityLevelService(AppDbContext db, IAuditService audit) : IPriorityLevelService
{
    public async Task<IReadOnlyList<PriorityLevelResponse>> ListAsync(CancellationToken cancellationToken) =>
        (await db.PriorityLevels.AsNoTracking().ToListAsync(cancellationToken))
        .OrderBy(p => p.Code)
        .Select(ToResponse)
        .ToList();

    public async Task<PriorityLevelResponse> UpdateSlaAsync(long id, UpdateSlaRequest request, CancellationToken cancellationToken)
    {
        var level = await db.PriorityLevels.SingleOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw PriorityLevelErrors.NotFound();

        // Council 21/12: a more urgent level is never given more time than a less urgent one (Emergency < High < Normal
        // < Low; equal is allowed).
        var others = await db.PriorityLevels.AsNoTracking().Where(p => p.Id != id).ToListAsync(cancellationToken);
        var tighter = others.Where(p => p.Code < level.Code && p.SlaHours > request.SlaHours).OrderBy(p => p.Code).FirstOrDefault();
        if (tighter is not null)
        {
            throw PriorityLevelErrors.OutOfOrder($"{tighter.Name} has {tighter.SlaHours} h: {level.Name} needs at least that.");
        }

        var looser = others.Where(p => p.Code > level.Code && p.SlaHours < request.SlaHours).OrderBy(p => p.Code).FirstOrDefault();
        if (looser is not null)
        {
            throw PriorityLevelErrors.OutOfOrder($"{looser.Name} has {looser.SlaHours} h: {level.Name} can have at most that.");
        }

        var before = ToResponse(level);
        level.SlaHours = request.SlaHours;
        var after = ToResponse(level);
        audit.Record(AuditTarget.PriorityLevel, id, AuditOperation.Update, before, after);
        await db.SaveChangesAsync(cancellationToken);
        return after;
    }

    private static PriorityLevelResponse ToResponse(PriorityLevel p) => new(p.Id, p.Code, p.Name, p.Description, p.SlaHours);
}
