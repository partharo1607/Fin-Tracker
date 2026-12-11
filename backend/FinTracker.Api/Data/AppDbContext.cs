using FinTracker.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace FinTracker.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Person> People => Set<Person>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<ServiceArea> ServiceAreas => Set<ServiceArea>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectFinancial> ProjectFinancials => Set<ProjectFinancial>();
    public DbSet<InvoiceTracking> InvoiceTracking => Set<InvoiceTracking>();
    public DbSet<RecurringAction> RecurringActions => Set<RecurringAction>();
    public DbSet<ActionItem> ActionItems => Set<ActionItem>();
    public DbSet<ActionItemUpdate> ActionItemUpdates => Set<ActionItemUpdate>();
    public DbSet<GeneralActionItem> GeneralActionItems => Set<GeneralActionItem>();
    public DbSet<GeneralActionItemUpdate> GeneralActionItemUpdates => Set<GeneralActionItemUpdate>();
    public DbSet<GeneralUpdate> GeneralUpdates => Set<GeneralUpdate>();
    public DbSet<ProjectNote> ProjectNotes => Set<ProjectNote>();
    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // The database itself is created by database/02_schema.sql.
        // This mapping just mirrors that script.

        b.Entity<Person>(e =>
        {
            e.ToTable("People");
            e.HasKey(x => x.PersonId);
            e.Property(x => x.FullName).HasMaxLength(150);
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.Role).HasMaxLength(20);
        });

        b.Entity<Client>(e =>
        {
            e.ToTable("Clients");
            e.HasKey(x => x.ClientId);
            e.Property(x => x.Name).HasMaxLength(200);
        });

        b.Entity<ServiceArea>(e =>
        {
            e.ToTable("ServiceAreas");
            e.HasKey(x => x.ServiceAreaId);
            e.Property(x => x.Name).HasMaxLength(150);
        });

        b.Entity<Project>(e =>
        {
            e.ToTable("Projects");
            e.HasKey(x => x.ProjectId);
            e.HasIndex(x => x.WbsL2).IsUnique();
            e.Property(x => x.WbsL2).HasMaxLength(50);
            e.Property(x => x.WbsDescription).HasMaxLength(500);
            e.Property(x => x.BillingType).HasMaxLength(10);
            e.Property(x => x.Status).HasMaxLength(10);
            e.Property(x => x.ClosureReason).HasMaxLength(500);

            e.HasOne(x => x.Client).WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Director).WithMany().HasForeignKey(x => x.DirectorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Manager).WithMany().HasForeignKey(x => x.ManagerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ServiceArea).WithMany().HasForeignKey(x => x.ServiceAreaId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ProjectFinancial>(e =>
        {
            e.ToTable("ProjectFinancials");
            e.HasKey(x => x.WbsCode);
            e.Property(x => x.WbsCode).HasMaxLength(50);
            e.Property(x => x.Nsr).HasPrecision(18, 2);
            e.Property(x => x.Wip).HasPrecision(18, 2);
            e.HasOne(x => x.Project)
                .WithOne(p => p.Financial)
                .HasPrincipalKey<Project>(p => p.WbsL2)
                .HasForeignKey<ProjectFinancial>(x => x.WbsCode)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<InvoiceTracking>(e =>
        {
            e.ToTable("InvoiceTracking");
            e.HasKey(x => x.InvoiceTrackingId);
            e.HasIndex(x => new { x.ProjectId, x.PeriodMonth }).IsUnique();
            e.Property(x => x.Status).HasMaxLength(15);
            e.Property(x => x.InvoiceNumber).HasMaxLength(50);
            e.Property(x => x.InvoiceAmount).HasPrecision(18, 2);
            e.Property(x => x.Remarks).HasMaxLength(1000);
            e.HasOne(x => x.Project).WithMany(p => p.Invoices).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<RecurringAction>(e =>
        {
            e.ToTable("RecurringActions");
            e.HasKey(x => x.RecurringActionId);
            e.Property(x => x.Title).HasMaxLength(300);
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.Frequency).HasMaxLength(10);
            e.HasOne(x => x.Project).WithMany(p => p.RecurringActions).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ActionItem>(e =>
        {
            e.ToTable("ActionItems");
            e.HasKey(x => x.ActionItemId);
            e.Property(x => x.Title).HasMaxLength(300);
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.Source).HasMaxLength(10);
            e.Property(x => x.Status).HasMaxLength(12);
            e.Property(x => x.Priority).HasMaxLength(6);
            e.HasOne(x => x.Project).WithMany(p => p.ActionItems).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.InvoiceTracking).WithMany().HasForeignKey(x => x.InvoiceTrackingId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RecurringAction).WithMany().HasForeignKey(x => x.RecurringActionId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ActionItemUpdate>(e =>
        {
            e.ToTable("ActionItemUpdates");
            e.HasKey(x => x.UpdateId);
            e.Property(x => x.UpdateText).HasMaxLength(2000);
            e.HasOne(x => x.ActionItem).WithMany(a => a.Updates).HasForeignKey(x => x.ActionItemId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<GeneralActionItem>(e =>
        {
            e.ToTable("GeneralActionItems");
            e.HasKey(x => x.GeneralActionItemId);
            e.Property(x => x.Title).HasMaxLength(300);
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.Status).HasMaxLength(12);
            e.Property(x => x.Priority).HasMaxLength(6);
            e.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<GeneralActionItemUpdate>(e =>
        {
            e.ToTable("GeneralActionItemUpdates");
            e.HasKey(x => x.UpdateId);
            e.Property(x => x.UpdateText).HasMaxLength(2000);
            e.HasOne(x => x.GeneralActionItem).WithMany(a => a.Updates).HasForeignKey(x => x.GeneralActionItemId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<GeneralUpdate>(e =>
        {
            e.ToTable("GeneralUpdates");
            e.HasKey(x => x.GeneralUpdateId);
            e.Property(x => x.UpdateText).HasMaxLength(2000);
            e.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ProjectNote>(e =>
        {
            e.ToTable("ProjectNotes");
            e.HasKey(x => x.NoteId);
            e.HasOne(x => x.Project).WithMany(p => p.Notes).HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AuditEntry>(e =>
        {
            e.ToTable("AuditLog");
            e.HasKey(x => x.AuditId);
            e.Property(x => x.EntityName).HasMaxLength(50);
            e.Property(x => x.Action).HasMaxLength(30);
            e.Property(x => x.Details).HasMaxLength(2000);
            e.Property(x => x.ChangedBy).HasMaxLength(100);
        });
    }

    /// <summary>Stamps CreatedAt / UpdatedAt automatically.</summary>
    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Added)
            {
                SetIfExists(entry, "CreatedAt", now);
                SetIfExists(entry, "UpdatedAt", now);
                SetIfExists(entry, "ChangedAt", now);
            }
            else if (entry.State == EntityState.Modified)
            {
                SetIfExists(entry, "UpdatedAt", now);
            }
        }
        return base.SaveChangesAsync(ct);
    }

    private static void SetIfExists(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry, string prop, DateTime value)
    {
        var p = entry.Metadata.FindProperty(prop);
        if (p is not null) entry.Property(prop).CurrentValue = value;
    }
}
