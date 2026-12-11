using FinTracker.Api.Data;
using FinTracker.Api.Domain;
using FinTracker.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace FinTracker.Api.Services;

/// <summary>Common filters, bound from the query string ([FromQuery] ProjectFilter f).</summary>
public class ProjectFilter
{
    public int? PartnerId { get; set; }
    public int? DirectorId { get; set; }
    public int? ManagerId { get; set; }
    public int? ClientId { get; set; }
    public int? ServiceAreaId { get; set; }
    public string? BillingType { get; set; }
    /// <summary>Active (default) | Closed | All</summary>
    public string? Status { get; set; }
    public string? Search { get; set; }
}

public static class Queries
{
    public static IQueryable<Project> ProjectsWithLookups(this AppDbContext db) =>
        db.Projects
          .Include(p => p.Client)
          .Include(p => p.Partner)
          .Include(p => p.Director)
          .Include(p => p.Manager)
          .Include(p => p.ServiceArea);

    public static IQueryable<ActionItem> ActionItemsWithProject(this AppDbContext db) =>
        db.ActionItems
          .Include(a => a.Project).ThenInclude(p => p.Client)
          .Include(a => a.Project).ThenInclude(p => p.Manager)
          .Include(a => a.Project).ThenInclude(p => p.Partner);

    /// <summary>Filters on everything except Status (callers decide how status applies).</summary>
    public static IQueryable<Project> ApplyCommon(this IQueryable<Project> q, ProjectFilter f)
    {
        if (f.PartnerId is { } partner) q = q.Where(p => p.PartnerId == partner);
        if (f.DirectorId is { } director) q = q.Where(p => p.DirectorId == director);
        if (f.ManagerId is { } manager) q = q.Where(p => p.ManagerId == manager);
        if (f.ClientId is { } client) q = q.Where(p => p.ClientId == client);
        if (f.ServiceAreaId is { } sa) q = q.Where(p => p.ServiceAreaId == sa);
        if (!string.IsNullOrWhiteSpace(f.BillingType)) q = q.Where(p => p.BillingType == f.BillingType);
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            q = q.Where(p => p.WbsL2.Contains(s)
                             || (p.WbsDescription != null && p.WbsDescription.Contains(s))
                             || p.Client.Name.Contains(s)
                             || p.Manager.FullName.Contains(s));
        }
        return q;
    }

    public static IQueryable<Project> ApplyFilter(this IQueryable<Project> q, ProjectFilter f)
    {
        q = q.ApplyCommon(f);
        var status = string.IsNullOrWhiteSpace(f.Status) ? ProjectStatuses.Active : f.Status;
        if (!status.Equals("All", StringComparison.OrdinalIgnoreCase))
            q = q.Where(p => p.Status == status);
        return q;
    }

    /// <summary>Projects relevant to a month: active ones, plus those closed during or after it.</summary>
    public static IQueryable<Project> RelevantForMonth(this IQueryable<Project> q, DateOnly month) =>
        q.Where(p => p.Status == ProjectStatuses.Active || (p.ClosedDate != null && p.ClosedDate >= month));

    /// <summary>Maps action items to DTOs, adding each item's latest progress update and update count.</summary>
    public static async Task<List<ActionItemDto>> ToDtosAsync(this AppDbContext db, List<ActionItem> items, CancellationToken ct = default)
    {
        var today = Month.Today();
        if (items.Count == 0) return new List<ActionItemDto>();

        var ids = items.Select(a => a.ActionItemId).ToList();
        var updates = await db.ActionItemUpdates.AsNoTracking()
            .Where(u => ids.Contains(u.ActionItemId))
            .Select(u => new { u.ActionItemId, u.UpdateId, u.UpdateDate, u.UpdateText })
            .ToListAsync(ct);

        var byItem = updates
            .GroupBy(u => u.ActionItemId)
            .ToDictionary(g => g.Key, g => new
            {
                Latest = g.OrderByDescending(u => u.UpdateDate).ThenByDescending(u => u.UpdateId).First(),
                Count = g.Count()
            });

        return items.Select(a =>
        {
            var dto = a.ToDto(today);
            return byItem.TryGetValue(a.ActionItemId, out var u)
                ? dto with { LatestUpdate = u.Latest.UpdateText, LatestUpdateDate = u.Latest.UpdateDate, UpdateCount = u.Count }
                : dto;
        }).ToList();
    }

    // ---------- General (no-project) action items ----------

    public static IQueryable<GeneralActionItem> GeneralItemsWithPerson(this AppDbContext db) =>
        db.GeneralActionItems.Include(g => g.Person);

    public static ActionItemDto ToDto(this GeneralActionItem g, DateOnly today) => new(
        g.GeneralActionItemId, 0, "General", "General",
        g.PersonId, g.Person.FullName, "", "",
        g.Title, g.Description, ActionSources.General, g.Status, g.Priority, g.DueDate,
        null, g.CompletedDate,
        IsOverdue: ActionStatuses.Pending.Contains(g.Status) && g.DueDate.HasValue && g.DueDate.Value < today,
        g.UpdatedAt,
        IsGeneral: true);

    /// <summary>General items matching the action-item filter, as DTOs with their latest progress update.</summary>
    public static async Task<List<ActionItemDto>> GeneralDtosAsync(
        this AppDbContext db, Controllers.ActionFilter f, CancellationToken ct = default)
    {
        // General items have no project, client or partner, so those filters exclude them.
        if (f.ProjectId is not null || f.PartnerFilter() is not null || f.ClientFilter() is not null) return new();
        if (f.SourceFilter() is { } sources && !sources.Contains(ActionSources.General)) return new();

        var q = db.GeneralItemsWithPerson().AsNoTracking();
        if (f.StatusFilter() is { } statuses) q = q.Where(g => statuses.Contains(g.Status));

        var today = Month.Today();
        if (f.Overdue == true)
            q = q.Where(g => ActionStatuses.Pending.Contains(g.Status) && g.DueDate != null && g.DueDate < today);
        if (f.ManagerFilter() is { } people) q = q.Where(g => people.Contains(g.PersonId));
        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            q = q.Where(g => g.Title.Contains(s) || g.Person.FullName.Contains(s));
        }

        var items = await q.ToListAsync(ct);
        if (items.Count == 0) return new();

        var ids = items.Select(g => g.GeneralActionItemId).ToList();
        var updates = await db.GeneralActionItemUpdates.AsNoTracking()
            .Where(u => ids.Contains(u.GeneralActionItemId))
            .Select(u => new { u.GeneralActionItemId, u.UpdateId, u.UpdateDate, u.UpdateText })
            .ToListAsync(ct);
        var byItem = updates.GroupBy(u => u.GeneralActionItemId).ToDictionary(g => g.Key, g => new
        {
            Latest = g.OrderByDescending(u => u.UpdateDate).ThenByDescending(u => u.UpdateId).First(),
            Count = g.Count()
        });

        return items.Select(g =>
        {
            var dto = g.ToDto(today);
            return byItem.TryGetValue(g.GeneralActionItemId, out var u)
                ? dto with { LatestUpdate = u.Latest.UpdateText, LatestUpdateDate = u.Latest.UpdateDate, UpdateCount = u.Count }
                : dto;
        }).ToList();
    }

    /// <summary>Project action items plus General ones, in the usual manager / client / due-date order.</summary>
    public static async Task<List<ActionItemDto>> AllActionDtosAsync(
        this AppDbContext db, Controllers.ActionFilter f, CancellationToken ct = default)
    {
        var projectItems = await db.ToDtosAsync(await Controllers.ActionItemsController.Query(db, f).ToListAsync(ct), ct);
        var general = await db.GeneralDtosAsync(f, ct);
        if (general.Count == 0) return projectItems;

        return projectItems.Concat(general)
            .OrderBy(a => a.ManagerName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(a => a.ClientName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(a => a.DueDate == null)
            .ThenBy(a => a.DueDate)
            .ToList();
    }
}
