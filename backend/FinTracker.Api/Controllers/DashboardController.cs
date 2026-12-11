using FinTracker.Api.Data;
using FinTracker.Api.Domain;
using FinTracker.Api.Dtos;
using FinTracker.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FinTracker.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public class DashboardController(AppDbContext db, TrackerService tracker) : ControllerBase
{
    [HttpGet]
    public async Task<DashboardDto> Get([FromQuery] string? month, [FromQuery] int? partnerId)
    {
        var m = Month.Parse(month, Month.Current());
        await tracker.EnsureMonthAsync(m);
        var today = Month.Today();

        var rows = await TrackerController.BuildRowsAsync(db, m, new ProjectFilter { PartnerId = partnerId });
        var direct = rows.Where(r => r.BillingType == BillingTypes.Direct).ToList();
        var invoices = direct.Where(r => r.Invoice is not null).Select(r => r.Invoice!).ToList();

        var openDtos = await db.AllActionDtosAsync(new ActionFilter { PartnerId = partnerId });

        var activeProjects = await db.Projects
            .Where(p => p.Status == ProjectStatuses.Active && (partnerId == null || p.PartnerId == partnerId))
            .Include(p => p.Manager)
            .AsNoTracking()
            .ToListAsync();

        var outstandingRows = direct
            .Where(r => r.Invoice is not null && InvoiceStatuses.Outstanding.Contains(r.Invoice.Status))
            .ToList();

        var managers = activeProjects
            .GroupBy(p => p.ManagerId)
            .Select(g =>
            {
                var mgr = g.First().Manager;
                var mgrItems = openDtos.Where(a => a.ManagerId == mgr.PersonId).ToList();
                return new ManagerSummaryDto(
                    mgr.PersonId, mgr.FullName, mgr.Email,
                    g.Count(),
                    outstandingRows.Count(r => g.Any(p => p.ProjectId == r.ProjectId)),
                    mgrItems.Count,
                    mgrItems.Count(a => a.IsOverdue));
            })
            .ToList();

        // People who only hold General items (no projects of their own) still show up.
        var known = managers.Select(m => m.ManagerId).ToHashSet();
        var generalOnly = openDtos.Where(a => a.IsGeneral && !known.Contains(a.ManagerId)).GroupBy(a => a.ManagerId).ToList();
        if (generalOnly.Count > 0)
        {
            var ids = generalOnly.Select(g => g.Key).ToList();
            var emails = await db.People.AsNoTracking().Where(p => ids.Contains(p.PersonId)).ToDictionaryAsync(p => p.PersonId, p => p.Email);
            managers.AddRange(generalOnly.Select(g => new ManagerSummaryDto(
                g.Key, g.First().ManagerName, emails.GetValueOrDefault(g.Key), 0, 0, g.Count(), g.Count(a => a.IsOverdue))));
        }
        managers = managers
            .OrderByDescending(x => x.OverdueActionItems)
            .ThenByDescending(x => x.OpenActionItems)
            .ThenBy(x => x.ManagerName)
            .ToList();

        return new DashboardDto(
            Month.Key(m),
            ActiveProjects: activeProjects.Count,
            DirectProjects: activeProjects.Count(p => p.BillingType == BillingTypes.Direct),
            CentralProjects: activeProjects.Count(p => p.BillingType == BillingTypes.Central),
            InvoicesRaised: invoices.Count(i => i.Status == InvoiceStatuses.Raised),
            InvoicesOutstanding: invoices.Count(i => InvoiceStatuses.Outstanding.Contains(i.Status)),
            InvoicesNotRequired: invoices.Count(i => i.Status == InvoiceStatuses.NotRequired),
            RaisedAmount: invoices.Where(i => i.Status == InvoiceStatuses.Raised).Sum(i => i.InvoiceAmount ?? 0),
            OpenActionItems: openDtos.Count,
            OverdueActionItems: openDtos.Count(a => a.IsOverdue),
            Managers: managers,
            OverdueItems: openDtos.Where(a => a.IsOverdue).OrderBy(a => a.DueDate).Take(15).ToList(),
            OutstandingInvoices: outstandingRows);
    }
}
