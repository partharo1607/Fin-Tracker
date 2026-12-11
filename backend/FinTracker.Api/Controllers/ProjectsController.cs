using FinTracker.Api.Data;
using FinTracker.Api.Domain;
using FinTracker.Api.Dtos;
using FinTracker.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinTracker.Api.Controllers;

[ApiController]
[Route("api/projects")]
public class ProjectsController(AppDbContext db, TrackerService tracker, AuditService audit) : ControllerBase
{
    [HttpGet]
    public async Task<List<ProjectListItemDto>> List([FromQuery] ProjectFilter filter)
    {
        var projects = await db.ProjectsWithLookups().AsNoTracking()
            .ApplyFilter(filter)
            .OrderBy(p => p.Client.Name).ThenBy(p => p.WbsL2)
            .ToListAsync();
        return await ToListItemsAsync(projects);
    }

    /// <summary>How many current-month invoices are waiting for an action item (0 = nothing to ask).</summary>
    [HttpGet("invoice-actions/missing")]
    public async Task<object> MissingInvoiceActions() =>
        new { count = await tracker.CountMissingInvoiceActionsAsync(Month.Current()) };

    /// <summary>Creates the current month's invoice action items that don't exist yet.</summary>
    [HttpPost("invoice-actions")]
    public async Task<object> CreateInvoiceActions() =>
        new { created = await tracker.CreateMissingInvoiceActionsAsync(Month.Current()) };

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProjectDetailDto>> Get(int id)
    {
        var p = await db.ProjectsWithLookups().AsNoTracking().FirstOrDefaultAsync(x => x.ProjectId == id);
        if (p is null) return NotFound();

        // make sure the current month's rows exist before showing the project
        await tracker.EnsureMonthAsync(Month.Current());

        var today = Month.Today();
        var invoices = await db.InvoiceTracking.AsNoTracking()
            .Where(i => i.ProjectId == id).OrderByDescending(i => i.PeriodMonth).ToListAsync();
        var actions = await db.ActionItemsWithProject().AsNoTracking()
            .Where(a => a.ProjectId == id)
            .OrderBy(a => a.Status == ActionStatuses.Done || a.Status == ActionStatuses.Cancelled)
            .ThenBy(a => a.DueDate)
            .ToListAsync();
        var recurring = await db.RecurringActions.AsNoTracking()
            .Where(r => r.ProjectId == id).OrderBy(r => r.Title).ToListAsync();
        var notes = await db.ProjectNotes.AsNoTracking()
            .Where(n => n.ProjectId == id).OrderByDescending(n => n.NoteDate).ThenByDescending(n => n.NoteId).ToListAsync();

        var item = (await ToListItemsAsync([p]))[0];
        return new ProjectDetailDto(
            item, p.ClosureReason,
            invoices.Select(i => i.ToDto()).ToList(),
            await db.ToDtosAsync(actions),
            recurring.Select(r => r.ToDto()).ToList(),
            notes.Select(n => n.ToDto()).ToList());
    }

    [HttpPost]
    public async Task<ActionResult<ProjectListItemDto>> Create(ProjectSaveDto dto)
    {
        await ValidateAsync(dto, null);
        var p = new Project
        {
            WbsL2 = dto.WbsL2.Trim(),
            WbsDescription = Clean(dto.WbsDescription),
            ClientId = dto.ClientId,
            PartnerId = dto.PartnerId,
            DirectorId = dto.DirectorId,
            ManagerId = dto.ManagerId,
            ServiceAreaId = dto.ServiceAreaId,
            BillingType = dto.BillingType,
            StartDate = dto.StartDate,
            Status = ProjectStatuses.Active,
            UpdatedBy = audit.CurrentUser
        };
        db.Projects.Add(p);
        await db.SaveChangesAsync();
        audit.Log("Project", p.ProjectId, "Create", $"{p.WbsL2} ({p.BillingType})");
        await db.SaveChangesAsync();

        await tracker.EnsureMonthAsync(Month.Current());
        return await ListItemAsync(p.ProjectId);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ProjectListItemDto>> Update(int id, ProjectSaveDto dto)
    {
        var p = await db.ProjectsWithLookups().FirstOrDefaultAsync(x => x.ProjectId == id);
        if (p is null) return NotFound();
        await ValidateAsync(dto, id);

        var changes = new List<string>();
        if (p.ManagerId != dto.ManagerId)
        {
            var newMgr = await db.People.FindAsync(dto.ManagerId);
            var msg = $"Engagement Manager changed from {p.Manager.FullName} to {newMgr!.FullName}.";
            changes.Add(msg);
            db.ProjectNotes.Add(new ProjectNote { ProjectId = id, NoteDate = Month.Today(), NoteText = msg });
        }
        if (p.BillingType != dto.BillingType)
        {
            var msg = $"Billing type changed from {p.BillingType} to {dto.BillingType}.";
            changes.Add(msg);
            db.ProjectNotes.Add(new ProjectNote { ProjectId = id, NoteDate = Month.Today(), NoteText = msg });
        }

        var switchedToCentral = p.BillingType == BillingTypes.Direct && dto.BillingType == BillingTypes.Central;

        p.WbsL2 = dto.WbsL2.Trim();
        p.WbsDescription = Clean(dto.WbsDescription);
        p.ClientId = dto.ClientId;
        p.PartnerId = dto.PartnerId;
        p.DirectorId = dto.DirectorId;
        p.ManagerId = dto.ManagerId;
        p.ServiceAreaId = dto.ServiceAreaId;
        p.BillingType = dto.BillingType;
        p.StartDate = dto.StartDate;
        p.UpdatedBy = audit.CurrentUser;

        if (switchedToCentral) await tracker.HandleSwitchToCentralAsync(p);

        audit.Log("Project", id, "Update", changes.Count > 0 ? string.Join(" ", changes) : p.WbsL2);
        await db.SaveChangesAsync();

        if (p.Status == ProjectStatuses.Active && p.BillingType == BillingTypes.Direct)
            await tracker.EnsureMonthAsync(Month.Current());

        return await ListItemAsync(id);
    }

    [HttpPost("{id:int}/close")]
    public async Task<ActionResult<ProjectListItemDto>> Close(int id, CloseProjectDto dto)
    {
        var p = await db.Projects.FindAsync(id);
        if (p is null) return NotFound();
        if (p.Status == ProjectStatuses.Closed) return Conflict(new { message = "Project is already closed." });

        p.Status = ProjectStatuses.Closed;
        p.ClosedDate = dto.ClosedDate ?? Month.Today();
        p.ClosureReason = Clean(dto.Reason);
        p.UpdatedBy = audit.CurrentUser;

        // stop recurring items
        await db.RecurringActions.Where(r => r.ProjectId == id && r.IsActive)
            .ForEachAsync(r => r.IsActive = false);

        if (dto.CancelOpenItems)
            await tracker.CancelOpenItemsAsync(p, "Project closed");

        db.ProjectNotes.Add(new ProjectNote
        {
            ProjectId = id,
            NoteDate = p.ClosedDate.Value,
            NoteText = "Project closed." + (p.ClosureReason is null ? "" : $" Reason: {p.ClosureReason}")
        });
        audit.Log("Project", id, "Close", p.ClosureReason);
        await db.SaveChangesAsync();
        return await ListItemAsync(id);
    }

    [HttpPost("{id:int}/reopen")]
    public async Task<ActionResult<ProjectListItemDto>> Reopen(int id)
    {
        var p = await db.Projects.FindAsync(id);
        if (p is null) return NotFound();
        p.Status = ProjectStatuses.Active;
        p.ClosedDate = null;
        p.ClosureReason = null;
        p.UpdatedBy = audit.CurrentUser;
        db.ProjectNotes.Add(new ProjectNote { ProjectId = id, NoteDate = Month.Today(), NoteText = "Project re-opened." });
        audit.Log("Project", id, "Reopen");
        await db.SaveChangesAsync();
        await tracker.EnsureMonthAsync(Month.Current());
        return await ListItemAsync(id);
    }

    /// <summary>Permanently deletes a project and all its history. Meant for mistakes only - use Close normally.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var p = await db.Projects.FindAsync(id);
        if (p is null) return NotFound();

        await using var tx = await db.Database.BeginTransactionAsync();
        await db.ActionItemUpdates.Where(u => u.ActionItem.ProjectId == id).ExecuteDeleteAsync();
        await db.ActionItems.Where(a => a.ProjectId == id).ExecuteDeleteAsync();
        await db.RecurringActions.Where(r => r.ProjectId == id).ExecuteDeleteAsync();
        await db.InvoiceTracking.Where(i => i.ProjectId == id).ExecuteDeleteAsync();
        await db.ProjectNotes.Where(n => n.ProjectId == id).ExecuteDeleteAsync();
        await db.GeneralUpdates.Where(u => u.ProjectId == id).ExecuteDeleteAsync();
        db.Projects.Remove(p);
        audit.Log("Project", id, "Delete", p.WbsL2);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    // ---------- Notes ----------
    // ---------- General updates (free text, stamped with date and time) ----------
    [HttpGet("{id:int}/general-updates")]
    public async Task<List<GeneralUpdateDto>> GeneralUpdates(int id) =>
        (await db.GeneralUpdates.AsNoTracking().Where(u => u.ProjectId == id)
            .OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.GeneralUpdateId).ToListAsync())
        .Select(u => u.ToDto()).ToList();

    [HttpPost("{id:int}/general-updates")]
    public async Task<ActionResult<GeneralUpdateDto>> AddGeneralUpdate(int id, GeneralUpdateSaveDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.UpdateText)) return BadRequest(new { message = "Update description is required." });
        if (!await db.Projects.AnyAsync(p => p.ProjectId == id)) return NotFound();
        var text = dto.UpdateText.Trim();
        var u = new GeneralUpdate { ProjectId = id, UpdateText = text.Length > 2000 ? text[..2000] : text };
        db.GeneralUpdates.Add(u);
        await db.SaveChangesAsync();
        audit.Log("GeneralUpdate", u.GeneralUpdateId, "Create", u.UpdateText);
        await db.SaveChangesAsync();
        return u.ToDto();
    }

    [HttpGet("{id:int}/notes")]
    public async Task<List<NoteDto>> Notes(int id) =>
        (await db.ProjectNotes.AsNoTracking().Where(n => n.ProjectId == id)
            .OrderByDescending(n => n.NoteDate).ThenByDescending(n => n.NoteId).ToListAsync())
        .Select(n => n.ToDto()).ToList();

    [HttpPost("{id:int}/notes")]
    public async Task<ActionResult<NoteDto>> AddNote(int id, NoteSaveDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.NoteText)) return BadRequest(new { message = "Note text is required." });
        if (!await db.Projects.AnyAsync(p => p.ProjectId == id)) return NotFound();
        var n = new ProjectNote { ProjectId = id, NoteDate = dto.NoteDate ?? Month.Today(), NoteText = dto.NoteText.Trim() };
        db.ProjectNotes.Add(n);
        await db.SaveChangesAsync();
        return n.ToDto();
    }

    [HttpDelete("notes/{noteId:int}")]
    public async Task<IActionResult> DeleteNote(int noteId)
    {
        var n = await db.ProjectNotes.FindAsync(noteId);
        if (n is null) return NotFound();
        db.ProjectNotes.Remove(n);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- helpers ----------
    private async Task<ProjectListItemDto> ListItemAsync(int id)
    {
        var p = await db.ProjectsWithLookups().AsNoTracking().FirstAsync(x => x.ProjectId == id);
        return (await ToListItemsAsync([p]))[0];
    }

    private async Task<List<ProjectListItemDto>> ToListItemsAsync(List<Project> projects)
    {
        var ids = projects.Select(p => p.ProjectId).ToList();
        var month = Month.Current();

        var openCounts = await db.ActionItems
            .Where(a => ids.Contains(a.ProjectId) && ActionStatuses.Pending.Contains(a.Status))
            .GroupBy(a => a.ProjectId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        var invoiceStatus = await db.InvoiceTracking
            .Where(i => ids.Contains(i.ProjectId) && i.PeriodMonth == month)
            .ToDictionaryAsync(i => i.ProjectId, i => i.Status);

        var wbsCodes = projects.Select(p => p.WbsL2).ToList();
        var financials = await db.ProjectFinancials.AsNoTracking()
            .Where(f => wbsCodes.Contains(f.WbsCode))
            .ToDictionaryAsync(f => f.WbsCode);

        return projects.Select(p =>
        {
            financials.TryGetValue(p.WbsL2, out var fin);
            return p.ToListItem(
                openCounts.GetValueOrDefault(p.ProjectId),
                p.BillingType == BillingTypes.Central ? null : invoiceStatus.GetValueOrDefault(p.ProjectId),
                fin?.Nsr,
                fin?.Wip);
        }).ToList();
    }

    private async Task ValidateAsync(ProjectSaveDto dto, int? id)
    {
        if (string.IsNullOrWhiteSpace(dto.WbsL2)) throw new ArgumentException("WBS-L2 is required.");
        if (!BillingTypes.All.Contains(dto.BillingType))
            throw new ArgumentException("Billing type must be Direct or Central.");

        var wbs = dto.WbsL2.Trim();
        if (await db.Projects.AnyAsync(p => p.WbsL2 == wbs && p.ProjectId != id))
            throw new InvalidOperationException($"WBS-L2 '{wbs}' already exists.");

        if (!await db.Clients.AnyAsync(c => c.ClientId == dto.ClientId)) throw new ArgumentException("Client not found.");
        if (!await db.People.AnyAsync(p => p.PersonId == dto.PartnerId)) throw new ArgumentException("Partner not found.");
        if (!await db.People.AnyAsync(p => p.PersonId == dto.ManagerId)) throw new ArgumentException("Engagement Manager not found.");
        if (dto.DirectorId is { } d && !await db.People.AnyAsync(p => p.PersonId == d)) throw new ArgumentException("Director not found.");
        if (dto.ServiceAreaId is { } s && !await db.ServiceAreas.AnyAsync(x => x.ServiceAreaId == s)) throw new ArgumentException("Service area not found.");
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
