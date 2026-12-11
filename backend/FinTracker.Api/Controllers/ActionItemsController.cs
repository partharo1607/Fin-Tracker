using FinTracker.Api.Data;
using FinTracker.Api.Domain;
using FinTracker.Api.Dtos;
using FinTracker.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinTracker.Api.Controllers;

public class ActionFilter
{
    /// <summary>pending (default: Open + In progress) | all | Open | InProgress | Done | Cancelled</summary>
    public string? Status { get; set; }
    public bool? Overdue { get; set; }
    public string? Source { get; set; }
    public int? ProjectId { get; set; }
    public int? PartnerId { get; set; }
    public int? ManagerId { get; set; }
    public int? ClientId { get; set; }
    public string? Search { get; set; }

    // Multi-select versions: comma-separated lists (e.g. "3,7"). They are combined with the single values above.
    public string? PartnerIds { get; set; }
    public string? ManagerIds { get; set; }
    public string? ClientIds { get; set; }

    public List<int>? PartnerFilter() => Ids(PartnerId, PartnerIds);
    public List<int>? ManagerFilter() => Ids(ManagerId, ManagerIds);
    public List<int>? ClientFilter() => Ids(ClientId, ClientIds);

    /// <summary>Statuses to show (Status may be a comma-separated list); null means every status.</summary>
    public List<string>? StatusFilter()
    {
        var parts = Split(Status);
        if (parts.Count == 0) parts.Add("pending");
        if (parts.Any(p => p.Equals("all", StringComparison.OrdinalIgnoreCase))) return null;

        var result = new List<string>();
        foreach (var p in parts)
        {
            if (p.Equals("pending", StringComparison.OrdinalIgnoreCase)) result.AddRange(ActionStatuses.Pending);
            else if (ActionStatuses.All.FirstOrDefault(s => s.Equals(p, StringComparison.OrdinalIgnoreCase)) is { } s) result.Add(s);
        }
        return result.Count == 0 ? new List<string>(ActionStatuses.Pending) : result.Distinct().ToList();
    }

    /// <summary>Types (Source may be a comma-separated list); null means every type.</summary>
    public List<string>? SourceFilter()
    {
        var result = Split(Source)
            .Select(p => new[] { ActionSources.Manual, ActionSources.Invoice, ActionSources.Recurring, ActionSources.General }
                .FirstOrDefault(s => s.Equals(p, StringComparison.OrdinalIgnoreCase)))
            .Where(s => s is not null).Select(s => s!).Distinct().ToList();
        return result.Count == 0 ? null : result;
    }

    private static List<string> Split(string? csv) =>
        (csv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    private static List<int>? Ids(int? single, string? csv)
    {
        var ids = Split(csv).Select(x => int.TryParse(x, out var n) ? n : (int?)null).Where(n => n.HasValue).Select(n => n!.Value).ToList();
        if (single.HasValue) ids.Add(single.Value);
        return ids.Count == 0 ? null : ids.Distinct().ToList();
    }
}

[ApiController]
[Route("api")]
public class ActionItemsController(AppDbContext db, TrackerService tracker, AuditService audit) : ControllerBase
{
    [HttpGet("action-items")]
    public async Task<List<ActionItemDto>> List([FromQuery] ActionFilter f)
    {
        await tracker.EnsureMonthAsync(Month.Current());
        return await db.AllActionDtosAsync(f);
    }

    internal static IQueryable<ActionItem> Query(AppDbContext db, ActionFilter f)
    {
        var q = db.ActionItemsWithProject().AsNoTracking();
        if (f.StatusFilter() is { } statuses) q = q.Where(a => statuses.Contains(a.Status));

        if (f.Overdue == true)
        {
            var today = Month.Today();
            q = q.Where(a => ActionStatuses.Pending.Contains(a.Status) && a.DueDate != null && a.DueDate < today);
        }
        if (f.SourceFilter() is { } sources) q = q.Where(a => sources.Contains(a.Source));
        if (f.ProjectId is { } pid) q = q.Where(a => a.ProjectId == pid);
        if (f.PartnerFilter() is { } partners) q = q.Where(a => partners.Contains(a.Project.PartnerId));
        if (f.ManagerFilter() is { } mgrs) q = q.Where(a => mgrs.Contains(a.Project.ManagerId));
        if (f.ClientFilter() is { } clients) q = q.Where(a => clients.Contains(a.Project.ClientId));
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            q = q.Where(a => a.Title.Contains(s) || a.Project.WbsL2.Contains(s) || a.Project.Client.Name.Contains(s));
        }

        return q.OrderBy(a => a.Project.Manager.FullName)
                .ThenBy(a => a.Project.Client.Name)
                .ThenBy(a => a.DueDate == null)
                .ThenBy(a => a.DueDate);
    }

    [HttpPost("action-items")]
    public async Task<ActionResult<ActionItemDto>> Create(ActionItemSaveDto dto)
    {
        Validate(dto);
        if (!await db.Projects.AnyAsync(p => p.ProjectId == dto.ProjectId)) return BadRequest(new { message = "Project not found." });

        var a = new ActionItem
        {
            ProjectId = dto.ProjectId,
            Title = dto.Title.Trim(),
            Description = Clean(dto.Description),
            Status = dto.Status ?? ActionStatuses.Open,
            Priority = dto.Priority ?? "Normal",
            DueDate = dto.DueDate,
            Source = ActionSources.Manual
        };
        if (a.Status == ActionStatuses.Done) a.CompletedDate = Month.Today();
        db.ActionItems.Add(a);
        await db.SaveChangesAsync();
        audit.Log("ActionItem", a.ActionItemId, "Create", a.Title);
        await db.SaveChangesAsync();
        return await GetDto(a.ActionItemId);
    }

    [HttpPut("action-items/{id:int}")]
    public async Task<ActionResult<ActionItemDto>> Update(int id, ActionItemSaveDto dto)
    {
        Validate(dto);
        var a = await db.ActionItems.FindAsync(id);
        if (a is null) return NotFound();

        // Invoice-driven items stay attached to their project and month.
        if (a.Source != ActionSources.Invoice) a.ProjectId = dto.ProjectId;
        a.Title = dto.Title.Trim();
        a.Description = Clean(dto.Description);
        a.Priority = dto.Priority ?? a.Priority;
        a.DueDate = dto.DueDate;
        if (dto.Status is not null && dto.Status != a.Status) await SetStatus(a, dto.Status);

        audit.Log("ActionItem", id, "Update", a.Title);
        await db.SaveChangesAsync();
        return await GetDto(id);
    }

    [HttpPatch("action-items/{id:int}/status")]
    public async Task<ActionResult<ActionItemDto>> UpdateStatus(int id, ActionStatusDto dto)
    {
        if (!ActionStatuses.All.Contains(dto.Status)) return BadRequest(new { message = "Invalid status." });
        var a = await db.ActionItems.FindAsync(id);
        if (a is null) return NotFound();
        await SetStatus(a, dto.Status);
        audit.Log("ActionItem", id, "Status", dto.Status);
        await db.SaveChangesAsync();
        return await GetDto(id);
    }

    [HttpDelete("action-items/{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var a = await db.ActionItems.FindAsync(id);
        if (a is null) return NotFound();
        if (a.Source == ActionSources.Invoice)
            return Conflict(new { message = "Invoice action items follow the invoice status. Change the invoice to 'Not required' instead." });
        await db.ActionItemUpdates.Where(u => u.ActionItemId == id).ExecuteDeleteAsync();
        db.ActionItems.Remove(a);
        audit.Log("ActionItem", id, "Delete", a.Title);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Progress updates ----------
    [HttpGet("action-items/{id:int}/updates")]
    public async Task<List<ActionUpdateDto>> Updates(int id) =>
        (await db.ActionItemUpdates.AsNoTracking()
            .Where(u => u.ActionItemId == id)
            .OrderByDescending(u => u.UpdateDate).ThenByDescending(u => u.UpdateId)
            .ToListAsync())
        .Select(u => new ActionUpdateDto(u.UpdateId, u.ActionItemId, u.UpdateDate, u.UpdateText, u.CreatedAt))
        .ToList();

    /// <summary>Records a dated progress update against an action item. Returns the refreshed item.</summary>
    [HttpPost("action-items/{id:int}/updates")]
    public async Task<ActionResult<ActionItemDto>> AddUpdate(int id, ActionUpdateSaveDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.UpdateText)) return BadRequest(new { message = "Update text is required." });
        var a = await db.ActionItems.FindAsync(id);
        if (a is null) return NotFound();

        var text = dto.UpdateText.Trim();
        db.ActionItemUpdates.Add(new ActionItemUpdate
        {
            ActionItemId = id,
            UpdateDate = dto.UpdateDate ?? Month.Today(),
            UpdateText = text.Length > 2000 ? text[..2000] : text
        });
        a.UpdatedAt = DateTime.UtcNow; // marks the item as touched
        audit.Log("ActionItem", id, "Progress", text);
        await db.SaveChangesAsync();
        return await GetDto(id);
    }

    [HttpDelete("action-items/updates/{updateId:int}")]
    public async Task<IActionResult> DeleteUpdate(int updateId)
    {
        var u = await db.ActionItemUpdates.FindAsync(updateId);
        if (u is null) return NotFound();
        db.ActionItemUpdates.Remove(u);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Recurring action templates ----------
    [HttpGet("recurring-actions")]
    public async Task<List<RecurringActionDto>> ListRecurring([FromQuery] int? projectId) =>
        (await db.RecurringActions.AsNoTracking()
            .Where(r => projectId == null || r.ProjectId == projectId)
            .OrderBy(r => r.Title).ToListAsync())
        .Select(r => r.ToDto()).ToList();

    [HttpPost("recurring-actions")]
    public async Task<ActionResult<RecurringActionDto>> CreateRecurring(RecurringActionSaveDto dto)
    {
        var r = new RecurringAction { ProjectId = dto.ProjectId };
        if (!await db.Projects.AnyAsync(p => p.ProjectId == dto.ProjectId)) return BadRequest(new { message = "Project not found." });
        Apply(r, dto);
        db.RecurringActions.Add(r);
        await db.SaveChangesAsync();
        audit.Log("RecurringAction", r.RecurringActionId, "Create", $"{r.Title} ({r.Frequency})");
        await db.SaveChangesAsync();
        await tracker.EnsureMonthAsync(Month.Current());
        return r.ToDto();
    }

    [HttpPut("recurring-actions/{id:int}")]
    public async Task<ActionResult<RecurringActionDto>> UpdateRecurring(int id, RecurringActionSaveDto dto)
    {
        var r = await db.RecurringActions.FindAsync(id);
        if (r is null) return NotFound();
        Apply(r, dto);
        audit.Log("RecurringAction", id, "Update", $"{r.Title} ({r.Frequency}, active={r.IsActive})");
        await db.SaveChangesAsync();
        await tracker.EnsureMonthAsync(Month.Current());
        return r.ToDto();
    }

    /// <summary>Deletes the template if it never generated anything, otherwise just deactivates it.</summary>
    [HttpDelete("recurring-actions/{id:int}")]
    public async Task<IActionResult> DeleteRecurring(int id)
    {
        var r = await db.RecurringActions.FindAsync(id);
        if (r is null) return NotFound();
        if (await db.ActionItems.AnyAsync(a => a.RecurringActionId == id)) r.IsActive = false;
        else db.RecurringActions.Remove(r);
        audit.Log("RecurringAction", id, "Delete", r.Title);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- helpers ----------
    private async Task SetStatus(ActionItem a, string status)
    {
        a.Status = status;
        a.CompletedDate = status is ActionStatuses.Done or ActionStatuses.Cancelled ? Month.Today() : null;
        await tracker.ApplyActionStatusToInvoiceAsync(a);
    }

    private async Task<ActionItemDto> GetDto(int id)
    {
        var a = await db.ActionItemsWithProject().AsNoTracking().FirstAsync(x => x.ActionItemId == id);
        return (await db.ToDtosAsync([a]))[0];
    }

    private static void Validate(ActionItemSaveDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Title)) throw new ArgumentException("Action item text is required.");
        if (dto.Status is not null && !ActionStatuses.All.Contains(dto.Status)) throw new ArgumentException("Invalid status.");
        if (dto.Priority is not null && !Priorities.All.Contains(dto.Priority)) throw new ArgumentException("Invalid priority.");
    }

    private static void Apply(RecurringAction r, RecurringActionSaveDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Title)) throw new ArgumentException("Title is required.");
        if (!Frequencies.All.Contains(dto.Frequency)) throw new ArgumentException("Frequency must be Monthly or Quarterly.");
        if (dto.DueDay is < 1 or > 28) throw new ArgumentException("Due day must be between 1 and 28.");
        r.Title = dto.Title.Trim();
        r.Description = Clean(dto.Description);
        r.Frequency = dto.Frequency;
        r.DueDay = (byte)dto.DueDay;
        r.StartMonth = Month.Parse(dto.StartMonth);
        r.EndMonth = string.IsNullOrWhiteSpace(dto.EndMonth) ? null : Month.Parse(dto.EndMonth);
        r.IsActive = dto.IsActive;
        if (r.EndMonth < r.StartMonth) throw new ArgumentException("End month cannot be before start month.");
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
