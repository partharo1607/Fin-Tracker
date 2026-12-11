namespace FinTracker.Api.Domain;

public class Person
{
    public int PersonId { get; set; }
    public string FullName { get; set; } = "";
    public string? Email { get; set; }
    public string Role { get; set; } = PersonRoles.Manager;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}

public class Client
{
    public int ClientId { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}

public class ServiceArea
{
    public int ServiceAreaId { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public class Project
{
    public int ProjectId { get; set; }
    public string WbsL2 { get; set; } = "";
    public string? WbsDescription { get; set; }

    public int ClientId { get; set; }
    public Client Client { get; set; } = null!;

    public int PartnerId { get; set; }
    public Person Partner { get; set; } = null!;

    public int? DirectorId { get; set; }
    public Person? Director { get; set; }

    public int ManagerId { get; set; }
    public Person Manager { get; set; } = null!;

    public int? ServiceAreaId { get; set; }
    public ServiceArea? ServiceArea { get; set; }

    public string BillingType { get; set; } = BillingTypes.Direct;
    public string Status { get; set; } = ProjectStatuses.Active;
    public DateOnly? StartDate { get; set; }
    public DateOnly? ClosedDate { get; set; }
    public string? ClosureReason { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public List<InvoiceTracking> Invoices { get; set; } = new();
    public List<ActionItem> ActionItems { get; set; } = new();
    public List<RecurringAction> RecurringActions { get; set; } = new();
    public List<ProjectNote> Notes { get; set; } = new();
    public ProjectFinancial? Financial { get; set; }
}

/// <summary>NSR (Net Sales Revenue) and WIP (Work in Progress) per WBS-L2 engagement.</summary>
public class ProjectFinancial
{
    public string WbsCode { get; set; } = "";
    public Project Project { get; set; } = null!;
    public decimal Nsr { get; set; }
    public decimal Wip { get; set; }
}

public class InvoiceTracking
{
    public int InvoiceTrackingId { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public DateOnly PeriodMonth { get; set; }
    public string Status { get; set; } = InvoiceStatuses.Pending;
    public string? InvoiceNumber { get; set; }
    public decimal? InvoiceAmount { get; set; }
    public DateOnly? InvoiceDate { get; set; }
    public string? Remarks { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class RecurringAction
{
    public int RecurringActionId { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string Frequency { get; set; } = Frequencies.Monthly;
    public byte DueDay { get; set; } = 5;
    public DateOnly StartMonth { get; set; }
    public DateOnly? EndMonth { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}

public class ActionItem
{
    public int ActionItemId { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string Source { get; set; } = ActionSources.Manual;
    public string Status { get; set; } = ActionStatuses.Open;
    public string Priority { get; set; } = "Normal";
    public DateOnly? DueDate { get; set; }
    public DateOnly? PeriodMonth { get; set; }
    public int? InvoiceTrackingId { get; set; }
    public InvoiceTracking? InvoiceTracking { get; set; }
    public int? RecurringActionId { get; set; }
    public RecurringAction? RecurringAction { get; set; }
    public DateOnly? CompletedDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<ActionItemUpdate> Updates { get; set; } = new();
}

/// <summary>A dated progress update recorded against an action item.</summary>
public class ActionItemUpdate
{
    public int UpdateId { get; set; }
    public int ActionItemId { get; set; }
    public ActionItem ActionItem { get; set; } = null!;
    public DateOnly UpdateDate { get; set; }
    public string UpdateText { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

/// <summary>An action item that belongs to a person rather than a project (the "General" bucket).</summary>
public class GeneralActionItem
{
    public int GeneralActionItemId { get; set; }
    public int PersonId { get; set; }
    public Person Person { get; set; } = null!;
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string Status { get; set; } = ActionStatuses.Open;
    public string Priority { get; set; } = "Normal";
    public DateOnly? DueDate { get; set; }
    public DateOnly? CompletedDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<GeneralActionItemUpdate> Updates { get; set; } = new();
}

public class GeneralActionItemUpdate
{
    public int UpdateId { get; set; }
    public int GeneralActionItemId { get; set; }
    public GeneralActionItem GeneralActionItem { get; set; } = null!;
    public DateOnly UpdateDate { get; set; }
    public string UpdateText { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

/// <summary>A free-text update recorded against a WBS-L2. CreatedAt (UTC) is its date and time.</summary>
public class GeneralUpdate
{
    public int GeneralUpdateId { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public string UpdateText { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class ProjectNote
{
    public int NoteId { get; set; }
    public int ProjectId { get; set; }
    public Project Project { get; set; } = null!;
    public DateOnly NoteDate { get; set; }
    public string NoteText { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class AuditEntry
{
    public long AuditId { get; set; }
    public string EntityName { get; set; } = "";
    public int EntityId { get; set; }
    public string Action { get; set; } = "";
    public string? Details { get; set; }
    public string? ChangedBy { get; set; }
    public DateTime ChangedAt { get; set; }
}
