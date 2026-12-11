using FinTracker.Api.Data;
using FinTracker.Api.Domain;
using FinTracker.Api.Dtos;
using FinTracker.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinTracker.Api.Controllers;

/// <summary>The monthly tracker grid and invoice updates.</summary>
[ApiController]
[Route("api")]
public class TrackerController(AppDbContext db, TrackerService tracker) : ControllerBase
{
    /// <summary>One row per project for the month. Central projects have Invoice = null.</summary>
    [HttpGet("tracker")]
    public async Task<List<TrackerRowDto>> Get([FromQuery] string? month, [FromQuery] ProjectFilter filter)
    {
        var m = Month.Parse(month, Month.Current());
        await tracker.EnsureMonthAsync(m);
        return await BuildRowsAsync(db, m, filter);
    }

    [HttpPut("invoices/{id:int}")]
    public async Task<InvoiceDto> UpdateInvoice(int id, InvoiceUpdateDto dto) =>
        (await tracker.UpdateInvoiceAsync(id, dto)).ToDto();

    /// <summary>Set the same status on many rows at once (e.g. "mark selected as Raised").</summary>
    [HttpPost("invoices/bulk")]
    public async Task<IActionResult> BulkUpdate(BulkInvoiceUpdateDto dto)
    {
        if (dto.InvoiceTrackingIds is not { Count: > 0 }) return BadRequest(new { message = "Nothing selected." });
        var rows = await db.InvoiceTracking.AsNoTracking()
            .Where(i => dto.InvoiceTrackingIds.Contains(i.InvoiceTrackingId)).ToListAsync();

        foreach (var r in rows)
        {
            await tracker.UpdateInvoiceAsync(r.InvoiceTrackingId, new InvoiceUpdateDto(
                dto.Status, r.InvoiceNumber, r.InvoiceAmount,
                dto.InvoiceDate ?? r.InvoiceDate, r.Remarks));
        }
        return Ok(new { updated = rows.Count });
    }

    // Shared with Dashboard / Excel export
    internal static async Task<List<TrackerRowDto>> BuildRowsAsync(AppDbContext db, DateOnly month, ProjectFilter filter)
    {
        var q = db.ProjectsWithLookups().AsNoTracking().ApplyCommon(filter);
        q = string.Equals(filter.Status, "All", StringComparison.OrdinalIgnoreCase) ? q
          : string.Equals(filter.Status, ProjectStatuses.Closed, StringComparison.OrdinalIgnoreCase) ? q.Where(p => p.Status == ProjectStatuses.Closed)
          : q.RelevantForMonth(month);

        var projects = await q.OrderBy(p => p.Client.Name).ThenBy(p => p.WbsL2).ToListAsync();
        var ids = projects.Select(p => p.ProjectId).ToList();

        var invoices = await db.InvoiceTracking.AsNoTracking()
            .Where(i => ids.Contains(i.ProjectId) && i.PeriodMonth == month)
            .ToDictionaryAsync(i => i.ProjectId);

        var openCounts = await db.ActionItems
            .Where(a => ids.Contains(a.ProjectId) && ActionStatuses.Pending.Contains(a.Status))
            .GroupBy(a => a.ProjectId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        // latest note per project
        var latestNotes = (await db.ProjectNotes.AsNoTracking()
                .Where(n => ids.Contains(n.ProjectId))
                .OrderByDescending(n => n.NoteDate).ThenByDescending(n => n.NoteId)
                .Select(n => new { n.ProjectId, n.NoteDate, n.NoteText })
                .ToListAsync())
            .GroupBy(n => n.ProjectId)
            .ToDictionary(g => g.Key, g => g.First());

        return projects.Select(p =>
        {
            invoices.TryGetValue(p.ProjectId, out var inv);
            latestNotes.TryGetValue(p.ProjectId, out var note);
            return new TrackerRowDto(
                p.ProjectId, p.WbsL2, p.WbsDescription, p.Client.Name, p.Partner.FullName, p.Director?.FullName, p.Manager.FullName,
                p.ServiceArea?.Name, p.BillingType,
                p.BillingType == BillingTypes.Central ? null : inv?.ToDto(),
                openCounts.GetValueOrDefault(p.ProjectId),
                note?.NoteText, note?.NoteDate);
        }).ToList();
    }
}
