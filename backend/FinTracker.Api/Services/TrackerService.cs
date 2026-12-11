using FinTracker.Api.Data;
using FinTracker.Api.Domain;
using FinTracker.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace FinTracker.Api.Services;

/// <summary>
/// Core business rules:
///  * every active Direct project gets one InvoiceTracking row per month (Central projects never do);
///  * an outstanding invoice (Pending / To be raised / On hold) gets an open action item once the user
///    confirms creating them for the month; it is closed automatically when the invoice is Raised or
///    Not required - and vice versa;
///  * recurring action templates create one action item per period.
/// </summary>
public class TrackerService(AppDbContext db, AuditService audit, ILogger<TrackerService> logger)
{
    private static readonly SemaphoreSlim EnsureLock = new(1, 1);

    /// <summary>Creates missing recurring action items for the given month. Invoice rows are NOT created here.</summary>
    public async Task EnsureMonthAsync(DateOnly month, CancellationToken ct = default)
    {
        // Don't generate rows far into the future (current month + next month only).
        if (month > Month.Current().AddMonths(1)) return;

        await EnsureLock.WaitAsync(ct);
        try
        {
            // ---- Recurring action items (invoice rows/actions are created only on the user's confirmation) ----
            var templates = await db.RecurringActions
                .Include(r => r.Project)
                .Where(r => r.IsActive
                            && r.Project.Status == ProjectStatuses.Active
                            && r.StartMonth <= month
                            && (r.EndMonth == null || r.EndMonth >= month))
                .ToListAsync(ct);

            var haveRecurring = (await db.ActionItems
                    .Where(a => a.RecurringActionId != null && a.PeriodMonth == month)
                    .Select(a => a.RecurringActionId!.Value)
                    .ToListAsync(ct))
                .ToHashSet();

            var added = 0;
            foreach (var r in templates)
            {
                if (r.Frequency == Frequencies.Quarterly && Month.MonthsBetween(r.StartMonth, month) % 3 != 0) continue;
                if (haveRecurring.Contains(r.RecurringActionId)) continue;

                db.ActionItems.Add(new ActionItem
                {
                    ProjectId = r.ProjectId,
                    Title = $"{r.Title} – {Month.Label(month)}",
                    Description = r.Description,
                    Source = ActionSources.Recurring,
                    RecurringActionId = r.RecurringActionId,
                    PeriodMonth = month,
                    DueDate = new DateOnly(month.Year, month.Month, Math.Clamp((int)r.DueDay, 1, 28))
                });
                added++;
            }
            if (added > 0) await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            // Another request generated the same rows at the same moment - safe to ignore.
            logger.LogWarning(ex, "EnsureMonth({Month}) hit a duplicate; ignoring.", Month.Key(month));
            db.ChangeTracker.Clear();
        }
        finally
        {
            EnsureLock.Release();
        }
    }

    private IQueryable<InvoiceTracking> InvoicesMissingAction(DateOnly month) =>
        db.InvoiceTracking.Where(i => i.PeriodMonth == month
            && InvoiceStatuses.Outstanding.Contains(i.Status)
            && i.Project.Status == ProjectStatuses.Active
            && i.Project.BillingType == BillingTypes.Direct
            && !db.ActionItems.Any(a => a.InvoiceTrackingId == i.InvoiceTrackingId));

    /// <summary>Active Direct projects that should have an invoice row for the month but don't.</summary>
    private async Task<List<Project>> ProjectsMissingInvoiceRowAsync(DateOnly month, CancellationToken ct)
    {
        var projects = await db.Projects
            .Where(p => p.Status == ProjectStatuses.Active && p.BillingType == BillingTypes.Direct
                        && !db.InvoiceTracking.Any(i => i.ProjectId == p.ProjectId && i.PeriodMonth == month))
            .ToListAsync(ct);
        return projects
            .Where(p => (p.StartDate.HasValue ? Month.Of(p.StartDate.Value) : Month.Of(p.CreatedAt)) <= month)
            .ToList();
    }

    /// <summary>How many invoice rows / action items of the month are still to be created.</summary>
    public async Task<int> CountMissingInvoiceActionsAsync(DateOnly month, CancellationToken ct = default)
    {
        var rows = await ProjectsMissingInvoiceRowAsync(month, ct);
        var actions = await InvoicesMissingAction(month).CountAsync(ct);
        return rows.Count + actions;
    }

    /// <summary>Creates the month's invoice rows and their action items where missing (on the user's say-so).</summary>
    public async Task<int> CreateMissingInvoiceActionsAsync(DateOnly month, CancellationToken ct = default)
    {
        await EnsureLock.WaitAsync(ct);
        try
        {
            var projects = await ProjectsMissingInvoiceRowAsync(month, ct);
            foreach (var p in projects)
                db.InvoiceTracking.Add(new InvoiceTracking { ProjectId = p.ProjectId, PeriodMonth = month, Status = InvoiceStatuses.Pending });
            if (projects.Count > 0) await db.SaveChangesAsync(ct);

            var rows = await InvoicesMissingAction(month).ToListAsync(ct);
            foreach (var inv in rows) await SyncInvoiceActionAsync(inv, ct);
            if (rows.Count > 0)
            {
                audit.Log("InvoiceTracking", 0, "CreateActions", $"{Month.Key(month)}: {rows.Count} invoice action item(s)");
                await db.SaveChangesAsync(ct);
            }
            return rows.Count;
        }
        finally
        {
            EnsureLock.Release();
        }
    }

    /// <summary>Keeps the invoice's linked action item in step with the invoice status. Caller saves.</summary>
    public async Task SyncInvoiceActionAsync(InvoiceTracking inv, CancellationToken ct = default)
    {
        var action = await db.ActionItems.FirstOrDefaultAsync(a => a.InvoiceTrackingId == inv.InvoiceTrackingId, ct);
        var label = Month.Label(inv.PeriodMonth);

        if (InvoiceStatuses.Outstanding.Contains(inv.Status))
        {
            var title = inv.Status switch
            {
                InvoiceStatuses.ToBeRaised => $"Invoice to be raised – {label}",
                InvoiceStatuses.OnHold => $"Invoice on hold – {label} (follow up)",
                _ => $"Raise invoice – {label}"
            };

            if (action is null)
            {
                db.ActionItems.Add(new ActionItem
                {
                    ProjectId = inv.ProjectId,
                    Title = title,
                    Description = inv.Remarks,
                    Source = ActionSources.Invoice,
                    InvoiceTrackingId = inv.InvoiceTrackingId,
                    PeriodMonth = inv.PeriodMonth,
                    DueDate = Month.End(inv.PeriodMonth),
                    Priority = inv.Status == InvoiceStatuses.OnHold ? "High" : "Normal"
                });
            }
            else
            {
                action.Title = title;
                action.Description = inv.Remarks;
                action.Priority = inv.Status == InvoiceStatuses.OnHold ? "High" : action.Priority;
                if (!ActionStatuses.Pending.Contains(action.Status))
                {
                    action.Status = ActionStatuses.Open;
                    action.CompletedDate = null;
                }
            }
        }
        else if (action is not null)
        {
            // Raised → Done, Not required → Cancelled
            action.Status = inv.Status == InvoiceStatuses.Raised ? ActionStatuses.Done : ActionStatuses.Cancelled;
            action.CompletedDate ??= inv.InvoiceDate ?? Month.Today();
            if (inv.Status == InvoiceStatuses.Raised)
                action.Title = $"Invoice raised – {label}";
        }
    }

    /// <summary>Updates one month's invoice row and syncs its action item.</summary>
    public async Task<InvoiceTracking> UpdateInvoiceAsync(int id, InvoiceUpdateDto dto, CancellationToken ct = default)
    {
        if (!InvoiceStatuses.All.Contains(dto.Status))
            throw new ArgumentException($"Invalid invoice status '{dto.Status}'.");

        var inv = await db.InvoiceTracking.FirstOrDefaultAsync(i => i.InvoiceTrackingId == id, ct)
                  ?? throw new KeyNotFoundException("Invoice row not found.");

        var oldStatus = inv.Status;
        inv.Status = dto.Status;
        inv.InvoiceNumber = Clean(dto.InvoiceNumber);
        inv.InvoiceAmount = dto.InvoiceAmount;
        inv.InvoiceDate = dto.InvoiceDate;
        inv.Remarks = Clean(dto.Remarks);

        // Convenience: marking Raised without a date stamps today.
        if (inv.Status == InvoiceStatuses.Raised && inv.InvoiceDate is null)
            inv.InvoiceDate = Month.Today();

        await SyncInvoiceActionAsync(inv, ct);
        audit.Log("InvoiceTracking", inv.InvoiceTrackingId, "Update",
            $"{Month.Key(inv.PeriodMonth)}: {oldStatus} → {inv.Status}" +
            (inv.InvoiceNumber is null ? "" : $", #{inv.InvoiceNumber}") +
            (inv.InvoiceAmount is null ? "" : $", {inv.InvoiceAmount:0.##}"));
        await db.SaveChangesAsync(ct);
        return inv;
    }

    /// <summary>When a user completes / cancels an invoice-driven action item, reflect it on the invoice.</summary>
    public async Task ApplyActionStatusToInvoiceAsync(ActionItem action, CancellationToken ct = default)
    {
        if (action.InvoiceTrackingId is null) return;
        var inv = await db.InvoiceTracking.FirstOrDefaultAsync(i => i.InvoiceTrackingId == action.InvoiceTrackingId, ct);
        if (inv is null) return;

        switch (action.Status)
        {
            case ActionStatuses.Done when inv.Status != InvoiceStatuses.Raised:
                inv.Status = InvoiceStatuses.Raised;
                inv.InvoiceDate ??= action.CompletedDate ?? Month.Today();
                action.Title = $"Invoice raised – {Month.Label(inv.PeriodMonth)}";
                break;
            case ActionStatuses.Cancelled when inv.Status != InvoiceStatuses.NotRequired:
                inv.Status = InvoiceStatuses.NotRequired;
                break;
            case ActionStatuses.Open or ActionStatuses.InProgress
                when !InvoiceStatuses.Outstanding.Contains(inv.Status):
                inv.Status = InvoiceStatuses.Pending;
                action.Title = $"Raise invoice – {Month.Label(inv.PeriodMonth)}";
                break;
        }
    }

    /// <summary>Project moved to central invoicing: outstanding invoice rows become "Not required".</summary>
    public async Task HandleSwitchToCentralAsync(Project p, CancellationToken ct = default)
    {
        var outstanding = await db.InvoiceTracking
            .Where(i => i.ProjectId == p.ProjectId && InvoiceStatuses.Outstanding.Contains(i.Status))
            .ToListAsync(ct);

        foreach (var inv in outstanding)
        {
            inv.Status = InvoiceStatuses.NotRequired;
            inv.Remarks = string.IsNullOrWhiteSpace(inv.Remarks) ? "Moved to central invoicing" : inv.Remarks + " | Moved to central invoicing";
            await SyncInvoiceActionAsync(inv, ct);
        }
    }

    /// <summary>Cancels every open item and outstanding invoice of a project (used when closing it).</summary>
    public async Task CancelOpenItemsAsync(Project p, string reason, CancellationToken ct = default)
    {
        var outstanding = await db.InvoiceTracking
            .Where(i => i.ProjectId == p.ProjectId && InvoiceStatuses.Outstanding.Contains(i.Status))
            .ToListAsync(ct);
        foreach (var inv in outstanding)
        {
            inv.Status = InvoiceStatuses.NotRequired;
            inv.Remarks = string.IsNullOrWhiteSpace(inv.Remarks) ? reason : inv.Remarks + " | " + reason;
            await SyncInvoiceActionAsync(inv, ct);
        }

        var open = await db.ActionItems
            .Where(a => a.ProjectId == p.ProjectId && ActionStatuses.Pending.Contains(a.Status) && a.InvoiceTrackingId == null)
            .ToListAsync(ct);
        foreach (var a in open)
        {
            a.Status = ActionStatuses.Cancelled;
            a.CompletedDate = Month.Today();
        }
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
