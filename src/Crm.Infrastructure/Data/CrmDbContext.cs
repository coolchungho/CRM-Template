using Crm.Infrastructure.Entities;
using Crm.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Crm.Infrastructure.Data;

public class CrmDbContext : IdentityDbContext<CrmUser>
{
    public CrmDbContext(DbContextOptions<CrmDbContext> options) : base(options) { }

    public DbSet<DiseaseProgram> DiseasePrograms => Set<DiseaseProgram>();
    public DbSet<CrmCase> Cases => Set<CrmCase>();
    public DbSet<VisitRecord> VisitRecords => Set<VisitRecord>();
    public DbSet<EncounterReference> EncounterReferences => Set<EncounterReference>();
    public DbSet<AuditLogEntry> AuditLogs => Set<AuditLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<DiseaseProgram>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Code).HasMaxLength(64);
        });

        modelBuilder.Entity<CrmCase>(e =>
        {
            e.ToTable("Cases");
            e.HasIndex(x => new { x.DiseaseProgramId, x.Status });
            e.HasIndex(x => x.EnrollmentNumber);
            e.Property(x => x.EnrollmentNumber).HasMaxLength(32);
            e.HasOne(x => x.DiseaseProgram).WithMany(x => x.Cases).HasForeignKey(x => x.DiseaseProgramId);
        });

        modelBuilder.Entity<VisitRecord>(e =>
        {
            e.HasIndex(x => new { x.CrmCaseId, x.VisitDate });
            e.HasOne(x => x.CrmCase).WithMany(x => x.Visits).HasForeignKey(x => x.CrmCaseId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EncounterReference>(e =>
        {
            e.HasOne(x => x.CrmCase).WithMany(x => x.Encounters).HasForeignKey(x => x.CrmCaseId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLogEntry>(e =>
        {
            e.HasIndex(x => x.CreatedAt);
        });
    }
}
