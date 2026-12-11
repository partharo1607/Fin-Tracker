namespace FinTracker.Api.Domain;

// Values are stored as strings in SQL (see CHECK constraints in 02_schema.sql).

public static class PersonRoles
{
    public const string Partner = "Partner";
    public const string Director = "Director";
    public const string Manager = "Manager";
    public static readonly string[] All = { Partner, Director, Manager };
}

public static class BillingTypes
{
    public const string Direct = "Direct";   // we raise the invoice
    public const string Central = "Central"; // invoiced centrally - no invoice tracking
    public static readonly string[] All = { Direct, Central };
}

public static class ProjectStatuses
{
    public const string Active = "Active";
    public const string Closed = "Closed";
    public static readonly string[] All = { Active, Closed };
}

public static class InvoiceStatuses
{
    public const string Pending = "Pending";
    public const string ToBeRaised = "ToBeRaised";
    public const string OnHold = "OnHold";
    public const string Raised = "Raised";
    public const string NotRequired = "NotRequired";
    public static readonly string[] All = { Pending, ToBeRaised, OnHold, Raised, NotRequired };

    /// <summary>Statuses that mean "someone still has to do something" → an open action item.</summary>
    public static readonly string[] Outstanding = { Pending, ToBeRaised, OnHold };

    public static string Label(string status) => status switch
    {
        Pending => "Pending",
        ToBeRaised => "To be raised",
        OnHold => "On hold",
        Raised => "Raised",
        NotRequired => "Not required",
        _ => status
    };
}

public static class ActionSources
{
    public const string Manual = "Manual";
    public const string Invoice = "Invoice";
    public const string Recurring = "Recurring";
    public const string General = "General";   // not tied to a project (GeneralActionItems table)
}

public static class ActionStatuses
{
    public const string Open = "Open";
    public const string InProgress = "InProgress";
    public const string Done = "Done";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = { Open, InProgress, Done, Cancelled };
    public static readonly string[] Pending = { Open, InProgress };
}

public static class Priorities
{
    public static readonly string[] All = { "Low", "Normal", "High" };
}

public static class Frequencies
{
    public const string Monthly = "Monthly";
    public const string Quarterly = "Quarterly";
    public static readonly string[] All = { Monthly, Quarterly };
}
