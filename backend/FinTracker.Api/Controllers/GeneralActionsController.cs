using FinTracker.Api.Data;
using FinTracker.Api.Domain;
using FinTracker.Api.Dtos;
using FinTracker.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinTracker.Api.Controllers;

/// <summary>
/// "General" action items: tasks that are not tied to a project, allocated to a person.
/// Listing, filtering and Excel export are shared with project items (see Queries.AllActionDtosAsync).
/// </summary>
[ApiController]
[Route("api/general-actions")]
public class GeneralActionsController(AppDbContext db, AuditService audit) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ActionItemDto>> Create(GeneralActionSaveDto dto)
    {
        await Validate(dto);

        var g = new GeneralActionItem
        {
            PersonId = dto.PersonId,
            Title = dto.Title.Trim(),
            Description = Clean(dto.Description),
            Status = dto.Status ?? ActionStatuses.Open,
            Priority = dto.Priority ?? "Normal",
            DueDate = dto.DueDate
        };
        if (g.Status == ActionStatuses.Done) g.CompletedDate = Month.Today();
        db.GeneralActionItems.Add(g);
        await db.SaveChangesAsync();
        audit.Log("GeneralActionItem", g.GeneralActionItemId, "Create", g.Title);
        await db.SaveChangesAsync();
        return await GetDto(g.GeneralActionItemId);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ActionItemDto>> Update(int id, GeneralActionSaveDto dto)
    {
        await Validate(dto);
        var g = await db.GeneralActionItems.FindAsync(id);
        if (g is null) return NotFound();

        g.PersonId = dto.PersonId;
        g.Title = dto.Title.Trim();
        g.Description = Clean(dto.Description);
        g.Priority = dto.Priority ?? g.Priority;
        g.DueDate = dto.DueDate;
        if (dto.Status is not null && dto.Status != g.Status) SetStatus(g, dto.Status);

        audit.Log("GeneralActionItem", id, "Update", g.Title);
        await db.SaveChangesAsync();
        return await GetDto(id);
    }

    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<ActionItemDto>> UpdateStatus(int id, ActionStatusDto dto)
    {
        if (!ActionStatuses.All.Contains(dto.Status)) return BadRequest(new { message = "Invalid status." });
        var g = await db.GeneralActionItems.FindAsync(id);
        if (g is null) return NotFound();
        SetStatus(g, dto.Status);
        audit.Log("GeneralActionItem", id, "Status", dto.Status);
        await db.SaveChangesAsync();
        return await GetDto(id);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var g = await db.GeneralActionItems.FindAsync(id);
        if (g is null) return NotFound();
        await db.GeneralActionItemUpdates.Where(u => u.GeneralActionItemId == id).ExecuteDeleteAsync();
        db.GeneralActionItems.Remove(g);
        audit.Log("GeneralActionItem", id, "Delete", g.Title);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Progress updates ----------
    [HttpGet("{id:int}/updates")]
    public async Task<List<ActionUpdateDto>> Updates(int id) =>
        (await db.GeneralActionItemUpdates.AsNoTracking()
            .Where(u => u.GeneralActionItemId == id)
            .OrderByDescending(u => u.UpdateDate).ThenByDescending(u => u.UpdateId)
            .ToListAsync())
        .Select(u => new ActionUpdateDto(u.UpdateId, u.GeneralActionItemId, u.UpdateDate, u.UpdateText, u.CreatedAt))
        .ToList();

    [HttpPost("{id:int}/updates")]
    public async Task<ActionResult<ActionItemDto>> AddUpdate(int id, ActionUpdateSaveDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.UpdateText)) return BadRequest(new { message = "Update text is required." });
        var g = await db.GeneralActionItems.FindAsync(id);
        if (g is null) return NotFound();

        var text = dto.UpdateText.Trim();
        db.GeneralActionItemUpdates.Add(new GeneralActionItemUpdate
        {
            GeneralActionItemId = id,
            UpdateDate = dto.UpdateDate ?? Month.Today(),
            UpdateText = text.Length > 2000 ? text[..2000] : text
        });
        g.UpdatedAt = DateTime.UtcNow;
        audit.Log("GeneralActionItem", id, "Progress", text);
        await db.SaveChangesAsync();
        return await GetDto(id);
    }

    [HttpDelete("updates/{updateId:int}")]
    public async Task<IActionResult> DeleteUpdate(int updateId)
    {
        var u = await db.GeneralActionItemUpdates.FindAsync(updateId);
        if (u is null) return NotFound();
        db.GeneralActionItemUpdates.Remove(u);
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- helpers ----------
    private static void SetStatus(GeneralActionItem g, string status)
    {
        g.Status = status;
        g.CompletedDate = status is ActionStatuses.Done or ActionStatuses.Cancelled ? Month.Today() : null;
    }

    private async Task<ActionItemDto> GetDto(int id)
    {
        var g = await db.GeneralItemsWithPerson().AsNoTracking().FirstAsync(x => x.GeneralActionItemId == id);
        var updates = await db.GeneralActionItemUpdates.AsNoTracking()
            .Where(u => u.GeneralActionItemId == id)
            .OrderByDescending(u => u.UpdateDate).ThenByDescending(u => u.UpdateId)
            .ToListAsync();
        var dto = g.ToDto(Month.Today());
        return updates.Count == 0 ? dto
            : dto with { LatestUpdate = updates[0].UpdateText, LatestUpdateDate = updates[0].UpdateDate, UpdateCount = updates.Count };
    }

    private async Task Validate(GeneralActionSaveDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Title)) throw new ArgumentException("Action item text is required.");
        if (dto.Status is not null && !ActionStatuses.All.Contains(dto.Status)) throw new ArgumentException("Invalid status.");
        if (dto.Priority is not null && !Priorities.All.Contains(dto.Priority)) throw new ArgumentException("Invalid priority.");
        if (!await db.People.AnyAsync(p => p.PersonId == dto.PersonId)) throw new ArgumentException("Please choose who this is allocated to.");
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
