using FinTracker.Api.Data;
using FinTracker.Api.Domain;
using FinTracker.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinTracker.Api.Controllers;

[ApiController]
[Route("api/excel")]
public class ExcelController(AppDbContext db, TrackerService tracker, ExcelService excel) : ControllerBase
{
    private const string XlsxMime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>Tracker in the original 10-column format for the chosen month.</summary>
    [HttpGet("tracker")]
    public async Task<IActionResult> Tracker([FromQuery] string? month, [FromQuery] ProjectFilter filter)
    {
        var m = Month.Parse(month, Month.Current());
        await tracker.EnsureMonthAsync(m);
        var rows = await TrackerController.BuildRowsAsync(db, m, filter);

        var ids = rows.Select(r => r.ProjectId).ToList();
        var openEntities = await db.ActionItemsWithProject().AsNoTracking()
            .Where(a => ids.Contains(a.ProjectId) && ActionStatuses.Pending.Contains(a.Status))
            .OrderBy(a => a.DueDate)
            .ToListAsync();
        var open = await db.ToDtosAsync(openEntities);
        var byProject = open.GroupBy(a => a.ProjectId).ToDictionary(
            g => g.Key,
            g => g.Select(a =>
            {
                var text = a.DueDate is { } d ? $"{a.Title} (due {d:dd-MMM-yyyy})" : a.Title;
                if (a.LatestUpdate is not null)
                    text += $" - Update {a.LatestUpdateDate:dd-MMM-yyyy}: {a.LatestUpdate}";
                return text;
            }).ToList());

        var bytes = excel.ExportTracker(rows, byProject, m);
        return File(bytes, XlsxMime, $"Financials_Tracker_{m:yyyy-MM}.xlsx");
    }

    /// <summary>Action items with Action Item / Client Name / Engagement Manager (+ WBS, due date, status).</summary>
    [HttpGet("action-items")]
    public async Task<IActionResult> ActionItems([FromQuery] ActionFilter filter)
    {
        await tracker.EnsureMonthAsync(Month.Current());
        var today = Month.Today();
        var items = await db.AllActionDtosAsync(filter);
        var bytes = ExcelService.ExportActionItems(items);
        return File(bytes, XlsxMime, $"Action_Items_{today:yyyy-MM-dd}.xlsx");
    }

    [HttpGet("template")]
    public IActionResult Template() =>
        File(ExcelService.Template(), XlsxMime, "Financials_Tracker_Template.xlsx");

    [HttpPost("import")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> Import(IFormFile file)
    {
        if (file is null || file.Length == 0) return BadRequest(new { message = "Please choose an .xlsx file." });
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) &&
            !file.FileName.EndsWith(".xlsm", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Only .xlsx / .xlsm files are supported. Save .xls files as .xlsx first." });

        await using var stream = file.OpenReadStream();
        var result = await excel.ImportAsync(stream);
        await tracker.EnsureMonthAsync(Month.Current());
        return Ok(result);
    }
}
