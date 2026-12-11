using FinTracker.Api.Domain;
using FinTracker.Api.Dtos;

namespace FinTracker.Api.Services;

/// <summary>Entity → DTO mapping. Callers must Include() the navigation properties used here.</summary>
public static class Mapper
{
    public static PersonDto ToDto(this Person p) => new(p.PersonId, p.FullName, p.Email, p.Role, p.IsActive);

    public static ProjectListItemDto ToListItem(
        this Project p,
        int openActionItems,
        string? currentInvoiceStatus,
        decimal? nsr = null,
        decimal? wip = null) => new(
        p.ProjectId, p.WbsL2, p.WbsDescription,
        p.ClientId, p.Client.Name,
        p.PartnerId, p.Partner.FullName,
        p.DirectorId, p.Director?.FullName,
        p.ManagerId, p.Manager.FullName,
        p.ServiceAreaId, p.ServiceArea?.Name,
        p.BillingType, p.Status, p.StartDate, p.ClosedDate,
        openActionItems, currentInvoiceStatus,
        nsr, wip);

    public static InvoiceDto ToDto(this InvoiceTracking i) => new(
        i.InvoiceTrackingId, i.ProjectId, Month.Key(i.PeriodMonth), i.Status,
        i.InvoiceNumber, i.InvoiceAmount, i.InvoiceDate, i.Remarks, i.UpdatedAt);

    public static ActionItemDto ToDto(this ActionItem a, DateOnly today) => new(
        a.ActionItemId, a.ProjectId, a.Project.WbsL2, a.Project.Client.Name,
        a.Project.ManagerId, a.Project.Manager.FullName, a.Project.Partner.FullName, a.Project.BillingType,
        a.Title, a.Description, a.Source, a.Status, a.Priority, a.DueDate,
        a.PeriodMonth.HasValue ? Month.Key(a.PeriodMonth.Value) : null,
        a.CompletedDate,
        IsOverdue: ActionStatuses.Pending.Contains(a.Status) && a.DueDate.HasValue && a.DueDate.Value < today,
        a.UpdatedAt);

    public static RecurringActionDto ToDto(this RecurringAction r) => new(
        r.RecurringActionId, r.ProjectId, r.Title, r.Description, r.Frequency, r.DueDay,
        Month.Key(r.StartMonth), r.EndMonth.HasValue ? Month.Key(r.EndMonth.Value) : null, r.IsActive);

    /// <summary>CreatedAt is stored in UTC; mark it so the browser shows the viewer's local time.</summary>
    public static GeneralUpdateDto ToDto(this GeneralUpdate u) => new(
        u.GeneralUpdateId, u.ProjectId, u.UpdateText, DateTime.SpecifyKind(u.CreatedAt, DateTimeKind.Utc));

    public static NoteDto ToDto(this ProjectNote n) => new(n.NoteId, n.ProjectId, n.NoteDate, n.NoteText, n.CreatedAt);
}
