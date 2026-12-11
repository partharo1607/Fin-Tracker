using FinTracker.Api.Data;
using FinTracker.Api.Domain;

namespace FinTracker.Api.Services;

/// <summary>
/// Adds audit rows to the current DbContext; they are saved with the caller's SaveChanges.
/// There is no login yet, so ChangedBy is the configured "App:CurrentUser" (or the Windows user).
/// </summary>
public class AuditService(AppDbContext db, IConfiguration config)
{
    public string CurrentUser =>
        config["App:CurrentUser"] is { Length: > 0 } u ? u : Environment.UserName;

    public void Log(string entity, int entityId, string action, string? details = null)
    {
        db.AuditLog.Add(new AuditEntry
        {
            EntityName = entity,
            EntityId = entityId,
            Action = action,
            Details = details is { Length: > 2000 } ? details[..2000] : details,
            ChangedBy = CurrentUser
        });
    }
}
