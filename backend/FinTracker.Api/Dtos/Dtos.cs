namespace FinTracker.Api.Dtos;

// ---------- Masters ----------
public record PersonDto(int PersonId, string FullName, string? Email, string Role, bool IsActive);
public record PersonSaveDto(string FullName, string? Email, string Role, bool IsActive = true);

public record NamedDto(int Id, string Name, bool IsActive);
public record NamedSaveDto(string Name, bool IsActive = true);

// ---------- Projects ----------
public record ProjectListItemDto(
    int ProjectId,
    string WbsL2,
    string? WbsDescription,
    int ClientId, string ClientName,
    int PartnerId, string PartnerName,
    int? DirectorId, string? DirectorName,
    int ManagerId, string ManagerName,
    int? ServiceAreaId, string? ServiceArea,
    string BillingType,
    string Status,
    DateOnly? StartDate,
    DateOnly? ClosedDate,
    int OpenActionItems,
    string? CurrentMonthInvoiceStatus,
    decimal? Nsr = null,
    decimal? Wip = null);

public record ProjectSaveDto(
    string WbsL2,
    string? WbsDescription,
    int ClientId,
    int PartnerId,
    int? DirectorId,
    int ManagerId,
    int? ServiceAreaId,
    string BillingType,
    DateOnly? StartDate);

public record CloseProjectDto(DateOnly? ClosedDate, string? Reason, bool CancelOpenItems);

public record ProjectDetailDto(
    ProjectListItemDto Project,
    string? ClosureReason,
    List<InvoiceDto> Invoices,
    List<ActionItemDto> ActionItems,
    List<RecurringActionDto> RecurringActions,
    List<NoteDto> Notes);

// ---------- Invoices / Monthly tracker ----------
public record InvoiceDto(
    int InvoiceTrackingId,
    int ProjectId,
    string PeriodMonth,          // yyyy-MM
    string Status,
    string? InvoiceNumber,
    decimal? InvoiceAmount,
    DateOnly? InvoiceDate,
    string? Remarks,
    DateTime UpdatedAt);

public record InvoiceUpdateDto(
    string Status,
    string? InvoiceNumber,
    decimal? InvoiceAmount,
    DateOnly? InvoiceDate,
    string? Remarks);

public record BulkInvoiceUpdateDto(List<int> InvoiceTrackingIds, string Status, DateOnly? InvoiceDate);

public record TrackerRowDto(
    int ProjectId,
    string WbsL2,
    string? WbsDescription,
    string ClientName,
    string PartnerName,
    string? DirectorName,
    string ManagerName,
    string? ServiceArea,
    string BillingType,
    InvoiceDto? Invoice,         // null for Central projects
    int OpenActionItems,
    string? LatestNote,
    DateOnly? LatestNoteDate);

// ---------- Action items ----------
public record ActionItemDto(
    int ActionItemId,
    int ProjectId,
    string WbsL2,
    string ClientName,
    int ManagerId,
    string ManagerName,
    string PartnerName,
    string BillingType,
    string Title,
    string? Description,
    string Source,
    string Status,
    string Priority,
    DateOnly? DueDate,
    string? PeriodMonth,
    DateOnly? CompletedDate,
    bool IsOverdue,
    DateTime UpdatedAt,
    string? LatestUpdate = null,
    DateOnly? LatestUpdateDate = null,
    int UpdateCount = 0,
    bool IsGeneral = false);

public record ActionUpdateDto(int UpdateId, int ActionItemId, DateOnly UpdateDate, string UpdateText, DateTime CreatedAt);
public record ActionUpdateSaveDto(DateOnly? UpdateDate, string UpdateText);

public record ActionItemSaveDto(
    int ProjectId,
    string Title,
    string? Description,
    string? Status,
    string? Priority,
    DateOnly? DueDate);

/// <summary>General (no-project) action item, allocated to a person.</summary>
public record GeneralActionSaveDto(
    int PersonId,
    string Title,
    string? Description,
    string? Status,
    string? Priority,
    DateOnly? DueDate);

public record ActionStatusDto(string Status);

public record RecurringActionDto(
    int RecurringActionId,
    int ProjectId,
    string Title,
    string? Description,
    string Frequency,
    int DueDay,
    string StartMonth,
    string? EndMonth,
    bool IsActive);

public record RecurringActionSaveDto(
    int ProjectId,
    string Title,
    string? Description,
    string Frequency,
    int DueDay,
    string StartMonth,           // yyyy-MM
    string? EndMonth,            // yyyy-MM
    bool IsActive = true);

// ---------- General updates (per WBS-L2) ----------
public record GeneralUpdateDto(int GeneralUpdateId, int ProjectId, string UpdateText, DateTime CreatedAt);
public record GeneralUpdateSaveDto(string UpdateText);

// ---------- Notes ----------
public record NoteDto(int NoteId, int ProjectId, DateOnly NoteDate, string NoteText, DateTime CreatedAt);
public record NoteSaveDto(DateOnly? NoteDate, string NoteText);

// ---------- Dashboard ----------
public record ManagerSummaryDto(
    int ManagerId,
    string ManagerName,
    string? Email,
    int ActiveProjects,
    int OutstandingInvoices,
    int OpenActionItems,
    int OverdueActionItems);

public record DashboardDto(
    string Month,
    int ActiveProjects,
    int DirectProjects,
    int CentralProjects,
    int InvoicesRaised,
    int InvoicesOutstanding,
    int InvoicesNotRequired,
    decimal RaisedAmount,
    int OpenActionItems,
    int OverdueActionItems,
    List<ManagerSummaryDto> Managers,
    List<ActionItemDto> OverdueItems,
    List<TrackerRowDto> OutstandingInvoices);

// ---------- Import ----------
public record ImportResultDto(
    int RowsRead,
    int ProjectsCreated,
    int ProjectsUpdated,
    int NotesAdded,
    int ActionItemsAdded,
    List<string> Errors);
