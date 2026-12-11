using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using FinTracker.Api.Data;
using FinTracker.Api.Domain;
using FinTracker.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace FinTracker.Api.Services;

/// <summary>Excel import (your existing tracker format) and exports.</summary>
public class ExcelService(AppDbContext db, AuditService audit)
{
    /// <summary>Column order of the original tracker - used by the export and the template.</summary>
    public static readonly string[] TrackerColumns =
    {
        "Sno",
        "WBS-L2",
        "Comments",
        "Client Name",
        "Engagement Participating Partner Name",
        "Engagement Participating Director Name",
        "Engagement Participating Manager Name",
        "WBS-L2-Description",
        "Service Area",
        "Action Items"
    };

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // =====================================================================
    // EXPORT 1: the tracker, in the same format as the original Excel
    // =====================================================================
    public byte[] ExportTracker(List<TrackerRowDto> rows, Dictionary<int, List<string>> openActionsByProject, DateOnly month)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add($"Tracker {month.ToString("MMM-yyyy", Inv)}");
        WriteHeader(ws, TrackerColumns);

        var r = 2;
        var sno = 1;
        foreach (var row in rows)
        {
            ws.Cell(r, 1).Value = sno++;
            ws.Cell(r, 2).Value = row.WbsL2;
            ws.Cell(r, 3).Value = BuildComment(row, month);
            ws.Cell(r, 4).Value = row.ClientName;
            ws.Cell(r, 5).Value = row.PartnerName;
            ws.Cell(r, 6).Value = row.DirectorName ?? "";
            ws.Cell(r, 7).Value = row.ManagerName;
            ws.Cell(r, 8).Value = row.WbsDescription ?? "";
            ws.Cell(r, 9).Value = row.ServiceArea ?? "";
            ws.Cell(r, 10).Value = openActionsByProject.TryGetValue(row.ProjectId, out var acts)
                ? string.Join("\n", acts.Select(a => "• " + a))
                : "";
            r++;
        }

        FinishSheet(ws, r - 1, TrackerColumns.Length, wrapColumns: new[] { 3, 10 }, maxWidth: 60);
        return Save(wb);
    }

    private static string BuildComment(TrackerRowDto row, DateOnly month)
    {
        var sb = new StringBuilder();
        var label = month.ToString("MMM-yyyy", Inv);

        if (row.BillingType == BillingTypes.Central)
        {
            sb.Append("Invoicing handled centrally.");
        }
        else if (row.Invoice is { } inv)
        {
            var date = inv.InvoiceDate ?? DateOnly.FromDateTime(inv.UpdatedAt);
            sb.Append(date.ToString("dd-MMM-yyyy", Inv)).Append(": ")
              .Append(label).Append(" invoice ").Append(InvoiceStatuses.Label(inv.Status).ToLowerInvariant());
            var extra = new List<string>();
            if (!string.IsNullOrWhiteSpace(inv.InvoiceNumber)) extra.Add("Inv# " + inv.InvoiceNumber);
            if (inv.InvoiceAmount is { } amt) extra.Add("Amt " + amt.ToString("N2", CultureInfo.GetCultureInfo("en-IN")));
            if (extra.Count > 0) sb.Append(" (").Append(string.Join(", ", extra)).Append(')');
            sb.Append('.');
            if (!string.IsNullOrWhiteSpace(inv.Remarks)) sb.Append(' ').Append(inv.Remarks);
        }
        else
        {
            sb.Append(label).Append(": no invoice entry.");
        }

        if (!string.IsNullOrWhiteSpace(row.LatestNote))
            sb.Append('\n').Append(row.LatestNoteDate?.ToString("dd-MMM-yyyy", Inv)).Append(": ").Append(row.LatestNote);

        return sb.ToString();
    }

    // =====================================================================
    // EXPORT 2: pending action items - Action Item / Client Name / Engagement Manager
    // =====================================================================
    public static byte[] ExportActionItems(List<ActionItemDto> items)
    {
        string[] cols = { "Action Item", "Client Name", "Engagement Manager", "Latest Update", "Update Date", "WBS-L2", "Due Date", "Status", "Type" };
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Action Items");
        WriteHeader(ws, cols);

        var r = 2;
        foreach (var a in items)
        {
            ws.Cell(r, 1).Value = a.Title;
            ws.Cell(r, 2).Value = a.ClientName;
            ws.Cell(r, 3).Value = a.ManagerName;
            ws.Cell(r, 4).Value = a.LatestUpdate ?? "";
            if (a.LatestUpdateDate is { } upd)
            {
                ws.Cell(r, 5).Value = upd.ToDateTime(TimeOnly.MinValue);
                ws.Cell(r, 5).Style.DateFormat.Format = "dd-mmm-yyyy";
            }
            ws.Cell(r, 6).Value = a.WbsL2;
            if (a.DueDate is { } due)
            {
                ws.Cell(r, 7).Value = due.ToDateTime(TimeOnly.MinValue);
                ws.Cell(r, 7).Style.DateFormat.Format = "dd-mmm-yyyy";
            }
            ws.Cell(r, 8).Value = (a.IsOverdue ? "Overdue - " : "") + (a.Status == ActionStatuses.InProgress ? "In progress" : a.Status);
            ws.Cell(r, 9).Value = a.Source;
            if (a.IsOverdue) ws.Range(r, 1, r, cols.Length).Style.Font.FontColor = XLColor.FromHtml("#B42318");
            r++;
        }

        FinishSheet(ws, r - 1, cols.Length, wrapColumns: new[] { 1, 4 }, maxWidth: 60);
        return Save(wb);
    }

    // =====================================================================
    // TEMPLATE: blank sheet with the original headers
    // =====================================================================
    public static byte[] Template()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Tracker");
        WriteHeader(ws, TrackerColumns);
        FinishSheet(ws, 1, TrackerColumns.Length, Array.Empty<int>(), 40);

        var help = wb.Worksheets.Add("How to fill");
        help.Cell(1, 1).Value = "One row per WBS-L2. Existing WBS-L2 values are updated, new ones are created.";
        help.Cell(2, 1).Value = "Comments → saved as a dated note on the project (today's date).";
        help.Cell(3, 1).Value = "Action Items → one open action item per line in the cell.";
        help.Cell(4, 1).Value = "Optional extra column 'Billing Type' = Direct or Central. If absent, rows whose comments mention 'central' are set to Central.";
        help.Column(1).Width = 120;
        return Save(wb);
    }

    // =====================================================================
    // IMPORT: your existing Excel → database (upsert by WBS-L2)
    // =====================================================================
    public async Task<ImportResultDto> ImportAsync(Stream stream, CancellationToken ct = default)
    {
        var errors = new List<string>();
        int rowsRead = 0, created = 0, updated = 0, notes = 0, actions = 0;

        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheets.First();

        // ---- locate header row (first row that has a WBS-L2 column) ----
        var headerRow = ws.RowsUsed().Take(20).FirstOrDefault(r =>
            r.CellsUsed().Any(c => Norm(c.GetString()) == "wbsl2"));
        if (headerRow is null)
            return new ImportResultDto(0, 0, 0, 0, 0, new() { "Could not find a header row containing 'WBS-L2' in the first sheet." });

        var map = new Dictionary<string, int>();
        foreach (var c in headerRow.CellsUsed())
        {
            var key = Norm(c.GetString());
            if (!map.ContainsKey(key)) map[key] = c.Address.ColumnNumber;
        }

        int? Col(params string[] keys) => keys.Select(Norm).Where(map.ContainsKey).Select(k => (int?)map[k]).FirstOrDefault();

        var cWbs = Col("WBS-L2")!.Value;
        var cComments = Col("Comments", "Comment");
        var cClient = Col("Client Name", "Client");
        var cPartner = Col("Engagement Participating Partner Name", "Partner Name", "Partner");
        var cDirector = Col("Engagement Participating Director Name", "Director Name", "Director");
        var cManager = Col("Engagement Participating Manager Name", "Manager Name", "Manager", "Engagement Manager");
        var cDesc = Col("WBS-L2-Description", "WBS-L2 Description", "Description");
        var cService = Col("Service Area");
        var cActions = Col("Action Items", "Action Item");
        var cBilling = Col("Billing Type", "Billing");

        var missing = new List<string>();
        if (cClient is null) missing.Add("Client Name");
        if (cPartner is null) missing.Add("Engagement Participating Partner Name");
        if (cManager is null) missing.Add("Engagement Participating Manager Name");
        if (missing.Count > 0)
            return new ImportResultDto(0, 0, 0, 0, 0, new() { "Missing required column(s): " + string.Join(", ", missing) });

        // ---- caches ----
        var clients = await db.Clients.ToDictionaryAsync(c => c.Name.ToLowerInvariant(), ct);
        var people = (await db.People.ToListAsync(ct))
            .GroupBy(p => (p.FullName.ToLowerInvariant(), p.Role))
            .ToDictionary(g => g.Key, g => g.First());
        var areas = await db.ServiceAreas.ToDictionaryAsync(s => s.Name.ToLowerInvariant(), ct);
        var projects = await db.Projects.Include(p => p.Manager).ToDictionaryAsync(p => p.WbsL2.ToLowerInvariant(), ct);
        var existingNotes = (await db.ProjectNotes.Select(n => new { n.ProjectId, n.NoteText }).ToListAsync(ct))
            .Select(n => (n.ProjectId, n.NoteText.Trim())).ToHashSet();
        var existingActions = (await db.ActionItems.Select(a => new { a.ProjectId, a.Title }).ToListAsync(ct))
            .Select(a => (a.ProjectId, a.Title.Trim().ToLowerInvariant())).ToHashSet();

        var today = Month.Today();
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? headerRow.RowNumber();

        for (var r = headerRow.RowNumber() + 1; r <= lastRow; r++)
        {
            string Get(int? col) => col is null ? "" : ws.Cell(r, col.Value).GetFormattedString().Trim();

            var wbs = Get(cWbs);
            if (wbs.Length == 0) continue; // blank row
            rowsRead++;

            try
            {
                var clientName = Get(cClient);
                var partnerName = Get(cPartner);
                var managerName = Get(cManager);
                if (clientName.Length == 0 || partnerName.Length == 0 || managerName.Length == 0)
                {
                    errors.Add($"Row {r} ({wbs}): Client, Partner and Manager are required - row skipped.");
                    continue;
                }

                var client = GetOrAddClient(clientName);
                var partner = GetOrAddPerson(partnerName, PersonRoles.Partner);
                var manager = GetOrAddPerson(managerName, PersonRoles.Manager);
                var directorName = Get(cDirector);
                var director = directorName.Length > 0 ? GetOrAddPerson(directorName, PersonRoles.Director) : null;
                var areaName = Get(cService);
                var area = areaName.Length > 0 ? GetOrAddArea(areaName) : null;

                var comments = Get(cComments);
                var actionText = Get(cActions);
                var billing = ParseBilling(Get(cBilling), comments, actionText);

                if (!projects.TryGetValue(wbs.ToLowerInvariant(), out var p))
                {
                    p = new Project
                    {
                        WbsL2 = wbs,
                        Status = ProjectStatuses.Active,
                        BillingType = billing ?? BillingTypes.Direct,
                        UpdatedBy = audit.CurrentUser + " (import)"
                    };
                    db.Projects.Add(p);
                    projects[wbs.ToLowerInvariant()] = p;
                    created++;
                }
                else
                {
                    if (p.ManagerId != 0 && p.Manager is not null && p.Manager.FullName != manager.FullName)
                        db.ProjectNotes.Add(new ProjectNote
                        {
                            Project = p, NoteDate = today,
                            NoteText = $"Engagement Manager changed from {p.Manager.FullName} to {manager.FullName} (Excel import)."
                        });
                    if (billing is not null) p.BillingType = billing;
                    p.UpdatedBy = audit.CurrentUser + " (import)";
                    updated++;
                }

                p.Client = client;
                p.Partner = partner;
                p.Manager = manager;
                p.Director = director;
                p.ServiceArea = area;
                var desc = Get(cDesc);
                if (desc.Length > 0) p.WbsDescription = desc;

                // Comments → dated note (skip if exactly the same text already exists)
                if (comments.Length > 0 && (p.ProjectId == 0 || !existingNotes.Contains((p.ProjectId, comments))))
                {
                    db.ProjectNotes.Add(new ProjectNote { Project = p, NoteDate = today, NoteText = "[Imported] " + comments });
                    if (p.ProjectId != 0) existingNotes.Add((p.ProjectId, comments));
                    notes++;
                }

                // Action Items → one open item per line
                foreach (var line in SplitLines(actionText))
                {
                    if (p.ProjectId != 0 && existingActions.Contains((p.ProjectId, line.ToLowerInvariant()))) continue;
                    db.ActionItems.Add(new ActionItem { Project = p, Title = line.Length > 300 ? line[..300] : line, Source = ActionSources.Manual });
                    if (p.ProjectId != 0) existingActions.Add((p.ProjectId, line.ToLowerInvariant()));
                    actions++;
                }
            }
            catch (Exception ex)
            {
                errors.Add($"Row {r} ({wbs}): {ex.Message}");
            }
        }

        await db.SaveChangesAsync(ct);
        audit.Log("Import", 0, "Excel", $"rows={rowsRead}, created={created}, updated={updated}, notes={notes}, actions={actions}, errors={errors.Count}");
        await db.SaveChangesAsync(ct);

        return new ImportResultDto(rowsRead, created, updated, notes, actions, errors);

        // ---- local helpers ----
        Client GetOrAddClient(string name)
        {
            if (clients.TryGetValue(name.ToLowerInvariant(), out var c)) return c;
            c = new Client { Name = name };
            db.Clients.Add(c);
            return clients[name.ToLowerInvariant()] = c;
        }

        Person GetOrAddPerson(string name, string role)
        {
            var key = (name.ToLowerInvariant(), role);
            if (people.TryGetValue(key, out var p)) return p;
            p = new Person { FullName = name, Role = role };
            db.People.Add(p);
            return people[key] = p;
        }

        ServiceArea GetOrAddArea(string name)
        {
            if (areas.TryGetValue(name.ToLowerInvariant(), out var a)) return a;
            a = new ServiceArea { Name = name };
            db.ServiceAreas.Add(a);
            return areas[name.ToLowerInvariant()] = a;
        }
    }

    // ---------- helpers ----------
    private static string? ParseBilling(string billingCell, string comments, string actions)
    {
        if (billingCell.Length > 0)
            return billingCell.Contains("central", StringComparison.OrdinalIgnoreCase) ? BillingTypes.Central : BillingTypes.Direct;
        if (comments.Contains("central", StringComparison.OrdinalIgnoreCase) ||
            actions.Contains("central", StringComparison.OrdinalIgnoreCase))
            return BillingTypes.Central;
        return null; // unknown - keep existing / default Direct
    }

    private static IEnumerable<string> SplitLines(string text) =>
        text.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(l => Regex.Replace(l.Trim(), @"^([•\-\*·]|\d+[\.\)])\s*", "").Trim())
            .Where(l => l.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase);

    private static string Norm(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "");

    private static void WriteHeader(IXLWorksheet ws, string[] cols)
    {
        for (var i = 0; i < cols.Length; i++) ws.Cell(1, i + 1).Value = cols[i];
        var header = ws.Range(1, 1, 1, cols.Length);
        header.Style.Font.Bold = true;
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F3A5F");
        header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        header.Style.Alignment.WrapText = true;
        ws.Row(1).Height = 32;
    }

    private static void FinishSheet(IXLWorksheet ws, int lastRow, int lastCol, int[] wrapColumns, double maxWidth)
    {
        var range = ws.Range(1, 1, Math.Max(lastRow, 1), lastCol);
        range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.InsideBorderColor = XLColor.FromHtml("#D0D5DD");
        range.Style.Border.OutsideBorderColor = XLColor.FromHtml("#D0D5DD");
        range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
        if (lastRow > 1) ws.Range(1, 1, lastRow, lastCol).SetAutoFilter();
        ws.SheetView.FreezeRows(1);
        ws.Columns(1, lastCol).AdjustToContents(1, Math.Min(lastRow, 500));
        foreach (var col in ws.Columns(1, lastCol))
            if (col.Width > maxWidth) col.Width = maxWidth;
        foreach (var c in wrapColumns)
        {
            ws.Column(c).Style.Alignment.WrapText = true;
            ws.Column(c).Width = maxWidth;
        }
    }

    private static byte[] Save(XLWorkbook wb)
    {
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
