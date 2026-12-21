using SmartMaint.Api.Entities.Accounts;
using SmartMaint.Api.Entities.Buildings;
using SmartMaint.Api.Entities.Cases;
using SmartMaint.Api.Modules.Cases.Dtos;
using SmartMaint.Api.Modules.Schedule;
using SmartMaint.UnitTests.Modules.Cases;

namespace SmartMaint.UnitTests.Modules.Schedule;

/// <summary>
/// The Cases world with specialties: Technician does HVAC (fits an AC fault), Technician2 does Plumbing, nobody does
/// Elevator. "Now" is Thursday 29/10/2026 08:00 Vietnam time (the start of a working day).
/// </summary>
public abstract class ScheduleTestBase : CaseTestBase
{
    protected static readonly TimeSpan Vn = TimeSpan.FromHours(7);
    protected readonly Specialty Hvac = new() { Name = "HVAC" };
    protected readonly Specialty Plumbing = new() { Name = "Plumbing" };
    protected readonly Specialty Elevator = new() { Name = "Elevator" };

    protected ScheduleTestBase()
    {
        Clock.Now = Local(0, 8);
        Db.Specialties.AddRange(Hvac, Plumbing, Elevator);
        Db.SaveChanges();
        Db.TechnicianSpecialties.AddRange(
            new TechnicianSpecialty { TechnicianId = Technician.Id, SpecialtyId = Hvac.Id },
            new TechnicianSpecialty { TechnicianId = Technician2.Id, SpecialtyId = Plumbing.Id });
        Db.SaveChanges();
    }

    internal ScheduleService Schedule => new(Db, Me, Clock);

    protected long BuildingA => Db.Rooms.Where(r => r.Id == RoomA.Id).Select(r => r.Floor.BuildingId).Single();

    /// <summary>Vietnam time, <paramref name="days"/> after Thursday 29/10/2026.</summary>
    protected static DateTimeOffset Local(int days, int hour, int minute = 0) =>
        new DateTimeOffset(2026, 10, 29, hour, minute, 0, Vn).AddDays(days);

    /// <summary>A new AC case in building A (or B), approved for <paramref name="technician"/> in that window.</summary>
    protected async Task<long> BookAsync(Account technician, DateTimeOffset start, DateTimeOffset end, Room? room = null)
    {
        var id = (await NewCaseAsync(room: room)).Id;
        As(room == RoomB ? StaffB : Staff);
        await Sut.ApproveAsync(id, new ApproveCaseRequest(CasePriority.Normal, technician.Id, PlannedStartAt: start, PlannedEndAt: end), default);
        return id;
    }
}
