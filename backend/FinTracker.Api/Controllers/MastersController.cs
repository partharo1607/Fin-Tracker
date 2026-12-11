using FinTracker.Api.Data;
using FinTracker.Api.Domain;
using FinTracker.Api.Dtos;
using FinTracker.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinTracker.Api.Controllers;

/// <summary>People (Partners / Directors / Managers), Clients and Service Areas.</summary>
[ApiController]
[Route("api")]
public class MastersController(AppDbContext db, AuditService audit) : ControllerBase
{
    // ---------- Meta: lists for dropdowns ----------
    [HttpGet("meta")]
    public object Meta() => new
    {
        currentMonth = Month.Key(Month.Current()),
        roles = PersonRoles.All,
        billingTypes = BillingTypes.All,
        projectStatuses = ProjectStatuses.All,
        invoiceStatuses = InvoiceStatuses.All.Select(s => new { value = s, label = InvoiceStatuses.Label(s) }),
        actionStatuses = ActionStatuses.All,
        priorities = Priorities.All,
        frequencies = Frequencies.All
    };

    // ---------- People ----------
    [HttpGet("people")]
    public async Task<List<PersonDto>> GetPeople([FromQuery] string? role, [FromQuery] bool includeInactive = false)
    {
        var q = db.People.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(role)) q = q.Where(p => p.Role == role);
        if (!includeInactive) q = q.Where(p => p.IsActive);
        var list = await q.OrderBy(p => p.Role).ThenBy(p => p.FullName).ToListAsync();
        return list.Select(p => p.ToDto()).ToList();
    }

    [HttpPost("people")]
    public async Task<ActionResult<PersonDto>> CreatePerson(PersonSaveDto dto)
    {
        Validate(dto);
        var p = new Person { FullName = dto.FullName.Trim(), Email = Clean(dto.Email), Role = dto.Role, IsActive = dto.IsActive };
        db.People.Add(p);
        await db.SaveChangesAsync();
        audit.Log("Person", p.PersonId, "Create", $"{p.FullName} ({p.Role})");
        await db.SaveChangesAsync();
        return p.ToDto();
    }

    [HttpPut("people/{id:int}")]
    public async Task<ActionResult<PersonDto>> UpdatePerson(int id, PersonSaveDto dto)
    {
        Validate(dto);
        var p = await db.People.FindAsync(id);
        if (p is null) return NotFound();
        p.FullName = dto.FullName.Trim();
        p.Email = Clean(dto.Email);
        p.Role = dto.Role;
        p.IsActive = dto.IsActive;
        audit.Log("Person", id, "Update", $"{p.FullName} ({p.Role})");
        await db.SaveChangesAsync();
        return p.ToDto();
    }

    [HttpDelete("people/{id:int}")]
    public async Task<IActionResult> DeletePerson(int id)
    {
        var p = await db.People.FindAsync(id);
        if (p is null) return NotFound();
        var used = await db.Projects.AnyAsync(x => x.PartnerId == id || x.DirectorId == id || x.ManagerId == id);
        if (used) return Conflict(new { message = "This person is linked to projects. Mark them inactive instead." });
        if (await db.GeneralActionItems.AnyAsync(g => g.PersonId == id))
            return Conflict(new { message = "This person has general action items. Mark them inactive instead." });
        db.People.Remove(p);
        audit.Log("Person", id, "Delete", p.FullName);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Clients ----------
    [HttpGet("clients")]
    public async Task<List<NamedDto>> GetClients([FromQuery] bool includeInactive = false) =>
        await db.Clients.AsNoTracking()
            .Where(c => includeInactive || c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new NamedDto(c.ClientId, c.Name, c.IsActive))
            .ToListAsync();

    [HttpPost("clients")]
    public async Task<ActionResult<NamedDto>> CreateClient(NamedSaveDto dto)
    {
        var name = Required(dto.Name, "Client name");
        var c = new Client { Name = name, IsActive = dto.IsActive };
        db.Clients.Add(c);
        await db.SaveChangesAsync();
        audit.Log("Client", c.ClientId, "Create", name);
        await db.SaveChangesAsync();
        return new NamedDto(c.ClientId, c.Name, c.IsActive);
    }

    [HttpPut("clients/{id:int}")]
    public async Task<ActionResult<NamedDto>> UpdateClient(int id, NamedSaveDto dto)
    {
        var c = await db.Clients.FindAsync(id);
        if (c is null) return NotFound();
        c.Name = Required(dto.Name, "Client name");
        c.IsActive = dto.IsActive;
        audit.Log("Client", id, "Update", c.Name);
        await db.SaveChangesAsync();
        return new NamedDto(c.ClientId, c.Name, c.IsActive);
    }

    [HttpDelete("clients/{id:int}")]
    public async Task<IActionResult> DeleteClient(int id)
    {
        var c = await db.Clients.FindAsync(id);
        if (c is null) return NotFound();
        if (await db.Projects.AnyAsync(p => p.ClientId == id))
            return Conflict(new { message = "This client has projects. Mark it inactive instead." });
        db.Clients.Remove(c);
        audit.Log("Client", id, "Delete", c.Name);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Service areas ----------
    [HttpGet("service-areas")]
    public async Task<List<NamedDto>> GetServiceAreas([FromQuery] bool includeInactive = false) =>
        await db.ServiceAreas.AsNoTracking()
            .Where(s => includeInactive || s.IsActive)
            .OrderBy(s => s.Name)
            .Select(s => new NamedDto(s.ServiceAreaId, s.Name, s.IsActive))
            .ToListAsync();

    [HttpPost("service-areas")]
    public async Task<ActionResult<NamedDto>> CreateServiceArea(NamedSaveDto dto)
    {
        var s = new ServiceArea { Name = Required(dto.Name, "Service area"), IsActive = dto.IsActive };
        db.ServiceAreas.Add(s);
        await db.SaveChangesAsync();
        return new NamedDto(s.ServiceAreaId, s.Name, s.IsActive);
    }

    [HttpPut("service-areas/{id:int}")]
    public async Task<ActionResult<NamedDto>> UpdateServiceArea(int id, NamedSaveDto dto)
    {
        var s = await db.ServiceAreas.FindAsync(id);
        if (s is null) return NotFound();
        s.Name = Required(dto.Name, "Service area");
        s.IsActive = dto.IsActive;
        await db.SaveChangesAsync();
        return new NamedDto(s.ServiceAreaId, s.Name, s.IsActive);
    }

    [HttpDelete("service-areas/{id:int}")]
    public async Task<IActionResult> DeleteServiceArea(int id)
    {
        var s = await db.ServiceAreas.FindAsync(id);
        if (s is null) return NotFound();
        if (await db.Projects.AnyAsync(p => p.ServiceAreaId == id))
            return Conflict(new { message = "This service area is used by projects. Mark it inactive instead." });
        db.ServiceAreas.Remove(s);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- helpers ----------
    private static void Validate(PersonSaveDto dto)
    {
        Required(dto.FullName, "Name");
        if (!PersonRoles.All.Contains(dto.Role))
            throw new ArgumentException($"Role must be one of: {string.Join(", ", PersonRoles.All)}.");
    }

    private static string Required(string? value, string field) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException($"{field} is required.") : value.Trim();

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
